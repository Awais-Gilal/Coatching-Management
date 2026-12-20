using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CoatchingManagement.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoatchingManagement.Services
{
    public class GoogleDriveBackupService : IGoogleDriveBackupService
    {
        private const string TokenKey = "GoogleDrive_OAuth_Token_Json";
        private const string RootFolderKey = "GoogleDrive_Backup_Folder_Id";
        private const string LastSyncKey = "GoogleDrive_Last_Sync_At";
        private const int MaxRetainedSets = 3;

        private static readonly SemaphoreSlim TokenRefreshLock = new(1, 1);

        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<GoogleDriveBackupService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public GoogleDriveBackupService(
            IDbContextFactory<AppDbContext> dbFactory,
            IConfiguration config,
            IWebHostEnvironment env,
            ILogger<GoogleDriveBackupService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _dbFactory = dbFactory;
            _config = config;
            _env = env;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        private HttpClient CreateDriveClient()
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromMinutes(30);
            return client;
        }

        private string ClientId => _config["GoogleDrive:ClientId"] ?? string.Empty;
        private string ClientSecret => _config["GoogleDrive:ClientSecret"] ?? string.Empty;

        public async Task<GoogleDriveConnectionStatus> GetConnectionStatusAsync(CancellationToken cancellationToken = default)
        {
            bool isConfigured = !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
            var tokenJson = await GetSettingValueAsync(TokenKey, cancellationToken);
            var lastSyncRaw = await GetSettingValueAsync(LastSyncKey, cancellationToken);

            DateTime? lastSync = DateTime.TryParse(lastSyncRaw, out var dt) ? dt : null;
            string? email = null;

            if (!string.IsNullOrWhiteSpace(tokenJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(tokenJson);
                    if (doc.RootElement.TryGetProperty("email", out var em))
                        email = em.GetString();
                }
                catch { }
            }

            return new GoogleDriveConnectionStatus(
                IsConfigured: isConfigured,
                IsConnected: !string.IsNullOrWhiteSpace(tokenJson),
                ConnectedEmail: email,
                LastSyncAt: lastSync);
        }

        public string GetAuthorizationUrl(string redirectUri, string state)
        {
            var scope = Uri.EscapeDataString("https://www.googleapis.com/auth/drive.file openid email");
            return "https://accounts.google.com/o/oauth2/v2/auth" +
                   $"?client_id={Uri.EscapeDataString(ClientId)}" +
                   $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                   "&response_type=code" +
                   "&access_type=offline" +
                   "&prompt=consent" +
                   $"&scope={scope}" +
                   $"&state={Uri.EscapeDataString(state)}";
        }

        public async Task<BackupOperationResult<bool>> ExchangeCodeAsync(string code, string redirectUri, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(ClientId) || string.IsNullOrWhiteSpace(ClientSecret))
                return BackupOperationResult<bool>.Fail("GoogleDrive ClientId/ClientSecret is not configured in appsettings.");

            var http = CreateDriveClient();
            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = ClientId,
                ["client_secret"] = ClientSecret,
                ["redirect_uri"] = redirectUri,
                ["grant_type"] = "authorization_code"
            });

            var res = await http.PostAsync("https://oauth2.googleapis.com/token", content, cancellationToken);
            var body = await res.Content.ReadAsStringAsync(cancellationToken);
            if (!res.IsSuccessStatusCode)
                return BackupOperationResult<bool>.Fail($"Google OAuth failed: {body}");

            using var doc = JsonDocument.Parse(body);
            string? accessToken = doc.RootElement.TryGetProperty("access_token", out var at) ? at.GetString() : null;
            string? refreshToken = doc.RootElement.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
            int expiresIn = doc.RootElement.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 3600;

            if (string.IsNullOrWhiteSpace(accessToken))
                return BackupOperationResult<bool>.Fail("Google did not return an access token.");

            string? email = await TryFetchUserEmailAsync(http, accessToken, cancellationToken);

            var payload = JsonSerializer.Serialize(new
            {
                access_token = accessToken,
                refresh_token = refreshToken,
                expires_at = DateTime.UtcNow.AddSeconds(expiresIn - 60),
                email
            });

            await UpsertSettingAsync(TokenKey, payload, "Google Drive OAuth token bundle", cancellationToken);
            return BackupOperationResult<bool>.Ok(true, "Google Drive connected successfully.");
        }

        public async Task<BackupOperationResult<bool>> DisconnectAsync(CancellationToken cancellationToken = default)
        {
            await DeleteSettingAsync(TokenKey, cancellationToken);
            await DeleteSettingAsync(RootFolderKey, cancellationToken);
            return BackupOperationResult<bool>.Ok(true, "Google Drive disconnected.");
        }

        public async Task<BackupOperationResult<GoogleDriveBackupSet>> UploadThreePartBackupAsync(
            string localDbBackupFileName,
            IProgress<string>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var accessToken = await GetValidAccessTokenAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(accessToken))
                return BackupOperationResult<GoogleDriveBackupSet>.Fail("Google Drive is not connected.");

            string backupsDir = Path.Combine(_env.WebRootPath, "backups");
            string safeDbName = Path.GetFileName(localDbBackupFileName);
            string dbFilePath = Path.Combine(backupsDir, safeDbName);

            if (!File.Exists(dbFilePath))
                return BackupOperationResult<GoogleDriveBackupSet>.Fail($"Local backup file not found: {safeDbName}");

            string tempDir = Path.Combine(Path.GetTempPath(), $"cm_gdrive_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);

            try
            {
                var http = CreateDriveClient();
                string stamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
                string setFolderName = $"CoatchingBackup_{stamp}";

                string dbZip = Path.Combine(tempDir, $"1_database_{stamp}.zip");
                string usersZip = Path.Combine(tempDir, $"2_users_media_{stamp}.zip");
                string studentsZip = Path.Combine(tempDir, $"3_students_media_{stamp}.zip");

                CreateSingleFileZip(dbFilePath, "CoatchingDB.db", dbZip);
                CreateFolderZip(Path.Combine(_env.WebRootPath, "uploads", "users"), usersZip);
                CreateFolderZip(Path.Combine(_env.WebRootPath, "uploads", "students"), studentsZip);

                string rootFolderId = await EnsureRootFolderAsync(http, accessToken, cancellationToken);
                string setFolderId = await CreateDriveFolderAsync(http, accessToken, setFolderName, rootFolderId, cancellationToken);

                progress?.Report("Uploading database backup ZIP...");
                var dbMeta = await UploadResumableAsync(http, accessToken, dbZip, setFolderId, progress, cancellationToken);

                progress?.Report("Uploading users media ZIP...");
                var usersMeta = await UploadResumableAsync(http, accessToken, usersZip, setFolderId, progress, cancellationToken);

                progress?.Report("Uploading students media ZIP...");
                var studentsMeta = await UploadResumableAsync(http, accessToken, studentsZip, setFolderId, progress, cancellationToken);

                long totalSize = new FileInfo(dbZip).Length + new FileInfo(usersZip).Length + new FileInfo(studentsZip).Length;

                if (string.IsNullOrWhiteSpace(dbMeta.Id) || string.IsNullOrWhiteSpace(usersMeta.Id) || string.IsNullOrWhiteSpace(studentsMeta.Id))
                    return BackupOperationResult<GoogleDriveBackupSet>.Fail("One or more ZIP parts failed to upload; old backups were kept safe.");

                await UpsertSettingAsync(LastSyncKey, DateTime.Now.ToString("O"), "Last Google Drive backup sync timestamp", cancellationToken);

                progress?.Report("Cleaning old backup sets (keeping latest 3)...");
                await PruneOldBackupSetsAsync(http, accessToken, rootFolderId, cancellationToken);

                var createdSet = new GoogleDriveBackupSet(
                    BackupSetId: setFolderId,
                    TimestampLabel: stamp,
                    CreatedAt: DateTime.Now,
                    DatabaseFileId: dbMeta.Id,
                    UsersMediaFileId: usersMeta.Id,
                    StudentsMediaFileId: studentsMeta.Id,
                    TotalSizeBytes: totalSize);

                return BackupOperationResult<GoogleDriveBackupSet>.Ok(createdSet, "3-part backup uploaded to Google Drive & old sets pruned.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Google Drive 3-part backup upload failed.");
                return BackupOperationResult<GoogleDriveBackupSet>.Fail($"Google Drive upload error: {ex.Message}");
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }

        public async Task<List<GoogleDriveBackupSet>> ListBackupSetsAsync(CancellationToken cancellationToken = default)
        {
            var accessToken = await GetValidAccessTokenAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(accessToken))
                return new();

            var http = CreateDriveClient();
            string rootFolderId = await EnsureRootFolderAsync(http, accessToken, cancellationToken);
            var folders = await ListFoldersInParentAsync(http, accessToken, rootFolderId, cancellationToken);

            return folders
                .OrderByDescending(f => f.Name)
                .Select(f => new GoogleDriveBackupSet(
                    BackupSetId: f.Id,
                    TimestampLabel: f.Name.Replace("CoatchingBackup_", ""),
                    CreatedAt: f.CreatedTime ?? DateTime.Now,
                    DatabaseFileId: null,
                    UsersMediaFileId: null,
                    StudentsMediaFileId: null,
                    TotalSizeBytes: 0))
                .ToList();
        }

        public async Task<BackupOperationResult<string>> DownloadBackupSetToTempZipAsync(
            string backupSetId,
            IProgress<string>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var accessToken = await GetValidAccessTokenAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(accessToken))
                return BackupOperationResult<string>.Fail("Google Drive is not connected.");

            string tempDir = Path.Combine(Path.GetTempPath(), $"cm_gdrive_dl_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);

            try
            {
                var http = CreateDriveClient();
                var files = await ListFilesInFolderAsync(http, accessToken, backupSetId, cancellationToken);
                if (files.Count == 0)
                    return BackupOperationResult<string>.Fail("No backup files found in selected Google Drive set.");

                foreach (var file in files)
                {
                    progress?.Report($"Downloading {file.Name}...");
                    string dest = Path.Combine(tempDir, file.Name);
                    await DownloadDriveFileAsync(http, accessToken, file.Id, dest, cancellationToken);
                }

                string backupsDir = Path.Combine(_env.WebRootPath, "backups");
                Directory.CreateDirectory(backupsDir);

                string mergedName = $"CoatchingManagement_DriveRestore_{DateTime.Now:yyyy-MM-dd_HHmmss}.zip";
                string mergedPath = Path.Combine(backupsDir, mergedName);

                using (var archive = ZipFile.Open(mergedPath, ZipArchiveMode.Create))
                {
                    foreach (var partZip in Directory.GetFiles(tempDir, "*.zip"))
                    {
                        using var partArchive = ZipFile.OpenRead(partZip);
                        foreach (var entry in partArchive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue;

                            string targetEntryName = entry.Name.EndsWith(".db", StringComparison.OrdinalIgnoreCase)
                                ? "database/CoatchingDB.db"
                                : partZip.Contains("users_media", StringComparison.OrdinalIgnoreCase)
                                    ? $"uploads/users/{entry.Name}"
                                    : partZip.Contains("students_media", StringComparison.OrdinalIgnoreCase)
                                        ? $"uploads/students/{entry.Name}"
                                        : entry.FullName;

                            var newEntry = archive.CreateEntry(targetEntryName, CompressionLevel.Fastest);
                            await using var src = entry.Open();
                            await using var dst = newEntry.Open();
                            await src.CopyToAsync(dst, cancellationToken);
                        }
                    }
                }

                return BackupOperationResult<string>.Ok(mergedPath, "Downloaded & merged backup set from Google Drive.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to download backup set {SetId} from Google Drive.", backupSetId);
                return BackupOperationResult<string>.Fail($"Download failed: {ex.Message}");
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }

        private async Task PruneOldBackupSetsAsync(HttpClient http, string accessToken, string rootFolderId, CancellationToken cancellationToken)
        {
            var folders = await ListFoldersInParentAsync(http, accessToken, rootFolderId, cancellationToken);
            var ordered = folders.OrderByDescending(f => f.Name).ToList();

            if (ordered.Count <= MaxRetainedSets) return;

            foreach (var oldFolder in ordered.Skip(MaxRetainedSets))
            {
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Delete, $"https://www.googleapis.com/drive/v3/files/{oldFolder.Id}");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                    var resp = await http.SendAsync(req, cancellationToken);
                    if (resp.IsSuccessStatusCode)
                        _logger.LogInformation("Pruned old Google Drive backup set: {Name}", oldFolder.Name);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to prune old backup set {Name}", oldFolder.Name);
                }
            }
        }

        private async Task<(string Id, string Name)> UploadResumableAsync(
            HttpClient http,
            string accessToken,
            string filePath,
            string parentFolderId,
            IProgress<string>? progress,
            CancellationToken cancellationToken)
        {
            var fi = new FileInfo(filePath);
            string metadataJson = JsonSerializer.Serialize(new
            {
                name = fi.Name,
                parents = new[] { parentFolderId }
            });

            using var initReq = new HttpRequestMessage(
                HttpMethod.Post,
                "https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable");
            initReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            initReq.Headers.Add("X-Upload-Content-Type", "application/zip");
            initReq.Headers.Add("X-Upload-Content-Length", fi.Length.ToString());
            initReq.Content = new StringContent(metadataJson, Encoding.UTF8, "application/json");

            var initResp = await http.SendAsync(initReq, cancellationToken);
            initResp.EnsureSuccessStatusCode();

            var uploadUri = initResp.Headers.Location
                ?? throw new InvalidOperationException("Google Drive did not return resumable upload session URI.");

            const int chunkSize = 512 * 1024;
            byte[] buffer = new byte[chunkSize];
            long offset = 0;

            await using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);

            while (offset < fi.Length)
            {
                int toRead = (int)Math.Min(chunkSize, fi.Length - offset);
                int bytesRead = await fs.ReadAsync(buffer.AsMemory(0, toRead), cancellationToken);
                if (bytesRead <= 0) break;

                int attempt = 0;
                while (true)
                {
                    attempt++;
                    try
                    {
                        using var chunkReq = new HttpRequestMessage(HttpMethod.Put, uploadUri);
                        chunkReq.Content = new ByteArrayContent(buffer, 0, bytesRead);
                        chunkReq.Content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
                        chunkReq.Content.Headers.ContentLength = bytesRead;
                        chunkReq.Content.Headers.Add("Content-Range", $"bytes {offset}-{offset + bytesRead - 1}/{fi.Length}");

                        var chunkResp = await http.SendAsync(chunkReq, cancellationToken);

                        if (chunkResp.StatusCode is System.Net.HttpStatusCode.OK or System.Net.HttpStatusCode.Created)
                        {
                            var respJson = await chunkResp.Content.ReadAsStringAsync(cancellationToken);
                            using var doc = JsonDocument.Parse(respJson);
                            string id = doc.RootElement.GetProperty("id").GetString() ?? string.Empty;
                            progress?.Report($"Uploaded {fi.Name} (100%)");
                            return (id, fi.Name);
                        }

                        if ((int)chunkResp.StatusCode == 308)
                        {
                            offset += bytesRead;
                            int pct = (int)((offset * 100) / Math.Max(1, fi.Length));
                            progress?.Report($"Uploading {fi.Name} ({pct}%)...");
                            break;
                        }

                        throw new HttpRequestException($"Unexpected Drive chunk status: {(int)chunkResp.StatusCode}");
                    }
                    catch when (attempt < 5)
                    {
                        progress?.Report($"Network hiccup on {fi.Name}, retrying ({attempt}/5)...");
                        await Task.Delay(TimeSpan.FromSeconds(attempt * 2), cancellationToken);
                    }
                }
            }

            return (string.Empty, fi.Name);
        }

        private async Task<string> EnsureRootFolderAsync(HttpClient http, string accessToken, CancellationToken cancellationToken)
        {
            var cached = await GetSettingValueAsync(RootFolderKey, cancellationToken);
            if (!string.IsNullOrWhiteSpace(cached))
                return cached;

            string folderId = await CreateDriveFolderAsync(http, accessToken, "CoatchingManagement_Backups", null, cancellationToken);
            await UpsertSettingAsync(RootFolderKey, folderId, "Google Drive backup root folder ID", cancellationToken);
            return folderId;
        }

        private async Task<string> CreateDriveFolderAsync(HttpClient http, string accessToken, string name, string? parentId, CancellationToken cancellationToken)
        {
            object payload = parentId is null
                ? new { name, mimeType = "application/vnd.google-apps.folder" }
                : new { name, mimeType = "application/vnd.google-apps.folder", parents = new[] { parentId } };

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://www.googleapis.com/drive/v3/files");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var resp = await http.SendAsync(req, cancellationToken);
            resp.EnsureSuccessStatusCode();

            var json = await resp.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("id").GetString() ?? string.Empty;
        }

        private async Task<List<(string Id, string Name, DateTime? CreatedTime)>> ListFoldersInParentAsync(
            HttpClient http, string accessToken, string parentId, CancellationToken cancellationToken)
        {
            var q = Uri.EscapeDataString($"'{parentId}' in parents and mimeType = 'application/vnd.google-apps.folder' and trashed = false");
            var url = $"https://www.googleapis.com/drive/v3/files?q={q}&fields=files(id,name,createdTime)&pageSize=50";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            var resp = await http.SendAsync(req, cancellationToken);
            if (!resp.IsSuccessStatusCode) return new();

            var json = await resp.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(json);
            var list = new List<(string, string, DateTime?)>();

            if (doc.RootElement.TryGetProperty("files", out var files))
            {
                foreach (var item in files.EnumerateArray())
                {
                    var id = item.GetProperty("id").GetString() ?? "";
                    var name = item.GetProperty("name").GetString() ?? "";
                    DateTime? created = item.TryGetProperty("createdTime", out var ct) && DateTime.TryParse(ct.GetString(), out var d) ? d : null;
                    list.Add((id, name, created));
                }
            }

            return list;
        }

        private async Task<List<(string Id, string Name)>> ListFilesInFolderAsync(
            HttpClient http, string accessToken, string folderId, CancellationToken cancellationToken)
        {
            var q = Uri.EscapeDataString($"'{folderId}' in parents and trashed = false");
            var url = $"https://www.googleapis.com/drive/v3/files?q={q}&fields=files(id,name)&pageSize=50";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            var resp = await http.SendAsync(req, cancellationToken);
            resp.EnsureSuccessStatusCode();

            var json = await resp.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(json);
            var list = new List<(string, string)>();

            if (doc.RootElement.TryGetProperty("files", out var files))
            {
                foreach (var item in files.EnumerateArray())
                    list.Add((item.GetProperty("id").GetString() ?? "", item.GetProperty("name").GetString() ?? ""));
            }

            return list;
        }

        private async Task DownloadDriveFileAsync(HttpClient http, string accessToken, string fileId, string destPath, CancellationToken cancellationToken)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://www.googleapis.com/drive/v3/files/{fileId}?alt=media");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            resp.EnsureSuccessStatusCode();

            await using var src = await resp.Content.ReadAsStreamAsync(cancellationToken);
            await using var dst = File.Create(destPath);
            await src.CopyToAsync(dst, cancellationToken);
        }

        private async Task<string?> TryFetchUserEmailAsync(HttpClient http, string accessToken, CancellationToken cancellationToken)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, "https://www.googleapis.com/oauth2/v2/userinfo");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                var resp = await http.SendAsync(req, cancellationToken);
                if (!resp.IsSuccessStatusCode) return null;

                var json = await resp.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.TryGetProperty("email", out var em) ? em.GetString() : null;
            }
            catch
            {
                return null;
            }
        }

        private async Task<string?> GetValidAccessTokenAsync(CancellationToken cancellationToken)
        {
            await TokenRefreshLock.WaitAsync(cancellationToken);
            try
            {
                var tokenJson = await GetSettingValueAsync(TokenKey, cancellationToken);
                if (string.IsNullOrWhiteSpace(tokenJson)) return null;

                using var doc = JsonDocument.Parse(tokenJson);
                var root = doc.RootElement;
                string accessToken = root.GetProperty("access_token").GetString() ?? "";
                string? refreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
                string? email = root.TryGetProperty("email", out var em) ? em.GetString() : null;
                DateTime expiresAt = root.TryGetProperty("expires_at", out var ea) && DateTime.TryParse(ea.GetString(), out var dt) ? dt : DateTime.MinValue;

                if (DateTime.UtcNow < expiresAt && !string.IsNullOrWhiteSpace(accessToken))
                    return accessToken;

                if (string.IsNullOrWhiteSpace(refreshToken))
                    return accessToken;

                var http = CreateDriveClient();
                var content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = ClientId,
                    ["client_secret"] = ClientSecret,
                    ["refresh_token"] = refreshToken,
                    ["grant_type"] = "refresh_token"
                });

                var resp = await http.PostAsync("https://oauth2.googleapis.com/token", content, cancellationToken);
                if (!resp.IsSuccessStatusCode) return accessToken;

                var body = await resp.Content.ReadAsStringAsync(cancellationToken);
                using var newDoc = JsonDocument.Parse(body);
                string newAccess = newDoc.RootElement.GetProperty("access_token").GetString() ?? accessToken;
                int expiresIn = newDoc.RootElement.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 3600;

                var updated = JsonSerializer.Serialize(new
                {
                    access_token = newAccess,
                    refresh_token = refreshToken,
                    expires_at = DateTime.UtcNow.AddSeconds(expiresIn - 60),
                    email
                });

                await UpsertSettingAsync(TokenKey, updated, "Refreshed Google Drive token", cancellationToken);
                return newAccess;
            }
            finally
            {
                TokenRefreshLock.Release();
            }
        }

        private static void CreateSingleFileZip(string sourceFile, string entryName, string zipPath)
        {
            using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            archive.CreateEntryFromFile(sourceFile, entryName, CompressionLevel.Optimal);
        }

        private static void CreateFolderZip(string sourceDir, string zipPath)
        {
            using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            if (!Directory.Exists(sourceDir)) return;

            foreach (var file in Directory.GetFiles(sourceDir, "*", SearchOption.TopDirectoryOnly))
                archive.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Fastest);
        }

        private async Task<string?> GetSettingValueAsync(string key, CancellationToken cancellationToken)
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            return await db.SystemSettings
                .AsNoTracking()
                .Where(s => s.SettingKey == key)
                .Select(s => s.SettingValue)
                .FirstOrDefaultAsync(cancellationToken);
        }

        private async Task UpsertSettingAsync(string key, string value, string description, CancellationToken cancellationToken)
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            var existing = await db.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == key, cancellationToken);
            if (existing is null)
            {
                db.SystemSettings.Add(new Models.SystemSetting
                {
                    SettingKey = key,
                    SettingValue = value,
                    Description = description,
                    UpdatedAt = DateTime.Now
                });
            }
            else
            {
                existing.SettingValue = value;
                existing.UpdatedAt = DateTime.Now;
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        private async Task DeleteSettingAsync(string key, CancellationToken cancellationToken)
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            var existing = await db.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == key, cancellationToken);
            if (existing is not null)
            {
                db.SystemSettings.Remove(existing);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }
}