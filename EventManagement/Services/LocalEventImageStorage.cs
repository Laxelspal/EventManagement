using EventManagement.Application.Abstractions;

namespace EventManagement.Services;

public sealed class LocalEventImageStorage : IEventImageStorage
{
    private const string RelativePrefix = "/uploads/events/";
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<LocalEventImageStorage> _logger;

    public LocalEventImageStorage(
        IWebHostEnvironment environment,
        ILogger<LocalEventImageStorage> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<string> SaveAsync(EventImageUpload upload, CancellationToken cancellationToken = default)
    {
        var uploadsDirectory = GetUploadsDirectory();
        Directory.CreateDirectory(uploadsDirectory);

        var extension = Path.GetExtension(upload.FileName).ToLowerInvariant();
        if (extension == ".jpeg")
        {
            extension = ".jpg";
        }

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var destinationPath = Path.Combine(uploadsDirectory, fileName);

        if (upload.Content.CanSeek)
        {
            upload.Content.Position = 0;
        }

        await using var output = new FileStream(
            destinationPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await upload.Content.CopyToAsync(output, cancellationToken);

        return $"{RelativePrefix}{fileName}";
    }

    public Task DeleteAsync(string? imageUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imageUrl) ||
            !imageUrl.StartsWith(RelativePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        var fileName = Path.GetFileName(imageUrl);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Task.CompletedTask;
        }

        var uploadsDirectory = Path.GetFullPath(GetUploadsDirectory());
        var fullPath = Path.GetFullPath(Path.Combine(uploadsDirectory, fileName));
        var normalizedRoot = uploadsDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? uploadsDirectory
            : uploadsDirectory + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Could not delete event image file {FilePath}", fullPath);
        }

        return Task.CompletedTask;
    }

    private string GetUploadsDirectory()
    {
        var webRoot = string.IsNullOrWhiteSpace(_environment.WebRootPath)
            ? Path.Combine(_environment.ContentRootPath, "wwwroot")
            : _environment.WebRootPath;

        return Path.Combine(webRoot, "uploads", "events");
    }
}
