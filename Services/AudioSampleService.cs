using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SonicZip.Services;

public class AudioSampleService : IAudioSampleService
{
    public Task<PcmReadResult> ReadSamplesAsync(string path, IProgress<double>? progress = null) => Task.Run(() =>
    {
        using var reader = new AudioFileReader(path);
        var fmt = reader.WaveFormat;

        // AudioFileReader returns 32-bit float PCM regardless of source format.
        // 1 frame == (channels × float) interleaved.
        long totalFloats = Math.Max(1, (long)Math.Ceiling(reader.Length / (double)sizeof(float)));
        var samples = new float[totalFloats];

        int offset = 0;
        const int chunk = 1 << 16; // 64K floats at a time
        var buffer = new float[chunk];
        int read;
        while ((read = reader.Read(buffer, 0, chunk)) > 0)
        {
            // Grow defensively in case Length was slightly underestimated.
            if (offset + read > samples.Length)
                Array.Resize(ref samples, offset + read);
            Array.Copy(buffer, 0, samples, offset, read);
            offset += read;
            progress?.Report(Math.Min(1.0, (double)offset / totalFloats));
        }

        // Trim any over-allocation from rounding.
        if (offset != samples.Length)
            Array.Resize(ref samples, offset);

        progress?.Report(1.0);
        long framesPerChannel = offset / fmt.Channels;

        return new PcmReadResult(
            Samples: samples,
            Channels: fmt.Channels,
            SampleRate: fmt.SampleRate,
            BitsPerSample: fmt.BitsPerSample,
            FramesPerChannel: framesPerChannel);
    });

    public Task WriteWavAsync(string path, float[] samples, int channels, int sampleRate, IProgress<double>? progress = null) => Task.Run(() =>
    {
        var format = new WaveFormat(sampleRate, 16, channels);
        using var writer = new WaveFileWriter(path, format);

        // Convert float [-1, 1] → int16 in 64K-sample chunks (one Write call per chunk,
        // far faster than writing 2 bytes at a time), reporting progress as we go.
        int n = samples.Length;
        const int chunkSamples = 1 << 16;
        var buf = new byte[chunkSamples * 2];
        int reportEvery = Math.Max(1, n / 100), nextReport = 0, bi = 0;

        for (int i = 0; i < n; i++)
        {
            float s = samples[i];
            if (s > 1f) s = 1f;
            else if (s < -1f) s = -1f;
            short pcm = (short)(s * short.MaxValue);
            buf[bi++] = (byte)(pcm & 0xFF);
            buf[bi++] = (byte)((pcm >> 8) & 0xFF);
            if (bi == buf.Length) { writer.Write(buf, 0, bi); bi = 0; }
            if (i >= nextReport) { progress?.Report((double)i / n); nextReport += reportEvery; }
        }
        if (bi > 0) writer.Write(buf, 0, bi);
        progress?.Report(1.0);
    });

    public float[] Resample(float[] samples, int channels, int sourceRate, int targetRate)
    {
        if (targetRate <= 0 || targetRate == sourceRate || samples.Length == 0)
            return samples;

        ISampleProvider source = new FloatArraySampleProvider(samples, sourceRate, channels);
        var resampler = new WdlResamplingSampleProvider(source, targetRate);

        // Pre-size to the expected output length, then read all frames.
        long inputFrames = samples.Length / channels;
        long estFrames = (long)Math.Ceiling(inputFrames * (double)targetRate / sourceRate);
        var output = new float[(estFrames + 8) * channels];

        int total = 0;
        var buffer = new float[channels * 4096];
        int read;
        while ((read = resampler.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (total + read > output.Length)
                Array.Resize(ref output, Math.Max(output.Length * 2, total + read));
            Array.Copy(buffer, 0, output, total, read);
            total += read;
        }

        if (total != output.Length)
            Array.Resize(ref output, total);
        return output;
    }

    public async Task ConvertToWavAsync(string sourcePath, string outputWavPath)
    {
        // Reuse the existing read (decodes any supported format → float PCM) + WAV writer.
        var pcm = await ReadSamplesAsync(sourcePath);
        await WriteWavAsync(outputWavPath, pcm.Samples, pcm.Channels, pcm.SampleRate);
    }

    /// <summary>Exposes an in-memory interleaved float[] as an NAudio <see cref="ISampleProvider"/>.</summary>
    private sealed class FloatArraySampleProvider : ISampleProvider
    {
        private readonly float[] _data;
        private int _pos;

        public FloatArraySampleProvider(float[] data, int sampleRate, int channels)
        {
            _data = data;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            int n = Math.Min(count, _data.Length - _pos);
            if (n <= 0) return 0;
            Array.Copy(_data, _pos, buffer, offset, n);
            _pos += n;
            return n;
        }
    }
}
