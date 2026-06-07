using SonicZip.Models;

namespace SonicZip.Services;

public interface IAudioFileService
{
    Task<AudioFile> LoadAsync(string path);
}
