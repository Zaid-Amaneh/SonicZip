namespace SonicZip.Services;

public record PcmReadResult(
    float[] Samples,        // interleaved [-1, 1] floats
    int Channels,
    int SampleRate,
    int BitsPerSample,
    long FramesPerChannel);

public interface IAudioSampleService
{
    /// <summary>
    /// Reads the entire audio file into an interleaved float array via NAudio.
    /// Works for both WAV and MP3. Reports read progress (0..1) if provided.
    /// </summary>
    Task<PcmReadResult> ReadSamplesAsync(string path, IProgress<double>? progress = null);

    /// <summary>
    /// Writes interleaved float samples as a 16-bit PCM WAV file
    /// (broadly playable — any media player accepts 16-bit PCM). Reports write progress (0..1) if provided.
    /// </summary>
    Task WriteWavAsync(string path, float[] samples, int channels, int sampleRate, IProgress<double>? progress = null);

    /// <summary>
    /// Resamples interleaved float samples from <paramref name="sourceRate"/> to
    /// <paramref name="targetRate"/> (high-quality WDL resampler). Returns the input
    /// unchanged when no resampling is needed. Synchronous (CPU-bound).
    /// </summary>
    float[] Resample(float[] samples, int channels, int sourceRate, int targetRate);

    /// <summary>
    /// Decodes any NAudio-supported audio file (WAV/MP3/M4A/AAC/WMA/AIFF…) to PCM and
    /// writes it out as a 16-bit WAV at the source's rate/channels. A standalone utility
    /// (independent of compression).
    /// </summary>
    Task ConvertToWavAsync(string sourcePath, string outputWavPath);
}
