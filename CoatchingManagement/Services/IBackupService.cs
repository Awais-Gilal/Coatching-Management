namespace CoatchingManagement.Services
{
    public interface IBackupService
    {
        // Local Database Backups
        Task<BackupOperationResult<BackupFileInfo>> CreateLocalBackupAsync(CancellationToken cancellationToken = default);
        Task<List<BackupFileInfo>> GetLocalBackupsAsync();
        Task<BackupOperationResult<string>> CreateDownloadableZipAsync(string? dbBackupFileName = null, CancellationToken cancellationToken = default);
        Task<BackupOperationResult<bool>> DeleteLocalBackupAsync(string fileName);
        Task<long> GetDatabaseSizeBytesAsync();

        // Restore (Full Overwrite + Pre-Restore Auto Safety Backup)
        Task<BackupOperationResult<string>> RestoreFromZipStreamAsync(Stream zipStream, string originalFileName, CancellationToken cancellationToken = default);
        Task<BackupOperationResult<string>> RestoreFromLocalBackupAsync(string fileName, CancellationToken cancellationToken = default);

        // Orphaned Images / Media Cleanup
        Task<OrphanedMediaReport> ScanOrphanedMediaAsync(CancellationToken cancellationToken = default);
        Task<BackupOperationResult<int>> DeleteOrphanedFilesAsync(string category, IEnumerable<string>? specificFileNames = null, CancellationToken cancellationToken = default);
    }

    public sealed record BackupFileInfo(
        string FileName,
        string FullPath,
        DateTime CreatedAt,
        long SizeBytes,
        bool IsAutoSafetyBackup,
        string? IntegrityStatus = null);

    public sealed record OrphanedFileItem(
        string FileName,
        string RelativeUrl,
        string FullPath,
        long SizeBytes,
        string Category); // "student" | "user"

    public sealed record OrphanedMediaReport(
        List<OrphanedFileItem> StudentOrphans,
        List<OrphanedFileItem> UserOrphans,
        long TotalStudentOrphanBytes,
        long TotalUserOrphanBytes);

    public sealed record BackupOperationResult<T>(
        bool Success,
        string Message,
        T? Data = default)
    {
        public static BackupOperationResult<T> Ok(T data, string message = "Success") => new(true, message, data);
        public static BackupOperationResult<T> Fail(string message) => new(false, message, default);
    }
}