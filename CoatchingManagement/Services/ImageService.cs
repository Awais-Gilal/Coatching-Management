//using Microsoft.AspNetCore.Components.Forms;

//namespace CoatchingManagement.Services;

//public class ImageService : IImageService
//{
//    private readonly IWebHostEnvironment _env;
//    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif"];

//    public ImageService(IWebHostEnvironment env)
//    {
//        _env = env;
//    }

//    public async Task<string?> SaveImageAsync(IBrowserFile file, string folderName, string? oldFilePath = null, long maxSizeBytes = 2_000_000)
//    {
//        if (file is null || file.Size == 0 || file.Size > maxSizeBytes)
//            return null;

//        var ext = Path.GetExtension(file.Name).ToLowerInvariant();
//        if (!AllowedExtensions.Contains(ext))
//            return null;

//        var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
//        var uploadDir = Path.Combine(webRoot, "uploads", folderName);
//        Directory.CreateDirectory(uploadDir);

//        var fileName = $"{Guid.NewGuid():N}{ext}";
//        var fullPath = Path.Combine(uploadDir, fileName);

//        await using (var stream = file.OpenReadStream(maxAllowedSize: maxSizeBytes))
//        await using (var fs = new FileStream(fullPath, FileMode.Create))
//        {
//            await stream.CopyToAsync(fs);
//        }

//        if (!string.IsNullOrWhiteSpace(oldFilePath))
//        {
//            DeleteImage(oldFilePath);
//        }

//        return $"/uploads/{folderName}/{fileName}";
//    }

//    public void DeleteImage(string? relativePath)
//    {
//        if (string.IsNullOrWhiteSpace(relativePath))
//            return;

//        try
//        {
//            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
//            var cleanRelative = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
//            var fullPath = Path.Combine(webRoot, cleanRelative);

//            if (File.Exists(fullPath))
//            {
//                File.Delete(fullPath);
//            }
//        }
//        catch
//        {
//            // Ignore file lock/delete errors
//        }
//    }
//}