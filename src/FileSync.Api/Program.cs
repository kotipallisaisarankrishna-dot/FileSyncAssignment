using System.Runtime.InteropServices;
using Amazon.Runtime;
using Amazon.S3;
using FileSync.Api.Options;
using FileSync.Api.Services;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<FileSyncOptions>(builder.Configuration.GetSection(FileSyncOptions.SectionName));

builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    var opt = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<FileSyncOptions>>().Value.S3;
    var cfg = new AmazonS3Config
    {
        ServiceURL = opt.ServiceUrl,
        ForcePathStyle = opt.ForcePathStyle,
        AuthenticationRegion = opt.Region
    };
    var creds = new BasicAWSCredentials(opt.AccessKey, opt.SecretKey);
    return new AmazonS3Client(creds, cfg);
});

builder.Services.AddSingleton<DatabaseBootstrapper>();
builder.Services.AddSingleton<FileMetadataRepository>();
builder.Services.AddSingleton<S3StorageService>();
builder.Services.AddSingleton<NativeSyncBridge>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "FileSync API",
        Version = "v1",
        Description = "REST surface for the FileSync prototype: LocalStack S3, SQLite metadata, and CFAPI interop via FileSync.Native.dll."
    });
});

builder.Services.AddCors(p => p.AddPolicy("Dev", b =>
    b.AllowAnyHeader()
        .AllowAnyMethod()
        .SetIsOriginAllowed(_ => true)));

var app = builder.Build();

try
{
    var fsOpts = app.Services.GetRequiredService<IOptions<FileSyncOptions>>().Value;
    var nativePath = string.IsNullOrWhiteSpace(fsOpts.NativeDllPath)
        ? Path.Combine(AppContext.BaseDirectory, "FileSync.Native.dll")
        : fsOpts.NativeDllPath;
    if (File.Exists(nativePath))
        NativeLibrary.Load(nativePath);
}
catch (Exception ex)
{
    var log = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("NativeBootstrap");
    log.LogWarning(ex, "Native CFAPI DLL was not preloaded (optional until you build FileSync.Native).");
}

app.UseSwagger();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/swagger/v1/swagger.json", "FileSync v1");
    o.RoutePrefix = "swagger";
});

app.UseCors("Dev");
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<DatabaseBootstrapper>().EnsureCreated();
    await scope.ServiceProvider.GetRequiredService<S3StorageService>().EnsureBucketAsync(CancellationToken.None);
}

app.Run();
