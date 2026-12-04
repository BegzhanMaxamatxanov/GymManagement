using GymManagementApi.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[ApiController]
[Route("api/media")]
[Authorize(Roles = "Admin,Trainer")]
public class MediaController : ControllerBase
{
    private const long MaxFileSizeBytes = 2 * 1024 * 1024;
    private readonly IWebHostEnvironment _env;

    private static readonly Dictionary<string, string[]> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new[] { "image/jpeg", "image/pjpeg" },
        [".jpeg"] = new[] { "image/jpeg", "image/pjpeg" },
        [".png"] = new[] { "image/png" },
        [".webp"] = new[] { "image/webp" },
        [".gif"] = new[] { "image/gif" }
    };

    public MediaController(IWebHostEnvironment env)
    {
        _env = env;
    }

    [HttpPost("upload")]
    [RequestSizeLimit(MaxFileSizeBytes + 64 * 1024)]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Файл не выбран или пуст."));
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Размер изображения не должен превышать 2 МБ."));
        }

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant() ?? string.Empty;
        if (!AllowedContentTypes.TryGetValue(ext, out var expectedMimeTypes))
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Разрешены только изображения JPG, PNG, WebP или GIF."));
        }

        if (!string.IsNullOrWhiteSpace(file.ContentType) &&
            !expectedMimeTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "MIME-тип файла не соответствует формату изображения."));
        }

        var header = new byte[12];
        await using var readStream = file.OpenReadStream();
        var bytesRead = await readStream.ReadAsync(header.AsMemory(0, header.Length));
        if (!HasValidImageSignature(ext, header, bytesRead))
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Содержимое файла не является корректным изображением."));
        }

        readStream.Position = 0;

        var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
            ? Path.Combine(_env.ContentRootPath, "wwwroot")
            : _env.WebRootPath;
        var uploadsDir = Path.Combine(webRoot, "uploads");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(uploadsDir, fileName);

        await using (var outStream = new FileStream(fullPath, FileMode.CreateNew))
        {
            await readStream.CopyToAsync(outStream);
        }

        return Ok(new { url = $"/uploads/{fileName}" });
    }

    private static bool HasValidImageSignature(string ext, byte[] header, int bytesRead)
    {
        if (ext is ".jpg" or ".jpeg")
        {
            return bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }

        if (ext == ".png")
        {
            return bytesRead >= 8 &&
                   header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                   header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }

        if (ext == ".gif")
        {
            return bytesRead >= 6 &&
                   header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38 &&
                   (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61;
        }

        if (ext == ".webp")
        {
            return bytesRead >= 12 &&
                   header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                   header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;
        }

        return false;
    }
}
