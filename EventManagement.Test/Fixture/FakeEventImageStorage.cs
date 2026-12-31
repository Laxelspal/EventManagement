using EventManagement.Application.Abstractions;

namespace EventManagement.Test.Fixture;

public sealed class FakeEventImageStorage : IEventImageStorage
{
    public Task<EventImageUploadResult> SaveAsync(
        EventImageUpload upload,
        CancellationToken cancellationToken = default)
    {
        string publicId = $"test-events/{Guid.NewGuid():N}";
        string imageUrl = $"https://res.cloudinary.com/test-cloud/image/upload/{publicId}.jpg";
        return Task.FromResult(new EventImageUploadResult(imageUrl, publicId));
    }

    public Task DeleteAsync(string? imagePublicId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
