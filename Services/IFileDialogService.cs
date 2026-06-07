namespace SonicZip.Services;

public interface IFileDialogService
{
    /// <summary>Open dialog filtered to .wav / .mp3. Returns null if user cancels.</summary>
    string? PickAudioFile();

    /// <summary>Open dialog filtered to .sz. Returns null if user cancels.</summary>
    string? PickCompressedFile();

    /// <summary>Save dialog for .sz files. <paramref name="suggestedName"/> pre-fills the filename.</summary>
    string? PickSaveCompressed(string? suggestedName = null);

    /// <summary>Save dialog for .wav files. <paramref name="suggestedName"/> pre-fills the filename.</summary>
    string? PickSaveWav(string? suggestedName = null);

    /// <summary>Save dialog for .txt files (report export). <paramref name="suggestedName"/> pre-fills the filename.</summary>
    string? PickSaveText(string? suggestedName = null);

    /// <summary>Open dialog with a broad audio filter (for the convert-to-WAV utility). Null if cancelled.</summary>
    string? PickAnyAudioFile();
}
