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

    public async Task<CompressionReport?> CompressAsync(
        string sourcePath,
        CompressionSettings settings,
        string outputPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        long originalSize = new FileInfo(sourcePath).Length;

        var compressor = CompressorFactory.Create(settings.Algorithm);
        int outputBits = compressor.OutputBitsPerSample(settings);
        // Refined once the source bit depth is known (after reading); start with a 16-bit assumption.
        double ratio = outputBits > 0 ? 16.0 / outputBits : 0;

        // Progress spans ALL phases. For WAV input the read is near-instant (already raw PCM),
        // so give read a small slice and let encode (the real work) own most of the bar —
        // otherwise the bar would jump straight to the middle. Read 0..10%, encode 10..98%, save → 100%.
        void Report(double frac)
        {
            if (progress is null) return;
            double secs = sw.Elapsed.TotalSeconds;
            double speed = secs > 1e-6 ? frac * originalSize / secs / (1024.0 * 1024.0) : 0;
            progress.Report(new CompressionProgress(frac, ratio, speed));
        }
        const double wRead = 0.10, wEncode = 0.88;

        var pcm = await _samples.ReadSamplesAsync(
            sourcePath, new SyncProgress<double>(f => Report(f * wRead)));
        if (cancellationToken.IsCancellationRequested) return null;

        // Optional resample (requirement #6 "sample rate" setting). 0 = keep the source rate.
        float[] samples = pcm.Samples;
        int effectiveRate = pcm.SampleRate;
        if (settings.SampleRate > 0 && settings.SampleRate != pcm.SampleRate)
        {
            samples = await Task.Run(
                () => _samples.Resample(pcm.Samples, pcm.Channels, pcm.SampleRate, settings.SampleRate));
            effectiveRate = settings.SampleRate;
        }

        int originalBits = pcm.BitsPerSample <= 0 ? 16 : pcm.BitsPerSample;
        ratio = outputBits > 0 ? (double)originalBits / outputBits : 0;

        byte[] payload = await Task.Run(
            () => compressor.Encode(samples, settings,
                new SyncProgress<double>(f => Report(wRead + f * wEncode)), cancellationToken));

        // Cancelled mid-encode → discard partial work, write nothing.
        if (cancellationToken.IsCancellationRequested) return null;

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

        await Task.Run(() => file.Save(outputPath));
        Report(1.0);

        sw.Stop();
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

    public async Task<CompressionReport?> DecompressAsync(
        string compressedPath,
        string outputWavPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();

        var file = await Task.Run(() => CompressedAudioFile.Load(compressedPath));
        var compressor = CompressorFactory.Create(file.Algorithm);
        var settings = file.ToSettings();

        int originalBits = file.OriginalBitsPerSample <= 0 ? 16 : file.OriginalBitsPerSample;
        int outputBits = compressor.OutputBitsPerSample(settings);
        double ratio = outputBits > 0 ? (double)originalBits / outputBits : 0;
        long totalOutBytes = (long)file.TotalInterleavedSamples * 2; // 16-bit WAV output

        // Progress spans BOTH phases: decode 0..50%, write WAV 50..100%.
        void Report(double frac)
        {
            if (progress is null) return;
            double secs = sw.Elapsed.TotalSeconds;
            double speed = secs > 1e-6 ? frac * totalOutBytes / secs / (1024.0 * 1024.0) : 0;
            progress.Report(new CompressionProgress(frac, ratio, speed));
        }
        const double wDecode = 0.50, wWrite = 0.50;

        float[] decoded = await Task.Run(
            () => compressor.Decode(file.Payload, settings, file.TotalInterleavedSamples,
                new SyncProgress<double>(f => Report(f * wDecode)), cancellationToken));

        // Cancelled mid-decode → discard, write no WAV.
        if (cancellationToken.IsCancellationRequested) return null;

        await _samples.WriteWavAsync(outputWavPath, decoded, file.Channels, file.SampleRate,
            new SyncProgress<double>(f => Report(wDecode + f * wWrite)));
        Report(1.0);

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
