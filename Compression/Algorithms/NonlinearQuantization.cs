using SonicZip.Models;

namespace SonicZip.Compression.Algorithms;

/// <summary>
/// Nonlinear Quantization via μ-law companding (the G.711 telephony approach).
///
/// Unlike DM/ADM/DPCM (all predictive), this is NON-predictive: each sample is handled
/// independently in three steps —
///   compress:  f = sign(x)·ln(1 + μ|x|) / ln(1 + μ)      (log curve, maps [-1,1] → [-1,1])
///   quantize:  uniform mid-tread on f, B bits
///   (decode)   dequantize → expand: x = sign(y)·((1+μ)^|y| − 1) / μ
///
/// The log curve packs many quantization levels near zero (quiet sounds) and few near the
/// extremes (loud) — matching human hearing — so at a given bit depth it preserves quiet
/// detail far better than uniform PCM. B is derived from QuantizationLevels (round(log2),
/// clamped 2..8), so the ratio is (16 / B):1 — same output size as DPCM, but a different,
/// perceptual method. No prediction means no closed loop is needed (encoder/decoder can't drift).
/// </summary>
public class NonlinearQuantization : ICompressor
{
    public CompressionAlgorithm Algorithm => CompressionAlgorithm.NonlinearQuantization;

    private const float Mu = 255f;                                  // standard μ-law parameter
    private static readonly float LogMuPlus1 = MathF.Log(1f + Mu);  // constant denominator

    private static int BitsFor(CompressionSettings settings)
    {
        int levels = Math.Max(4, settings.QuantizationLevels);
        int bits = (int)Math.Round(Math.Log2(levels));
        return Math.Clamp(bits, 2, 8);
    }

    public int OutputBitsPerSample(CompressionSettings settings) => BitsFor(settings);

    /// <summary>μ-law compress: [-1,1] → [-1,1], expanding small amplitudes.</summary>
    private static float Compress(float x)
    {
        if (x > 1f) x = 1f;
        else if (x < -1f) x = -1f;
        float f = MathF.Log(1f + Mu * MathF.Abs(x)) / LogMuPlus1;
        return x < 0 ? -f : f;
    }

    /// <summary>μ-law expand: inverse of <see cref="Compress"/>.</summary>
    private static float Expand(float y)
    {
        float x = (MathF.Pow(1f + Mu, MathF.Abs(y)) - 1f) / Mu;
        return y < 0 ? -x : x;
    }

    public byte[] Encode(float[] samples, CompressionSettings settings,
                         IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        int bits = BitsFor(settings);
        int half = (1 << bits) / 2;
        float step = 1f / half;
        int n = samples.Length;
        int reportEvery = Math.Max(1, n / 100);

        var writer = new BitWriter(n * bits);
        for (int i = 0; i < n; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / n);
            }

            float f = Compress(samples[i]);

            // Uniform mid-tread quantize of the companded value (zero → 0).
            int q = (int)MathF.Round(f / step);
            if (q < -half) q = -half;
            else if (q > half - 1) q = half - 1;

            writer.Write(q + half, bits); // shift signed code → unsigned [0, 2^B-1]
        }

        progress?.Report(1.0);
        return writer.ToArray();
    }

    public float[] Decode(byte[] payload, CompressionSettings settings, int expectedSampleCount,
                          IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        int bits = BitsFor(settings);
        int half = (1 << bits) / 2;
        float step = 1f / half;
        int reportEvery = Math.Max(1, expectedSampleCount / 100);

        var reader = new BitReader(payload);
        var output = new float[expectedSampleCount];
        for (int i = 0; i < expectedSampleCount; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / expectedSampleCount);
            }

            int q = reader.Read(bits) - half;
            float y = q * step;
            output[i] = Expand(y);
        }

        progress?.Report(1.0);
        return output;
    }
}
