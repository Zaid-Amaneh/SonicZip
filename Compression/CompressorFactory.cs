using SonicZip.Compression.Algorithms;
using SonicZip.Models;

namespace SonicZip.Compression;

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

    public static IReadOnlyList<CompressionAlgorithm> SupportedAlgorithms { get; } =
    [
        CompressionAlgorithm.DeltaModulation,
        CompressionAlgorithm.AdaptiveDeltaModulation,
        CompressionAlgorithm.DPCM,
        CompressionAlgorithm.NonlinearQuantization
    ];
}
