// CoatchingManagement/Services/Interfaces/IFileService.cs
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services
{
    public interface IFileService
    {
        Task<ServiceResult<string>> SaveImageAsync(
            Stream fileStream,
            string originalFileName,
            string subFolder = "students",
            CancellationToken cancellationToken = default);

        Task<ServiceResult<string>> SaveFileAsync(
            Stream fileStream,
            string originalFileName,
            string subFolder,
            string[] allowedExtensions,
            long maxFileSizeBytes,
            CancellationToken cancellationToken = default);

        bool DeleteFile(string? relativePath);
    }
}