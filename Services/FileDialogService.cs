using Microsoft.Win32;

namespace SonicZip.Services;

public class FileDialogService : IFileDialogService
{
    public string? PickAudioFile()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open audio file",
            Filter = "Audio files (*.wav;*.mp3)|*.wav;*.mp3|WAV files (*.wav)|*.wav|MP3 files (*.mp3)|*.mp3"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickCompressedFile()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open compressed file",
            Filter = "SonicZip files (*.sz)|*.sz"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickSaveCompressed(string? suggestedName = null)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Save compressed file",
            Filter = "SonicZip files (*.sz)|*.sz",
            DefaultExt = ".sz",
            AddExtension = true,
            FileName = suggestedName ?? "compressed.sz"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickSaveWav(string? suggestedName = null)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Save decompressed WAV",
            Filter = "WAV files (*.wav)|*.wav",
            DefaultExt = ".wav",
            AddExtension = true,
            FileName = suggestedName ?? "decompressed.wav"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickSaveText(string? suggestedName = null)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Export report",
            Filter = "Text files (*.txt)|*.txt",
            DefaultExt = ".txt",
            AddExtension = true,
            FileName = suggestedName ?? "SonicZip_report.txt"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? PickAnyAudioFile()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select an audio file to convert to WAV",
            Filter = "Audio files|*.wav;*.mp3;*.m4a;*.aac;*.wma;*.aiff;*.aif;*.flac;*.ogg|All files (*.*)|*.*"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }
}
