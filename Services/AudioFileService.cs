using System.IO;
using NAudio.Wave;
using SonicZip.Models;

namespace SonicZip.Services;

public class AudioFileService : IAudioFileService
{
    public Task<AudioFile> LoadAsync(string path) => Task.Run(() =>
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Audio file not found.", path);

        var info = new FileInfo(path);

        using var reader = new AudioFileReader(path);
        var fmt = reader.WaveFormat;

        return new AudioFile
        {
            FilePath = path,
            Properties = new AudioProperties
            {
                FileSizeBytes = info.Length,
                Duration = reader.TotalTime,
                SampleRate = fmt.SampleRate,
                Channels = fmt.Channels,
                BitsPerSample = fmt.BitsPerSample,
                BitRate = fmt.AverageBytesPerSecond * 8,
                Encoding = fmt.Encoding.ToString()
            }
        };
    });
}
