using System.Windows;
using SonicZip.Services;
using SonicZip.ViewModels;

namespace SonicZip;

public partial class App : Application
{
    private IPlaybackService? _playback;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var fileDialog = new FileDialogService();
        var audioFiles = new AudioFileService();
        var audioSamples = new AudioSampleService();
        var compression = new CompressionService(audioSamples);
        _playback = new PlaybackService();

        var vm = new MainViewModel(fileDialog, audioFiles, _playback, compression, audioSamples);

        var window = new MainWindow { DataContext = vm };
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _playback?.Dispose();
        base.OnExit(e);
    }
}
