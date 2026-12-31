namespace EventManagement.Application.Abstractions;

public sealed record EventImageUpload(
    Stream Content,
    string FileName,
    string ContentType,
    long Length);

public sealed record EventImageUploadResult(
    string ImageUrl,
    string? PublicId);

public interface IEventImageStorage
{
    Task<EventImageUploadResult> SaveAsync(EventImageUpload upload, CancellationToken cancellationToken = default);
    Task DeleteAsync(string? imagePublicId, CancellationToken cancellationToken = default);
}
