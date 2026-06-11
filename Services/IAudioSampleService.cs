namespace SonicZip.Services;

public record PcmReadResult(
    float[] Samples,        // interleaved [-1, 1] floats
    int Channels,
    int SampleRate,
    int BitsPerSample,
    long FramesPerChannel);

public interface IAudioSampleService
{
   
    Task<PcmReadResult> ReadSamplesAsync(string path, IProgress<double>? progress = null);

    Task WriteWavAsync(string path, float[] samples, int channels, int sampleRate, IProgress<double>? progress = null);

    float[] Resample(float[] samples, int channels, int sourceRate, int targetRate);

    Task ConvertToWavAsync(string sourcePath, string outputWavPath);
}
