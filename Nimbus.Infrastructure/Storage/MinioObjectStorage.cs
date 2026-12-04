using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Exceptions;
using Nimbus.Domain.Settings;

namespace Nimbus.Infrastructure.Storage;

/// <summary>
/// Implementation trên MinIO qua S3 API (AWSSDK.S3).
/// Dùng 2 client: <c>_client</c> gọi MinIO thật (endpoint nội bộ),
/// <c>_presigner</c> chỉ để ký URL với endpoint public (ký offline, không gọi mạng).
/// </summary>
public sealed class MinioObjectStorage : IObjectStorage, IDisposable
{
    private readonly IAmazonS3 _client;
    private readonly IAmazonS3 _presigner;
    private readonly bool _presignHttps;
    private readonly ILogger<MinioObjectStorage> _logger;

    public MinioObjectStorage(IOptions<MinioSettings> options, ILogger<MinioObjectStorage> logger)
    {
        _logger = logger;
        var settings = options.Value;
        var credentials = new BasicAWSCredentials(settings.AccessKey, settings.SecretKey);

        _client = new AmazonS3Client(credentials, BuildConfig(settings.Endpoint, settings.Region));

        var publicEndpoint = string.IsNullOrWhiteSpace(settings.PublicEndpoint) ? settings.Endpoint : settings.PublicEndpoint;
        _presigner = new AmazonS3Client(credentials, BuildConfig(publicEndpoint, settings.Region));
        _presignHttps = publicEndpoint.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    private static AmazonS3Config BuildConfig(string endpoint, string region) => new()
    {
        ServiceURL = endpoint,
        AuthenticationRegion = region,
        ForcePathStyle = true, // MinIO dùng path-style: http://host:9000/bucket/key
        // SDK v4 mặc định gửi CRC checksum cho mọi request; chỉ bật khi bắt buộc để tương thích MinIO
        RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
        ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
    };

    public async Task EnsureBucketExistsAsync(string bucket, CancellationToken ct = default)
    {
        await ExecuteAsync(async () =>
        {
            try
            {
                await _client.GetBucketLocationAsync(new GetBucketLocationRequest { BucketName = bucket }, ct);
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation("Bucket {Bucket} not found, creating it", bucket);
                await _client.PutBucketAsync(new PutBucketRequest { BucketName = bucket }, ct);
            }
        });
    }

    public Task<StorageObjectInfo> UploadAsync(string bucket, string key, Stream content, string contentType, CancellationToken ct = default)
        => ExecuteAsync(async () =>
        {
            // TransferUtility tự dùng multipart upload khi file > 16 MB, upload song song các part
            using var transfer = new TransferUtility(_client);
            await transfer.UploadAsync(new TransferUtilityUploadRequest
            {
                BucketName = bucket,
                Key = key,
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false,
            }, ct);

            return await GetInfoAsync(bucket, key, ct);
        });

    public Task<StorageObjectInfo> GetInfoAsync(string bucket, string key, CancellationToken ct = default)
        => ExecuteAsync(async () =>
        {
            var meta = await _client.GetObjectMetadataAsync(bucket, key, ct);
            return new StorageObjectInfo(meta.ContentLength, meta.ETag?.Trim('"'), meta.Headers.ContentType);
        });

    public Task<StorageObject> GetAsync(string bucket, string key, CancellationToken ct = default)
        => ExecuteAsync(async () =>
        {
            var response = await _client.GetObjectAsync(bucket, key, ct);
            return new StorageObject(response.ResponseStream, response.Headers.ContentType, response.ContentLength);
        });

    public Task DeleteAsync(string bucket, string key, CancellationToken ct = default)
        => ExecuteAsync(() => _client.DeleteObjectAsync(bucket, key, ct));

    public Task<string> GetPresignedDownloadUrlAsync(string bucket, string key, string downloadFileName, TimeSpan expiry)
        => ExecuteAsync(() => _presigner.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(expiry),
            Protocol = _presignHttps ? Protocol.HTTPS : Protocol.HTTP,
            ResponseHeaderOverrides =
            {
                ContentDisposition = $"attachment; filename*=UTF-8''{Uri.EscapeDataString(downloadFileName)}",
            },
        }));

    public Task<string> InitiateMultipartUploadAsync(string bucket, string key, string contentType, CancellationToken ct = default)
        => ExecuteAsync(async () =>
        {
            var response = await _client.InitiateMultipartUploadAsync(new InitiateMultipartUploadRequest
            {
                BucketName = bucket,
                Key = key,
                ContentType = contentType,
            }, ct);
            return response.UploadId;
        });

    public Task<string> UploadPartAsync(string bucket, string key, string uploadId, int partNumber, Stream content, long size, CancellationToken ct = default)
        => ExecuteAsync(async () =>
        {
            var response = await _client.UploadPartAsync(new UploadPartRequest
            {
                BucketName = bucket,
                Key = key,
                UploadId = uploadId,
                PartNumber = partNumber,
                PartSize = size,
                InputStream = content,
            }, ct);
            return response.ETag.Trim('"');
        });

    public Task<string> GetPresignedUploadPartUrlAsync(string bucket, string key, string uploadId, int partNumber, TimeSpan expiry)
        => ExecuteAsync(() => _presigner.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = bucket,
            Key = key,
            Verb = HttpVerb.PUT,
            UploadId = uploadId,
            PartNumber = partNumber,
            Expires = DateTime.UtcNow.Add(expiry),
            Protocol = _presignHttps ? Protocol.HTTPS : Protocol.HTTP,
        }));

    public Task<List<StoragePart>> ListPartsAsync(string bucket, string key, string uploadId, CancellationToken ct = default)
        => ExecuteAsync(async () =>
        {
            var parts = new List<StoragePart>();
            int? marker = null;
            ListPartsResponse response;
            do
            {
                response = await _client.ListPartsAsync(new ListPartsRequest
                {
                    BucketName = bucket,
                    Key = key,
                    UploadId = uploadId,
                    PartNumberMarker = marker?.ToString(),
                }, ct);

                parts.AddRange((response.Parts ?? []).Select(p =>
                    new StoragePart(p.PartNumber ?? 0, p.ETag.Trim('"'), p.Size ?? 0)));
                marker = response.NextPartNumberMarker;
            } while (response.IsTruncated == true);

            return parts;
        });

    public Task<string?> CompleteMultipartUploadAsync(string bucket, string key, string uploadId, IEnumerable<StoragePart> parts, CancellationToken ct = default)
        => ExecuteAsync(async () =>
        {
            var response = await _client.CompleteMultipartUploadAsync(new CompleteMultipartUploadRequest
            {
                BucketName = bucket,
                Key = key,
                UploadId = uploadId,
                PartETags = parts.OrderBy(p => p.PartNumber).Select(p => new PartETag(p.PartNumber, p.ETag)).ToList(),
            }, ct);
            return response.ETag?.Trim('"');
        });

    public Task AbortMultipartUploadAsync(string bucket, string key, string uploadId, CancellationToken ct = default)
        => ExecuteAsync(() => _client.AbortMultipartUploadAsync(bucket, key, uploadId, ct));

    /// <summary>Chuyển lỗi S3 thành AppException theo chuẩn ReturnCodes.</summary>
    private async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "NoSuchUpload")
        {
            throw new AppException(ReturnCodes.UploadSessionNotFound, innerException: ex);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "NoSuchKey" || ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new AppException(ReturnCodes.FileNotFound, innerException: ex);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "InvalidPart" or "InvalidPartOrder" or "EntityTooSmall")
        {
            throw new AppException(ReturnCodes.InvalidPart, message: ex.Message, innerException: ex);
        }
        catch (AmazonServiceException ex)
        {
            _logger.LogError(ex, "MinIO error {ErrorCode}: {Message}", ex.ErrorCode, ex.Message);
            throw new AppException(ReturnCodes.StorageError, message: $"Object storage error: {ex.ErrorCode}", innerException: ex);
        }
        catch (AmazonClientException ex)
        {
            _logger.LogError(ex, "Cannot reach MinIO: {Message}", ex.Message);
            throw new AppException(ReturnCodes.StorageError, message: "Object storage is unavailable", innerException: ex);
        }
    }

    private Task ExecuteAsync(Func<Task> action) => ExecuteAsync(async () =>
    {
        await action();
        return true;
    });

    public void Dispose()
    {
        _client.Dispose();
        _presigner.Dispose();
    }
}
