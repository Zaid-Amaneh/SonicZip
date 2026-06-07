using System.Diagnostics;
using System.IO;
using SonicZip.Compression;
using SonicZip.Models;

namespace SonicZip.Services;

public class CompressionService : ICompressionService
{
    private readonly IAudioSampleService _samples;

    public CompressionService(IAudioSampleService samples)
    {
        _samples = samples;
    }

    public async Task<CompressionReport> CompressAsync(
        string sourcePath,
        CompressionSettings settings,
        string outputPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();

        var pcm = await _samples.ReadSamplesAsync(sourcePath);
        cancellationToken.ThrowIfCancellationRequested();

        // Optional resample (requirement #6 "sample rate" setting). 0 = keep the source rate.
        float[] samples = pcm.Samples;
        int effectiveRate = pcm.SampleRate;
        if (settings.SampleRate > 0 && settings.SampleRate != pcm.SampleRate)
        {
            samples = await Task.Run(
                () => _samples.Resample(pcm.Samples, pcm.Channels, pcm.SampleRate, settings.SampleRate),
                cancellationToken);
            effectiveRate = settings.SampleRate;
        }

        var compressor = CompressorFactory.Create(settings.Algorithm);
        int originalBits = pcm.BitsPerSample <= 0 ? 16 : pcm.BitsPerSample;
        int outputBits = compressor.OutputBitsPerSample(settings);
        double ratio = outputBits > 0 ? (double)originalBits / outputBits : 0;
        long totalSamples = samples.LongLength;

        // Map the codec's 0..1 fraction into rich progress (ratio + throughput).
        var encodeSw = Stopwatch.StartNew();
        var inner = new SyncProgress<double>(f =>
        {
            if (progress is null) return;
            double secs = encodeSw.Elapsed.TotalSeconds;
            double samplesDone = f * totalSamples;
            double inputBytes = samplesDone * originalBits / 8.0;
            double speed = secs > 1e-6 ? inputBytes / secs / (1024.0 * 1024.0) : 0;
            progress.Report(new CompressionProgress(f, ratio, speed));
        });

        byte[] payload = await Task.Run(
            () => compressor.Encode(samples, settings, inner, cancellationToken),
            cancellationToken);

        var file = new CompressedAudioFile
        {
            Algorithm = settings.Algorithm,
            Channels = pcm.Channels,
            OriginalBitsPerSample = pcm.BitsPerSample,
            SampleRate = effectiveRate,
            TotalSampleFrames = samples.Length / pcm.Channels,
            StepSize = settings.StepSize,
            QuantizationLevels = settings.QuantizationLevels,
            Payload = payload
        };

        await Task.Run(() => file.Save(outputPath), cancellationToken);

        sw.Stop();
        long originalSize = new FileInfo(sourcePath).Length;
        long compressedSize = new FileInfo(outputPath).Length;

        return new CompressionReport
        {
            OriginalSizeBytes = originalSize,
            CompressedSizeBytes = compressedSize,
            ElapsedTime = sw.Elapsed,
            Settings = settings,
            SampleRate = effectiveRate,
            Channels = pcm.Channels,
            OriginalBitsPerSample = originalBits
        };
    }

    public async Task<CompressionReport> DecompressAsync(
        string compressedPath,
        string outputWavPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();

        var file = await Task.Run(() => CompressedAudioFile.Load(compressedPath), cancellationToken);
        var compressor = CompressorFactory.Create(file.Algorithm);
        var settings = file.ToSettings();

        int originalBits = file.OriginalBitsPerSample <= 0 ? 16 : file.OriginalBitsPerSample;
        int outputBits = compressor.OutputBitsPerSample(settings);
        double ratio = outputBits > 0 ? (double)originalBits / outputBits : 0;
        long totalSamples = file.TotalInterleavedSamples;

        var decodeSw = Stopwatch.StartNew();
        var inner = new SyncProgress<double>(f =>
        {
            if (progress is null) return;
            double secs = decodeSw.Elapsed.TotalSeconds;
            double samplesDone = f * totalSamples;
            double outputBytes = samplesDone * originalBits / 8.0;
            double speed = secs > 1e-6 ? outputBytes / secs / (1024.0 * 1024.0) : 0;
            progress.Report(new CompressionProgress(f, ratio, speed));
        });

        float[] decoded = await Task.Run(
            () => compressor.Decode(file.Payload, settings, file.TotalInterleavedSamples, inner, cancellationToken),
            cancellationToken);

        await _samples.WriteWavAsync(outputWavPath, decoded, file.Channels, file.SampleRate);

        sw.Stop();
        long compressedSize = new FileInfo(compressedPath).Length;
        long wavSize = new FileInfo(outputWavPath).Length;

        return new CompressionReport
        {
            OriginalSizeBytes = compressedSize,
            CompressedSizeBytes = wavSize,
            ElapsedTime = sw.Elapsed,
            Settings = settings,
            SampleRate = file.SampleRate,
            Channels = file.Channels,
            OriginalBitsPerSample = originalBits
        };
    }

    /// <summary>
    /// Minimal synchronous <see cref="IProgress{T}"/> — invokes the handler on the calling
    /// (background) thread. We deliberately avoid <see cref="Progress{T}"/> here because its
    /// SynchronizationContext posting would reorder/lag relative to the tight encode loop;
    /// the UI marshalling happens in the VM's own Progress&lt;CompressionProgress&gt;.
    /// </summary>
    private sealed class SyncProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;
        public SyncProgress(Action<T> handler) => _handler = handler;
        public void Report(T value) => _handler(value);
    }
}
