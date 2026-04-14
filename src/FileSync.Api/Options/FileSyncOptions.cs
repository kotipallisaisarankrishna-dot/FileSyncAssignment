namespace FileSync.Api.Options;

public sealed class FileSyncOptions
{
    public const string SectionName = "FileSync";

    public string ConnectionString { get; set; } = "Data Source=filesync.db";

    public S3Options S3 { get; set; } = new();

    /// <summary>Local folder registered as the sync root (CFAPI).</summary>
    public string SyncRootPath { get; set; } = @"C:\FileSyncDemo\SyncRoot";

    /// <summary>Folder where the API writes staged bytes for hydration callbacks.</summary>
    public string HydrationStagingPath { get; set; } = @"C:\FileSyncDemo\HydrationStaging";

    /// <summary>Optional full path to FileSync.Native.dll. If empty, loads from application directory.</summary>
    public string? NativeDllPath { get; set; }

    public sealed class S3Options
    {
        public string ServiceUrl { get; set; } = "http://localhost:4566";
        public string BucketName { get; set; } = "filesync-demo";
        public bool ForcePathStyle { get; set; } = true;
        public string AccessKey { get; set; } = "test";
        public string SecretKey { get; set; } = "test";
        public string Region { get; set; } = "us-east-1";
    }
}
