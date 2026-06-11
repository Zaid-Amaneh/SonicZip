using SonicZip.Models;

namespace SonicZip.Compression;

public interface ICompressor
{
    CompressionAlgorithm Algorithm { get; }

    
    int OutputBitsPerSample(CompressionSettings settings);

    byte[] Encode(float[] samples, CompressionSettings settings,
                  IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    float[] Decode(byte[] payload, CompressionSettings settings, int expectedSampleCount,
                   IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}
