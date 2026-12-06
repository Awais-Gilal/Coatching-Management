// CoatchingManagement/Services/Implementations/FileService.cs
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public class FileService : IFileService
    {
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<FileService> _logger;

        private static readonly string[] DefaultImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long DefaultMaxImageSize = 5 * 1024 * 1024; // 5 MB

        public FileService(IWebHostEnvironment env, ILogger<FileService> logger)
        {
            _env = env;
            _logger = logger;
        }

        public Task<ServiceResult<string>> SaveImageAsync(Stream fileStream,string originalFileName,string subFolder = "students",
            CancellationToken cancellationToken = default)
        {
            return SaveFileAsync(
                fileStream,
                originalFileName,
                subFolder,
                DefaultImageExtensions,
                DefaultMaxImageSize,
                cancellationToken);
        }

        public async Task<ServiceResult<string>> SaveFileAsync(Stream fileStream,string originalFileName,string subFolder,string[] allowedExtensions,long maxFileSizeBytes,
            CancellationToken cancellationToken = default)
        {
            if (fileStream == null || !fileStream.CanRead)
                return ServiceResult<string>.Fail("Invalid or unreadable file stream.");

            if (string.IsNullOrWhiteSpace(originalFileName))
                return ServiceResult<string>.Fail("File name is required to detect file extension.");

            if (fileStream.CanSeek && fileStream.Length == 0)
                return ServiceResult<string>.Fail("Uploaded file is empty.");

            if (fileStream.CanSeek && fileStream.Length > maxFileSizeBytes)
            {
                double maxMb = Math.Round(maxFileSizeBytes / (1024.0 * 1024.0), 2);
                return ServiceResult<string>.Fail($"File size exceeds the maximum limit of {maxMb} MB.");
            }

            
            var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
            if (string.IsNullOrEmpty(extension) || !allowedExtensions.Contains(extension))
            {
                string allowedList = string.Join(", ", allowedExtensions);
                return ServiceResult<string>.Fail($"Invalid file format. Allowed formats: {allowedList}.");
            }

            string? fullFilePath = null;
            try
            {
                string webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                string targetDirectory = Path.Combine(webRoot, "uploads", subFolder);

                if (!Directory.Exists(targetDirectory))
                    Directory.CreateDirectory(targetDirectory);

                // Rename to a pure random UUID (e.g., "3f2504e0-4f89-11d3-9a0c-0305e82c3301.jpg")
                string uuidFileName = $"{Guid.NewGuid()}{extension}";
                fullFilePath = Path.Combine(targetDirectory, uuidFileName);

                await using (var outputStream = new FileStream(
                    fullFilePath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true))
                {
                    await fileStream.CopyToAsync(outputStream, cancellationToken);
                    await outputStream.FlushAsync(cancellationToken);
                }

                // Final size check after stream copy
                var fileInfo = new FileInfo(fullFilePath);
                if (fileInfo.Length > maxFileSizeBytes)
                {
                    File.Delete(fullFilePath);
                    return ServiceResult<string>.Fail("Uploaded file exceeds the allowed size limit.");
                }

                string relativePath = $"/uploads/{subFolder}/{uuidFileName}";
                return ServiceResult<string>.Ok(relativePath, "File saved successfully.");
            }
            catch (OperationCanceledException)
            {
                if (fullFilePath != null && File.Exists(fullFilePath))
                    File.Delete(fullFilePath);

                _logger.LogWarning("File upload was cancelled.");
                return ServiceResult<string>.Fail("File upload was cancelled.");
            }
            catch (Exception ex)
            {
                if (fullFilePath != null && File.Exists(fullFilePath))
                    File.Delete(fullFilePath);

                _logger.LogError(ex, "Failed to save file in subfolder {SubFolder}.", subFolder);
                return ServiceResult<string>.Fail($"File storage error: {ex.Message}");
            }
        }

        public bool DeleteFile(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return false;

            try
            {
                string webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                string sanitized = relativePath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
                string fullPath = Path.Combine(webRoot, sanitized);

                string uploadsRoot = Path.GetFullPath(Path.Combine(webRoot, "uploads"));
                string resolvedPath = Path.GetFullPath(fullPath);

                if (!resolvedPath.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("Blocked suspicious file deletion path: {Path}", relativePath);
                    return false;
                }

                if (File.Exists(resolvedPath))
                {
                    File.Delete(resolvedPath);
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting file at path {Path}", relativePath);
                return false;
            }
        }
    }
}