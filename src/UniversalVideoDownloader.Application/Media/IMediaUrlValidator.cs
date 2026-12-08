using UniversalVideoDownloader.Domain.Media;

namespace UniversalVideoDownloader.Application.Media;

public interface IMediaUrlValidator
{
    Task<MediaUrlValidationResult> ValidateAsync(
        string? input,
        CancellationToken cancellationToken = default);
}