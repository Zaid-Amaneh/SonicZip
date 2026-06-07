using SonicZip.Models;

namespace SonicZip.Compression.Algorithms;

/// <summary>
/// Adaptive Delta Modulation (ADM) — Jayant-style multiplicative step adaptation.
///
/// Like plain DM it emits 1 bit per sample (so the 16:1 ratio vs 16-bit PCM is identical),
/// but the step size Δ changes over time instead of being fixed:
///   - If the current bit equals the previous bit (signal moving steadily one way)
///     → multiply Δ by GrowFactor (track steep slopes, kills slope overload).
///   - If the bits differ (signal roughly flat, predictor oscillating)
///     → multiply Δ by ShrinkFactor (reduces granular noise on quiet passages).
/// Δ is clamped to [minStep, maxStep].
///
/// The adaptation depends ONLY on the transmitted bit stream, which the decoder also has,
/// so the decoder reproduces the exact same Δ sequence — no extra data is stored.
///
/// settings.StepSize is reused as the MINIMUM / base step (Δmin). Δmax is derived from it.
///
/// This implementation is "closed-loop": the encoder predicts from the SAME reconstructed
/// value (with the same clamp) the decoder will compute, so the two never drift apart.
/// </summary>
public class AdaptiveDeltaModulation : ICompressor
{
    public CompressionAlgorithm Algorithm => CompressionAlgorithm.AdaptiveDeltaModulation;

    // --- Adaptation constants (tuned for normalized [-1, 1] PCM) ---
    // Symmetric pair (Grow * Shrink == 1) keeps the adaptation balanced.
    private const float GrowFactor = 1.5f;
    private const float ShrinkFactor = 1f / 1.5f;
    // Δmax = Δmin * this. Caps how large the step can grow.
    private const float MaxStepMultiplier = 16f;

    public int OutputBitsPerSample(CompressionSettings settings) => 1;

    public byte[] Encode(float[] samples, CompressionSettings settings,
                         IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        float minStep = settings.StepSize;
        float maxStep = minStep * MaxStepMultiplier;
        int n = samples.Length;
        byte[] output = new byte[(n + 7) / 8];
        int reportEvery = Math.Max(1, n / 100);

        float predictor = 0f;
        float step = minStep;
        int prevBit = -1; // sentinel: no previous bit on the first sample

        for (int i = 0; i < n; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / n);
            }

            bool up = samples[i] >= predictor;
            int bit = up ? 1 : 0;

            // Adapt the step based on agreement with the previous bit.
            if (prevBit != -1)
            {
                step *= (bit == prevBit) ? GrowFactor : ShrinkFactor;
                if (step > maxStep) step = maxStep;
                else if (step < minStep) step = minStep;
            }

            predictor += up ? step : -step;
            // Closed-loop clamp — identical to the decoder so both stay in sync.
            if (predictor > 1f) predictor = 1f;
            else if (predictor < -1f) predictor = -1f;

            if (up)
                output[i >> 3] |= (byte)(1 << (7 - (i & 7)));

            prevBit = bit;
        }

        progress?.Report(1.0);
        return output;
    }

    public float[] Decode(byte[] payload, CompressionSettings settings, int expectedSampleCount,
                          IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        float minStep = settings.StepSize;
        float maxStep = minStep * MaxStepMultiplier;
        float[] output = new float[expectedSampleCount];
        int reportEvery = Math.Max(1, expectedSampleCount / 100);

        float predictor = 0f;
        float step = minStep;
        int prevBit = -1;

        for (int i = 0; i < expectedSampleCount; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / expectedSampleCount);
            }

            int bit = (payload[i >> 3] >> (7 - (i & 7))) & 1;

            // Identical adaptation rule as the encoder — reproduces the same Δ sequence.
            if (prevBit != -1)
            {
                step *= (bit == prevBit) ? GrowFactor : ShrinkFactor;
                if (step > maxStep) step = maxStep;
                else if (step < minStep) step = minStep;
            }

            predictor += bit == 1 ? step : -step;
            if (predictor > 1f) predictor = 1f;
            else if (predictor < -1f) predictor = -1f;

            output[i] = predictor;
            prevBit = bit;
        }

        progress?.Report(1.0);
        return output;
    }
}
