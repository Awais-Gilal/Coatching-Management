using System.IO.Compression;
using System.Security.Cryptography;
using CoatchingManagement.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoatchingManagement.Services
{
    public class BackupService : IBackupService
    {
        private readonly IDbContextFactory<AppDbContext> _dbFactory;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<BackupService> _logger;

        private string WebRoot => _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        private string BackupsDirectory => Path.Combine(WebRoot, "backups");
        private string StudentUploadsDirectory => Path.Combine(WebRoot, "uploads", "students");
        private string UserUploadsDirectory => Path.Combine(WebRoot, "uploads", "users");

        public BackupService(
            IDbContextFactory<AppDbContext> dbFactory,
            IWebHostEnvironment env,
            ILogger<BackupService> logger)
        {
            _dbFactory = dbFactory;
            _env = env;
            _logger = logger;
            EnsureDirectories();
        }

        private void EnsureDirectories()
        {
            Directory.CreateDirectory(BackupsDirectory);
            Directory.CreateDirectory(StudentUploadsDirectory);
            Directory.CreateDirectory(UserUploadsDirectory);
        }

        private async Task<string> GetSqliteDbPathAsync(CancellationToken cancellationToken)
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            var connStr = db.Database.GetDbConnection().ConnectionString;
            var builder = new SqliteConnectionStringBuilder(connStr);
            var dataSource = builder.DataSource;

            if (string.IsNullOrWhiteSpace(dataSource))
                throw new InvalidOperationException("SQLite database path could not be determined from connection string.");

            return Path.IsPathRooted(dataSource)
                ? dataSource
                : Path.GetFullPath(Path.Combine(_env.ContentRootPath, dataSource));
        }

        public async Task<long> GetDatabaseSizeBytesAsync()
        {
            try
            {
                var dbPath = await GetSqliteDbPathAsync(CancellationToken.None);
                return File.Exists(dbPath) ? new FileInfo(dbPath).Length : 0L;
            }
            catch
            {
                return 0L;
            }
        }

        public async Task<BackupOperationResult<BackupFileInfo>> CreateLocalBackupAsync(CancellationToken cancellationToken = default)
        {
            return await CreateSqliteBackupInternalAsync(isAutoSafety: false, cancellationToken);
        }

        private async Task<BackupOperationResult<BackupFileInfo>> CreateSqliteBackupInternalAsync(bool isAutoSafety, CancellationToken cancellationToken)
        {
            EnsureDirectories();

            string prefix = isAutoSafety ? "CoatchingDB_AutoPreRestore" : "CoatchingDB";
            string fileName = $"{prefix}_{DateTime.Now:yyyy-MM-dd_HHmmss}.db";
            string targetPath = Path.Combine(BackupsDirectory, fileName);

            try
            {
                // 1. Atomic online backup using SQLite VACUUM INTO
                await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken))
                {
                    var escapedPath = targetPath.Replace("'", "''");
                    await db.Database.ExecuteSqlRawAsync($"VACUUM INTO '{escapedPath}';", cancellationToken);
                }

                // 2. Verify backup integrity immediately
                var integrity = await CheckSqliteIntegrityAsync(targetPath, cancellationToken);
                if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(targetPath)) File.Delete(targetPath);
                    return BackupOperationResult<BackupFileInfo>.Fail($"Backup integrity check failed: {integrity}");
                }

                var fi = new FileInfo(targetPath);
                var info = new BackupFileInfo(
                    FileName: fileName,
                    FullPath: targetPath,
                    CreatedAt: fi.CreationTime,
                    SizeBytes: fi.Length,
                    IsAutoSafetyBackup: isAutoSafety,
                    IntegrityStatus: "Verified (ok)");

                _logger.LogInformation("SQLite backup created & verified: {FileName} ({Size} bytes)", fileName, fi.Length);
                return BackupOperationResult<BackupFileInfo>.Ok(info, $"Backup created and verified: {fileName}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating SQLite backup {FileName}", fileName);
                if (File.Exists(targetPath))
                {
                    try { File.Delete(targetPath); } catch { }
                }
                return BackupOperationResult<BackupFileInfo>.Fail($"Failed to create backup: {ex.Message}");
            }
        }

        private static async Task<string> CheckSqliteIntegrityAsync(string dbFilePath, CancellationToken cancellationToken)
        {
            var connStr = new SqliteConnectionStringBuilder
            {
                DataSource = dbFilePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            await using var conn = new SqliteConnection(connStr);
            await conn.OpenAsync(cancellationToken);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check;";
            var result = await cmd.ExecuteScalarAsync(cancellationToken);
            return result?.ToString() ?? "unknown";
        }

        public Task<List<BackupFileInfo>> GetLocalBackupsAsync()
        {
            EnsureDirectories();

            var files = Directory.GetFiles(BackupsDirectory, "*.db")
                .Select(path => new FileInfo(path))
                .OrderByDescending(fi => fi.CreationTime)
                .Select(fi => new BackupFileInfo(
                    FileName: fi.Name,
                    FullPath: fi.FullName,
                    CreatedAt: fi.CreationTime,
                    SizeBytes: fi.Length,
                    IsAutoSafetyBackup: fi.Name.Contains("AutoPreRestore", StringComparison.OrdinalIgnoreCase),
                    IntegrityStatus: "Ready"))
                .ToList();

            return Task.FromResult(files);
        }

        public Task<BackupOperationResult<bool>> DeleteLocalBackupAsync(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return Task.FromResult(BackupOperationResult<bool>.Fail("Invalid backup file name."));

            var safeName = Path.GetFileName(fileName);
            var fullPath = Path.Combine(BackupsDirectory, safeName);

            if (!File.Exists(fullPath))
                return Task.FromResult(BackupOperationResult<bool>.Fail("Backup file not found."));

            try
            {
                File.Delete(fullPath);
                return Task.FromResult(BackupOperationResult<bool>.Ok(true, $"Deleted backup: {safeName}"));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting backup {FileName}", safeName);
                return Task.FromResult(BackupOperationResult<bool>.Fail($"Delete failed: {ex.Message}"));
            }
        }

        public async Task<BackupOperationResult<string>> CreateDownloadableZipAsync(string? dbBackupFileName = null, CancellationToken cancellationToken = default)
        {
            EnsureDirectories();

            string dbPathToZip;
            if (!string.IsNullOrWhiteSpace(dbBackupFileName))
            {
                var safeName = Path.GetFileName(dbBackupFileName);
                dbPathToZip = Path.Combine(BackupsDirectory, safeName);
                if (!File.Exists(dbPathToZip))
                    return BackupOperationResult<string>.Fail("Selected backup file not found.");
            }
            else
            {
                var created = await CreateLocalBackupAsync(cancellationToken);
                if (!created.Success || created.Data is null)
                    return BackupOperationResult<string>.Fail(created.Message);

                dbPathToZip = created.Data.FullPath;
            }

            string zipName = $"CoatchingManagement_FullBackup_{DateTime.Now:yyyy-MM-dd_HHmmss}.zip";
            string zipPath = Path.Combine(BackupsDirectory, zipName);

            try
            {
                if (File.Exists(zipPath)) File.Delete(zipPath);

                using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                {
                    // 1. Add SQLite database backup
                    archive.CreateEntryFromFile(dbPathToZip, "database/CoatchingDB.db", CompressionLevel.Optimal);

                    // 2. Add student uploads
                    AddDirectoryToZip(archive, StudentUploadsDirectory, "uploads/students");

                    // 3. Add user uploads
                    AddDirectoryToZip(archive, UserUploadsDirectory, "uploads/users");
                }

                // Return relative download URL
                return BackupOperationResult<string>.Ok($"/backups/{zipName}", $"Full ZIP backup ready: {zipName}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating downloadable ZIP backup.");
                if (File.Exists(zipPath))
                {
                    try { File.Delete(zipPath); } catch { }
                }
                return BackupOperationResult<string>.Fail($"Failed to build ZIP backup: {ex.Message}");
            }
        }

        private static void AddDirectoryToZip(ZipArchive archive, string sourceDir, string entryPrefix)
        {
            if (!Directory.Exists(sourceDir)) return;

            foreach (var file in Directory.GetFiles(sourceDir, "*", SearchOption.TopDirectoryOnly))
            {
                var name = Path.GetFileName(file);
                archive.CreateEntryFromFile(file, $"{entryPrefix}/{name}", CompressionLevel.Fastest);
            }
        }

        public async Task<BackupOperationResult<string>> RestoreFromLocalBackupAsync(string fileName, CancellationToken cancellationToken = default)
        {
            var safeName = Path.GetFileName(fileName);
            var backupPath = Path.Combine(BackupsDirectory, safeName);

            if (!File.Exists(backupPath))
                return BackupOperationResult<string>.Fail("Backup file not found.");

            // 1. Verify backup integrity BEFORE touching live DB
            var integrity = await CheckSqliteIntegrityAsync(backupPath, cancellationToken);
            if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
                return BackupOperationResult<string>.Fail($"Selected backup is corrupted ({integrity}). Restore aborted.");

            // 2. Mandatory Pre-Restore Auto Safety Backup
            var safety = await CreateSqliteBackupInternalAsync(isAutoSafety: true, cancellationToken);
            if (!safety.Success)
                return BackupOperationResult<string>.Fail($"Could not create pre-restore safety backup: {safety.Message}");

            try
            {
                var liveDbPath = await GetSqliteDbPathAsync(cancellationToken);

                // Clear SQLite connection pool so file can be replaced cleanly
                SqliteConnection.ClearAllPools();

                File.Copy(backupPath, liveDbPath, overwrite: true);

                // Remove stale WAL/SHM files if present
                var wal = liveDbPath + "-wal";
                var shm = liveDbPath + "-shm";
                if (File.Exists(wal)) File.Delete(wal);
                if (File.Exists(shm)) File.Delete(shm);

                return BackupOperationResult<string>.Ok(
                    safety.Data?.FileName ?? "",
                    $"Database restored from {safeName}. Safety backup saved as {safety.Data?.FileName}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring SQLite DB from {FileName}", safeName);
                return BackupOperationResult<string>.Fail($"Restore failed: {ex.Message}");
            }
        }

        public async Task<BackupOperationResult<string>> RestoreFromZipStreamAsync(Stream zipStream, string originalFileName, CancellationToken cancellationToken = default)
        {
            EnsureDirectories();
            string tempDir = Path.Combine(Path.GetTempPath(), $"cm_restore_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);

            try
            {
                string tempZip = Path.Combine(tempDir, "upload.zip");
                await using (var fs = File.Create(tempZip))
                {
                    await zipStream.CopyToAsync(fs, cancellationToken);
                }

                ZipFile.ExtractToDirectory(tempZip, tempDir, overwriteFiles: true);

                // Locate .db file inside zip
                string? extractedDb = Directory.GetFiles(tempDir, "*.db", SearchOption.AllDirectories).FirstOrDefault();
                if (string.IsNullOrWhiteSpace(extractedDb))
                    return BackupOperationResult<string>.Fail("No valid SQLite (.db) file found inside the uploaded ZIP archive.");

                // 1. Verify integrity BEFORE touching live DB
                var integrity = await CheckSqliteIntegrityAsync(extractedDb, cancellationToken);
                if (!string.Equals(integrity, "ok", StringComparison.OrdinalIgnoreCase))
                    return BackupOperationResult<string>.Fail($"Uploaded database is corrupted ({integrity}). Restore aborted.");

                // 2. Mandatory Pre-Restore Auto Safety Backup
                var safety = await CreateSqliteBackupInternalAsync(isAutoSafety: true, cancellationToken);
                if (!safety.Success)
                    return BackupOperationResult<string>.Fail($"Could not create pre-restore safety backup: {safety.Message}");

                // 3. Replace live SQLite DB
                var liveDbPath = await GetSqliteDbPathAsync(cancellationToken);
                SqliteConnection.ClearAllPools();

                File.Copy(extractedDb, liveDbPath, overwrite: true);
                if (File.Exists(liveDbPath + "-wal")) File.Delete(liveDbPath + "-wal");
                if (File.Exists(liveDbPath + "-shm")) File.Delete(liveDbPath + "-shm");

                // 4. Restore student & user photos if included in ZIP
                string extractedStudents = Path.Combine(tempDir, "uploads", "students");
                if (Directory.Exists(extractedStudents))
                {
                    foreach (var file in Directory.GetFiles(extractedStudents))
                    {
                        var dest = Path.Combine(StudentUploadsDirectory, Path.GetFileName(file));
                        File.Copy(file, dest, overwrite: true);
                    }
                }

                string extractedUsers = Path.Combine(tempDir, "uploads", "users");
                if (Directory.Exists(extractedUsers))
                {
                    foreach (var file in Directory.GetFiles(extractedUsers))
                    {
                        var dest = Path.Combine(UserUploadsDirectory, Path.GetFileName(file));
                        File.Copy(file, dest, overwrite: true);
                    }
                }

                return BackupOperationResult<string>.Ok(
                    safety.Data?.FileName ?? "",
                    $"Full restore completed from {originalFileName}. Safety backup saved as {safety.Data?.FileName}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring from uploaded ZIP {FileName}", originalFileName);
                return BackupOperationResult<string>.Fail($"ZIP restore failed: {ex.Message}");
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }

        public async Task<OrphanedMediaReport> ScanOrphanedMediaAsync(CancellationToken cancellationToken = default)
        {
            EnsureDirectories();

            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

            // Check ALL student records for referenced photos
            var studentRefs = await db.Students
                .AsNoTracking()
                .Where(s => !string.IsNullOrWhiteSpace(s.ProfilePicture))
                .Select(s => s.ProfilePicture!)
                .ToListAsync(cancellationToken);

            var studentFileSet = studentRefs
                .Select(p => Path.GetFileName(p.Replace('\\', '/')))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Check ALL user records for referenced photos
            var userRefs = await db.Users
                .AsNoTracking()
                .Where(u => !string.IsNullOrWhiteSpace(u.ProfilePicture))
                .Select(u => u.ProfilePicture!)
                .ToListAsync(cancellationToken);

            var userFileSet = userRefs
                .Select(p => Path.GetFileName(p.Replace('\\', '/')))
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var studentOrphans = ScanDirectory(StudentUploadsDirectory, "/uploads/students/", studentFileSet, "student");
            var userOrphans = ScanDirectory(UserUploadsDirectory, "/uploads/users/", userFileSet, "user");

            return new OrphanedMediaReport(
                StudentOrphans: studentOrphans,
                UserOrphans: userOrphans,
                TotalStudentOrphanBytes: studentOrphans.Sum(f => f.SizeBytes),
                TotalUserOrphanBytes: userOrphans.Sum(f => f.SizeBytes));
        }

        private static List<OrphanedFileItem> ScanDirectory(string directory, string urlPrefix, HashSet<string> referencedNames, string category)
        {
            if (!Directory.Exists(directory)) return new();

            return Directory.GetFiles(directory, "*", SearchOption.TopDirectoryOnly)
                .Select(path => new FileInfo(path))
                .Where(fi => !referencedNames.Contains(fi.Name))
                .OrderByDescending(fi => fi.Length)
                .Select(fi => new OrphanedFileItem(
                    FileName: fi.Name,
                    RelativeUrl: $"{urlPrefix}{fi.Name}",
                    FullPath: fi.FullName,
                    SizeBytes: fi.Length,
                    Category: category))
                .ToList();
        }

        public async Task<BackupOperationResult<int>> DeleteOrphanedFilesAsync(
            string category,
            IEnumerable<string>? specificFileNames = null,
            CancellationToken cancellationToken = default)
        {
            var report = await ScanOrphanedMediaAsync(cancellationToken);
            var targetList = string.Equals(category, "user", StringComparison.OrdinalIgnoreCase)
                ? report.UserOrphans
                : report.StudentOrphans;

            if (specificFileNames is not null)
            {
                var filterSet = specificFileNames
                    .Select(Path.GetFileName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                targetList = targetList.Where(f => filterSet.Contains(f.FileName)).ToList();
            }

            int deleted = 0;
            foreach (var item in targetList)
            {
                try
                {
                    if (File.Exists(item.FullPath))
                    {
                        File.Delete(item.FullPath);
                        deleted++;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not delete orphaned file {Path}", item.FullPath);
                }
            }

            return BackupOperationResult<int>.Ok(deleted, $"Removed {deleted} unused {category} image(s).");
        }
    }
}
