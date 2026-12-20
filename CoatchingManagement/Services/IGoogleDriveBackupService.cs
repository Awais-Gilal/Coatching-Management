namespace CoatchingManagement.Services
{
    public interface IGoogleDriveBackupService
    {
        Task<GoogleDriveConnectionStatus> GetConnectionStatusAsync(CancellationToken cancellationToken = default);
        string GetAuthorizationUrl(string redirectUri, string state);
        Task<BackupOperationResult<bool>> ExchangeCodeAsync(string code, string redirectUri, CancellationToken cancellationToken = default);
        Task<BackupOperationResult<bool>> DisconnectAsync(CancellationToken cancellationToken = default);

        // Uploads 3 separate ZIPs: database, users media, students media
        // Keeps latest 3 backup sets and deletes oldest only after new upload succeeds
        Task<BackupOperationResult<GoogleDriveBackupSet>> UploadThreePartBackupAsync(
            string localDbBackupFileName,
            IProgress<string>? progress = null,
            CancellationToken cancellationToken = default);

        Task<List<GoogleDriveBackupSet>> ListBackupSetsAsync(CancellationToken cancellationToken = default);

        Task<BackupOperationResult<string>> DownloadBackupSetToTempZipAsync(
            string backupSetId,
            IProgress<string>? progress = null,
            CancellationToken cancellationToken = default);
    }

    public sealed record GoogleDriveConnectionStatus(
        bool IsConfigured,
        bool IsConnected,
        string? ConnectedEmail,
        DateTime? LastSyncAt);

    public sealed record GoogleDriveBackupSet(
        string BackupSetId,
        string TimestampLabel,
        DateTime CreatedAt,
        string? DatabaseFileId,
        string? UsersMediaFileId,
        string? StudentsMediaFileId,
        long TotalSizeBytes);
}