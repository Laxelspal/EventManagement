using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using EventManagement.Application.Abstractions;
using EventManagement.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventManagement.Infrastructure.Storage;

public sealed class CloudinaryEventImageStorage(
    Cloudinary cloudinary,
    IOptions<CloudinaryOptions> options,
    ILogger<CloudinaryEventImageStorage> logger) : IEventImageStorage
{
    public async Task<EventImageUploadResult> SaveAsync(
        EventImageUpload upload,
        CancellationToken cancellationToken = default)
    {
        if (upload.Content.CanSeek)
        {
            upload.Content.Position = 0;
        }

        string folder = string.IsNullOrWhiteSpace(options.Value.Folder)
            ? CloudinaryConstants.DefaultFolder
            : options.Value.Folder.Trim();

        ImageUploadParams uploadParams = new()
        {
            File = new FileDescription(upload.FileName, upload.Content),
            Folder = folder,
            UniqueFilename = true,
            Overwrite = false
        };

        ImageUploadResult result = await cloudinary.UploadAsync(uploadParams, cancellationToken);

        if (result.Error is not null)
        {
            throw new InvalidOperationException(
                string.Format(CloudinaryConstants.Errors.UploadFailedFormat, result.Error.Message));
        }

        string? secureUrl = result.SecureUrl?.ToString();
        if (string.IsNullOrWhiteSpace(secureUrl) || string.IsNullOrWhiteSpace(result.PublicId))
        {
            throw new InvalidOperationException(CloudinaryConstants.Errors.MissingUploadMetadata);
        }

        return new EventImageUploadResult(secureUrl, result.PublicId);
    }

    public async Task DeleteAsync(string? imagePublicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imagePublicId))
        {
            return;
        }

        DeletionParams deletionParams = new(imagePublicId)
        {
            ResourceType = ResourceType.Image
        };

        DeletionResult result = await cloudinary.DestroyAsync(deletionParams);

        if (result.Error is not null)
        {
            logger.LogWarning(
                "Could not delete Cloudinary image {PublicId}: {ErrorMessage}",
                imagePublicId,
                result.Error.Message);
            return;
        }

        bool isDeletedOrMissing =
            string.Equals(result.Result, CloudinaryConstants.DeleteResultOk, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(result.Result, CloudinaryConstants.DeleteResultNotFound, StringComparison.OrdinalIgnoreCase);

        if (!isDeletedOrMissing)
        {
            logger.LogWarning(
                "Unexpected Cloudinary delete result for {PublicId}: {Result}",
                imagePublicId,
                result.Result);
        }
    }
}
