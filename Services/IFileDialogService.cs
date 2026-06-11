namespace SonicZip.Services;

public interface IFileDialogService
{
    string? PickAudioFile();

    string? PickCompressedFile();

    string? PickSaveCompressed(string? suggestedName = null);

    string? PickSaveWav(string? suggestedName = null);

    string? PickSaveText(string? suggestedName = null);

    string? PickAnyAudioFile();
}
