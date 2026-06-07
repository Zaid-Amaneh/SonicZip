using SonicZip.Compression.Algorithms;
using SonicZip.Models;

namespace SonicZip.Compression;

/// <summary>
/// Maps a <see cref="CompressionAlgorithm"/> enum value to its <see cref="ICompressor"/> implementation.
/// Returns a fresh instance each call (compressors are stateless — instances are cheap).
/// </summary>
public static class CompressorFactory
{
    public static ICompressor Create(CompressionAlgorithm algorithm) => algorithm switch
    {
        CompressionAlgorithm.DeltaModulation => new DeltaModulation(),
        CompressionAlgorithm.AdaptiveDeltaModulation => new AdaptiveDeltaModulation(),
        CompressionAlgorithm.DPCM => new Dpcm(),
        CompressionAlgorithm.NonlinearQuantization => new NonlinearQuantization(),
        _ => throw new NotImplementedException(
            $"Algorithm '{algorithm}' is not implemented yet.")
    };

    /// <summary>Returns algorithms currently usable in the UI (others throw on use).</summary>
    public static IReadOnlyList<CompressionAlgorithm> SupportedAlgorithms { get; } =
    [
        CompressionAlgorithm.DeltaModulation,
        CompressionAlgorithm.AdaptiveDeltaModulation,
        CompressionAlgorithm.DPCM,
        CompressionAlgorithm.NonlinearQuantization
    ];
}
