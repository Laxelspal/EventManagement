namespace EventManagement.Application.Abstractions;

public sealed record EventImageUpload(
    Stream Content,
    string FileName,
    string ContentType,
    long Length);

public interface IEventImageStorage
{
    Task<string> SaveAsync(EventImageUpload upload, CancellationToken cancellationToken = default);
    Task DeleteAsync(string? imageUrl, CancellationToken cancellationToken = default);
}
