using SonicZip.Models;

namespace SonicZip.Compression.Algorithms;

public class Dpcm : ICompressor
{
    public CompressionAlgorithm Algorithm => CompressionAlgorithm.DPCM;

    private const float ResidualRange = 1.0f; 

    private static int BitsFor(CompressionSettings settings)
    {
        int levels = Math.Max(4, settings.QuantizationLevels);
        int bits = (int)Math.Round(Math.Log2(levels));
        return Math.Clamp(bits, 2, 8);
    }

    public int OutputBitsPerSample(CompressionSettings settings) => BitsFor(settings);

    public byte[] Encode(float[] samples, CompressionSettings settings,
                         IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        int bits = BitsFor(settings);
        int levels = 1 << bits;
        int half = levels / 2;
        float step = ResidualRange / half;
        int n = samples.Length;
        int reportEvery = Math.Max(1, n / 100);

        var writer = new BitWriter(n * bits);
        float reconstructedPrev = 0f;

        for (int i = 0; i < n; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / n);
            }

            float prediction = reconstructedPrev;
            float residual = samples[i] - prediction;

            // Mid-tread quantize: zero residual → q = 0 → exact "no change".
            int q = (int)MathF.Round(residual / step);
            if (q < -half) q = -half;
            else if (q > half - 1) q = half - 1;

            float residualHat = q * step;
            float reconstructed = prediction + residualHat;
            if (reconstructed > 1f) reconstructed = 1f;
            else if (reconstructed < -1f) reconstructed = -1f;

            writer.Write(q + half, bits);      // shift signed code → unsigned [0, levels-1]
            reconstructedPrev = reconstructed; // closed-loop: predict from reconstructed value
        }

        progress?.Report(1.0);
        return writer.ToArray();
    }

    public float[] Decode(byte[] payload, CompressionSettings settings, int expectedSampleCount,
                          IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        int bits = BitsFor(settings);
        int levels = 1 << bits;
        int half = levels / 2;
        float step = ResidualRange / half;
        int reportEvery = Math.Max(1, expectedSampleCount / 100);

        var reader = new BitReader(payload);
        var output = new float[expectedSampleCount];
        float reconstructedPrev = 0f;

        for (int i = 0; i < expectedSampleCount; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / expectedSampleCount);
            }

            int q = reader.Read(bits) - half; 
            float residualHat = q * step;

            float reconstructed = reconstructedPrev + residualHat;
            if (reconstructed > 1f) reconstructed = 1f;
            else if (reconstructed < -1f) reconstructed = -1f;

            output[i] = reconstructed;
            reconstructedPrev = reconstructed;
        }

        progress?.Report(1.0);
        return output;
    }
}
