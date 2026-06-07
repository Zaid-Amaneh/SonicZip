using SonicZip.Models;

namespace SonicZip.Services;

public interface ICompressionService
{
    /// <summary>
    /// Read PCM samples from <paramref name="sourcePath"/>, compress them using
    /// the algorithm + settings provided, and write the result to <paramref name="outputPath"/>.
    /// Reports real-time progress (fraction, running ratio, throughput) and supports cancellation.
    /// </summary>
    /// <returns>The report, or <c>null</c> if the operation was cancelled (no output file is written).</returns>
    Task<CompressionReport?> CompressAsync(
        string sourcePath,
        CompressionSettings settings,
        string outputPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Load a .sz file, decode it back to PCM samples, and write them out as a 16-bit WAV.
    /// </summary>
    /// <returns>The report, or <c>null</c> if the operation was cancelled (no output file is written).</returns>
    Task<CompressionReport?> DecompressAsync(
        string compressedPath,
        string outputWavPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
