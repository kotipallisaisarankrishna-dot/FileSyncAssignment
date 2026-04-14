using System.IO;
using System.Windows;
using Microsoft.Win32;
using FileSync.App.Wpf.ViewModels;

namespace FileSync.App.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        Loaded += async (_, _) => await _vm.RefreshAsync();
    }

    private async void Refresh_OnClick(object sender, RoutedEventArgs e) => await _vm.RefreshAsync();

    private async void PickFiles_OnClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Multiselect = true, Filter = "All files|*.*" };
        if (dlg.ShowDialog() == true)
            await _vm.UploadPathsAsync(dlg.FileNames);
    }

    private async void Stage_OnClick(object sender, RoutedEventArgs e) => await _vm.StageHydrationAsync();

    private async void Download_OnClick(object sender, RoutedEventArgs e) => await _vm.DownloadSelectedAsync();

    private async void RegisterRoot_OnClick(object sender, RoutedEventArgs e) => await _vm.RegisterSyncRootAsync();

    private async void SetStaging_OnClick(object sender, RoutedEventArgs e) => await _vm.SetStagingAsync();

    private async void Placeholder_OnClick(object sender, RoutedEventArgs e) => await _vm.CreatePlaceholderAsync();

    private void Window_OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effects = DragDropEffects.Copy;
        else
            e.Effects = DragDropEffects.None;

        e.Handled = true;
    }

    private async void Window_OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            var files = paths.Where(File.Exists).ToArray();
            if (files.Length > 0)
                await _vm.UploadPathsAsync(files);
        }
    }
}
