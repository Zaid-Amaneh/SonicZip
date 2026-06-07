using SonicZip.Models;

namespace SonicZip.Compression.Algorithms;

/// <summary>
/// Differential Pulse Code Modulation (DPCM).
///
/// Unlike DM/ADM (1 bit/sample), DPCM stores a MULTI-BIT quantized difference:
///   prediction = previous *reconstructed* sample
///   residual   = sample − prediction
///   store quantize(residual) using B bits
///
/// Decoding: reconstructed = prediction + dequantize(code); output it; it becomes
/// the next prediction.
///
/// CLOSED-LOOP: the encoder predicts from the reconstructed (quantized) value — the
/// exact value the decoder will have — so quantization error never accumulates/drifts.
///
/// B (bits per sample) is derived from settings.QuantizationLevels: B = round(log2(levels)),
/// clamped to [2, 8]. Compression ratio vs 16-bit PCM is therefore (16 / B) : 1
///   - 256 levels → 8 bits → 2:1   (near-transparent)
///   - 16  levels → 4 bits → 4:1   (audible quantization)
///
/// Quantizer: uniform MID-TREAD over the residual range. Codes are q ∈ [-half, half-1]
/// where half = 2^B / 2 and step = ResidualRange / half. Mid-tread has a ZERO level,
/// so a zero residual (very common — consecutive samples are similar) reconstructs as
/// exactly "no change", avoiding the DC bias / idle noise a mid-rise quantizer would add.
/// Codes are shifted by +half to pack as unsigned [0, 2^B-1]. The clamp bounds the
/// effective residual to ~[-1, 1]; large transients are caught up by the closed loop
/// over the next sample(s).
/// </summary>
public class Dpcm : ICompressor
{
    public CompressionAlgorithm Algorithm => CompressionAlgorithm.DPCM;

    private const float ResidualRange = 1.0f; // residuals quantized over ~[-1, 1]

    /// <summary>Bits per sample derived from the requested quantization levels (clamped 2..8).</summary>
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

            int q = reader.Read(bits) - half;  // undo the +half shift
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
