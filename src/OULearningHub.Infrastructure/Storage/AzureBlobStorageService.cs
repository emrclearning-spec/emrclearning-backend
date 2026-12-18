using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.Extensions.Options;
using OULearningHub.Application.Common;
using OULearningHub.Application.DTOs;
using OULearningHub.Application.Interfaces;
using OULearningHub.Domain.Exceptions;

namespace OULearningHub.Infrastructure.Storage;

/// <summary>
/// Private-container Azure Blob Storage service enforcing extension allowlists,
/// MIME content-type checks, magic-byte inspection, and short-lived Read SAS URLs.
/// </summary>
public sealed class AzureBlobStorageService : IAzureBlobStorageService
{
    private static readonly Dictionary<string, (long MaxBytes, HashSet<string> Extensions, HashSet<string> ContentTypes)> ContainerRules =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["thumbnails"] = (
                5 * 1024 * 1024,
                new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" },
                new(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/webp" }
            ),
            ["videos"] = (
                500L * 1024 * 1024,
                new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".webm", ".mov" },
                new(StringComparer.OrdinalIgnoreCase) { "video/mp4", "video/webm", "video/quicktime" }
            ),
            ["materials"] = (
                25 * 1024 * 1024,
                new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".docx", ".pptx", ".zip" },
                new(StringComparer.OrdinalIgnoreCase)
                {
                    "application/pdf",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                    "application/zip"
                }
            ),
            ["offline-packages"] = (
                250L * 1024 * 1024,
                new(StringComparer.OrdinalIgnoreCase) { ".zip" },
                new(StringComparer.OrdinalIgnoreCase) { "application/zip" }
            )
        };

    private readonly AzureBlobOptions _options;
    private readonly BlobServiceClient? _blobServiceClient;

    public AzureBlobStorageService(IOptions<AzureBlobOptions> options)
    {
        _options = options.Value;
        if (!string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            _blobServiceClient = new BlobServiceClient(_options.ConnectionString);
        }
    }

    public async Task<BlobUploadResultDto> UploadValidatedBlobAsync(
        string containerKey,
        Stream content,
        string fileName,
        string declaredContentType,
        long sizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (!ContainerRules.TryGetValue(containerKey, out var rules))
        {
            throw new DomainException("Unsupported blob container key.", "invalid_container", 400);
        }

        if (sizeBytes <= 0 || sizeBytes > rules.MaxBytes)
        {
            throw new DomainException(
                $"File size exceeds limit ({rules.MaxBytes / (1024 * 1024)} MB).",
                "invalid_file_size",
                400
            );
        }

        var safeOriginalName = Path.GetFileName(fileName);
        var ext = Path.GetExtension(safeOriginalName);
        if (string.IsNullOrWhiteSpace(ext) || !rules.Extensions.Contains(ext))
        {
            throw new DomainException("Disallowed file extension.", "invalid_file_type", 400);
        }

        if (!rules.ContentTypes.Contains(declaredContentType))
        {
            throw new DomainException("Disallowed MIME content type.", "invalid_mime_type", 400);
        }

        await ValidateMagicHeaderAsync(ext, content, cancellationToken);

        var containerName = ResolveContainerName(containerKey);
        var blobPath = $"{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}{ext.ToLowerInvariant()}";

        var client = RequireBlobClient();
        var containerClient = client.GetBlobContainerClient(containerName);
        await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);

        var blobClient = containerClient.GetBlobClient(blobPath);
        content.Position = 0;
        await blobClient.UploadAsync(
            content,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = declaredContentType,
                    CacheControl = "private, max-age=3600"
                }
            },
            cancellationToken
        );

        var sasUrl = GenerateReadSasUrl(containerKey, blobPath, TimeSpan.FromMinutes(_options.SasExpirationMinutes));
        return new BlobUploadResultDto(blobPath, containerName, safeOriginalName, declaredContentType, sizeBytes, sasUrl);
    }

    public string GenerateReadSasUrl(string containerKey, string blobPath, TimeSpan lifetime)
    {
        var client = RequireBlobClient();
        var containerName = ResolveContainerName(containerKey);
        var blobClient = client.GetBlobContainerClient(containerName).GetBlobClient(blobPath);

        if (!blobClient.CanGenerateSasUri)
        {
            throw new InvalidOperationException(
                "BlobClient cannot generate SAS URI; ensure shared key credentials are configured."
            );
        }

        var sasBuilder = new BlobSasBuilder
        {
            BlobContainerName = containerName,
            BlobName = blobPath,
            Resource = "b",
            StartsOn = DateTimeOffset.UtcNow.AddMinutes(-1),
            ExpiresOn = DateTimeOffset.UtcNow.Add(lifetime)
        };
        sasBuilder.SetPermissions(BlobSasPermissions.Read);
        return blobClient.GenerateSasUri(sasBuilder).ToString();
    }

    public async Task DeleteIfExistsAsync(string containerKey, string blobPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(blobPath) || _blobServiceClient is null) return;
        var containerName = ResolveContainerName(containerKey);
        var blobClient = _blobServiceClient.GetBlobContainerClient(containerName).GetBlobClient(blobPath);
        await blobClient.DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken);
    }

    private BlobServiceClient RequireBlobClient() =>
        _blobServiceClient
        ?? throw new DomainException("Azure Blob Storage connection string is not configured.", "storage_not_configured", 503);

    private string ResolveContainerName(string containerKey) =>
        containerKey.ToLowerInvariant() switch
        {
            "thumbnails" => _options.ThumbnailsContainer,
            "videos" => _options.VideosContainer,
            "materials" => _options.MaterialsContainer,
            "offline-packages" => _options.OfflinePackagesContainer,
            _ => throw new DomainException("Unknown container key.", "invalid_container", 400)
        };

    private static async Task ValidateMagicHeaderAsync(string ext, Stream stream, CancellationToken ct)
    {
        if (!stream.CanSeek) return;
        var header = new byte[12];
        stream.Position = 0;
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length), ct);
        stream.Position = 0;

        if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            if (read < 4 || header[0] != 0x25 || header[1] != 0x50 || header[2] != 0x44 || header[3] != 0x46)
                throw new DomainException("File header does not match valid PDF signature.", "invalid_file_signature", 400);
        }
        else if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            if (read < 4 || header[0] != 0x89 || header[1] != 0x50 || header[2] != 0x4E || header[3] != 0x47)
                throw new DomainException("File header does not match valid PNG signature.", "invalid_file_signature", 400);
        }
        else if (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            if (read < 3 || header[0] != 0xFF || header[1] != 0xD8 || header[2] != 0xFF)
                throw new DomainException("File header does not match valid JPEG signature.", "invalid_file_signature", 400);
        }
        else if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase) || ext.Equals(".docx", StringComparison.OrdinalIgnoreCase) || ext.Equals(".pptx", StringComparison.OrdinalIgnoreCase))
        {
            if (read < 2 || header[0] != 0x50 || header[1] != 0x4B)
                throw new DomainException("File header does not match valid ZIP/Office archive signature.", "invalid_file_signature", 400);
        }
    }
}
