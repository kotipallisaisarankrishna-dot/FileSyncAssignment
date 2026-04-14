using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Extensions.Configuration;
using FileSync.App.Wpf.Models;

namespace FileSync.App.Wpf.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http = new();
    private readonly DispatcherTimer _timer;
    private bool _autoRefresh;
    private string _apiBaseUrl = "http://localhost:5012";
    private string _status = "Ready.";
    private FileItemDto? _selectedFile;
    private string _syncRootPath = @"C:\FileSyncDemo\SyncRoot";
    private string _stagingPath = @"C:\FileSyncDemo\HydrationStaging";

    public MainViewModel()
    {
        var cfg = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .Build();
        ApiBaseUrl = cfg["Api:BaseUrl"] ?? ApiBaseUrl;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5), IsEnabled = false };
        _timer.Tick += async (_, _) => await RefreshAsync();
    }

    public ObservableCollection<FileItemDto> Files { get; } = new();

    public string ApiBaseUrl
    {
        get => _apiBaseUrl;
        set { _apiBaseUrl = value; OnPropertyChanged(); }
    }

    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(); }
    }

    public FileItemDto? SelectedFile
    {
        get => _selectedFile;
        set { _selectedFile = value; OnPropertyChanged(); }
    }

    public string SyncRootPath
    {
        get => _syncRootPath;
        set { _syncRootPath = value; OnPropertyChanged(); }
    }

    public string StagingPath
    {
        get => _stagingPath;
        set { _stagingPath = value; OnPropertyChanged(); }
    }

    public bool AutoRefreshEnabled
    {
        get => _autoRefresh;
        set
        {
            _autoRefresh = value;
            _timer.IsEnabled = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public async Task RefreshAsync()
    {
        try
        {
            var root = ApiBaseUrl.TrimEnd('/');
            var list = await _http.GetFromJsonAsync<List<FileItemDto>>($"{root}/api/files", JsonOptions);
            Files.Clear();
            if (list is not null)
            {
                foreach (var item in list)
                    Files.Add(item);
            }

            Status = $"Refreshed at {DateTime.Now:T} ({Files.Count} items).";
        }
        catch (Exception ex)
        {
            Status = $"Refresh failed: {ex.Message}";
        }
    }

    public async Task UploadPathsAsync(IEnumerable<string> paths)
    {
        var root = ApiBaseUrl.TrimEnd('/');
        foreach (var path in paths)
        {
            try
            {
                await using var fs = File.OpenRead(path);
                using var content = new MultipartFormDataContent();
                var stream = new StreamContent(fs);
                stream.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                content.Add(stream, "file", Path.GetFileName(path));

                var resp = await _http.PostAsync($"{root}/api/files/upload", content);
                resp.EnsureSuccessStatusCode();
                Status = $"Uploaded {Path.GetFileName(path)}.";
            }
            catch (Exception ex)
            {
                Status = $"Upload failed ({path}): {ex.Message}";
            }
        }

        await RefreshAsync();
    }

    public async Task StageHydrationAsync()
    {
        if (SelectedFile is null)
        {
            Status = "Select a file first.";
            return;
        }

        try
        {
            var root = ApiBaseUrl.TrimEnd('/');
            var resp = await _http.PostAsync($"{root}/api/files/{SelectedFile.Id}/stage-hydration", null);
            resp.EnsureSuccessStatusCode();
            Status = $"Staged hydration payload for {SelectedFile.Name}.";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Status = $"Stage hydration failed: {ex.Message}";
        }
    }

    public async Task DownloadSelectedAsync()
    {
        if (SelectedFile is null)
        {
            Status = "Select a file first.";
            return;
        }

        try
        {
            var root = ApiBaseUrl.TrimEnd('/');
            var resp = await _http.GetAsync($"{root}/api/files/{SelectedFile.Id}/download");
            resp.EnsureSuccessStatusCode();
            await using var ms = await resp.Content.ReadAsStreamAsync();
            var dest = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FileSyncDownloads", SelectedFile.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            await using var fs = File.Create(dest);
            await ms.CopyToAsync(fs);
            Status = $"Saved download to {dest}.";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Status = $"Download failed: {ex.Message}";
        }
    }

    public async Task RegisterSyncRootAsync()
    {
        try
        {
            var root = ApiBaseUrl.TrimEnd('/');
            var resp = await _http.PostAsJsonAsync($"{root}/api/sync/register-root", new { path = SyncRootPath });
            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadAsStringAsync();
            Status = $"register-root: {body}";
        }
        catch (Exception ex)
        {
            Status = $"register-root failed: {ex.Message}";
        }
    }

    public async Task SetStagingAsync()
    {
        try
        {
            var root = ApiBaseUrl.TrimEnd('/');
            var resp = await _http.PostAsJsonAsync($"{root}/api/sync/staging", new { path = StagingPath });
            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadAsStringAsync();
            Status = $"staging: {body}";
        }
        catch (Exception ex)
        {
            Status = $"staging failed: {ex.Message}";
        }
    }

    public async Task CreatePlaceholderAsync()
    {
        if (SelectedFile is null)
        {
            Status = "Select a file first.";
            return;
        }

        try
        {
            var root = ApiBaseUrl.TrimEnd('/');
            var relative = SelectedFile.Name.Replace('/', '_').Replace('\\', '_');
            var resp = await _http.PostAsJsonAsync(
                $"{root}/api/sync/placeholder",
                new { fileId = SelectedFile.Id, relativePath = relative });
            resp.EnsureSuccessStatusCode();
            var body = await resp.Content.ReadAsStringAsync();
            Status = $"placeholder: {body}";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Status = $"placeholder failed: {ex.Message}";
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
