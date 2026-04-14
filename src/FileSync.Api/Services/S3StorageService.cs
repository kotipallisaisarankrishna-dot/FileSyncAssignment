using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using FileSync.Api.Options;

namespace FileSync.Api.Services;

public sealed class S3StorageService(IAmazonS3 s3, IOptions<FileSyncOptions> options, ILogger<S3StorageService> logger)
{
    private readonly string _bucket = options.Value.S3.BucketName;

    public async Task EnsureBucketAsync(CancellationToken ct)
    {
        try
        {
            await s3.HeadBucketAsync(new HeadBucketRequest { BucketName = _bucket }, ct);
            logger.LogInformation("Bucket {Bucket} already exists", _bucket);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            await s3.PutBucketAsync(new PutBucketRequest { BucketName = _bucket }, ct);
            logger.LogInformation("Created bucket {Bucket}", _bucket);
        }
    }

    public async Task PutObjectAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        var req = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType
        };
        await s3.PutObjectAsync(req, ct);
    }

    public async Task<GetObjectResponse> GetObjectAsync(string key, CancellationToken ct) =>
        await s3.GetObjectAsync(_bucket, key, ct);

    public string BuildObjectKey(Guid id, string fileName) => $"uploads/{id:N}/{fileName}";
}
