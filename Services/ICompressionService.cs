using SonicZip.Models;

namespace SonicZip.Services;

public interface ICompressionService
{
    Task<CompressionReport?> CompressAsync(
        string sourcePath,
        CompressionSettings settings,
        string outputPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<CompressionReport?> DecompressAsync(
        string compressedPath,
        string outputWavPath,
        IProgress<CompressionProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
