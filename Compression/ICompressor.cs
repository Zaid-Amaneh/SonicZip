using SonicZip.Models;

namespace SonicZip.Compression;

/// <summary>
/// A pure-C# audio compressor. Has zero WPF/UI dependencies — easy to unit test.
/// Operates on interleaved float-PCM samples in the range [-1, 1].
/// </summary>
public interface ICompressor
{
    CompressionAlgorithm Algorithm { get; }

    /// <summary>
    /// Output bits emitted per input sample for the given settings. Used to compute the
    /// expected compression ratio (16-bit PCM ÷ this) without running the codec.
    /// DM/ADM = 1; DPCM = its quantization bit depth.
    /// </summary>
    int OutputBitsPerSample(CompressionSettings settings);

    /// <summary>
    /// Encode interleaved float samples into algorithm-specific compressed bytes.
    /// Reports progress (fraction 0..1) periodically and honours cancellation.
    /// </summary>
    byte[] Encode(float[] samples, CompressionSettings settings,
                  IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Decode the algorithm-specific payload back into interleaved float samples.
    /// <paramref name="expectedSampleCount"/> is the total number of interleaved samples
    /// (frames × channels) that should be produced.
    /// </summary>
    float[] Decode(byte[] payload, CompressionSettings settings, int expectedSampleCount,
                   IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}
