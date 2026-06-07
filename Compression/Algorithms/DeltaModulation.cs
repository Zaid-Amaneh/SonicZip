using SonicZip.Models;

namespace SonicZip.Compression.Algorithms;

/// <summary>
/// Classic 1-bit Delta Modulation.
///
/// Encoding: for each input sample x[n], compare with the running predictor p[n-1].
///   - If x[n] >= p[n-1]: emit '1', set p[n] = p[n-1] + Δ
///   - Else:              emit '0', set p[n] = p[n-1] - Δ
///
/// Decoding: same step rule from the bit stream, starting at predictor = 0.
///
/// Output is 1 bit per input sample, packed MSB-first into bytes.
/// Compression ratio relative to 16-bit PCM input is 16:1.
///
/// Trade-offs:
///   - Δ too small → slope overload (can't track fast changes)
///   - Δ too large → granular noise (audible quantization)
/// Typical Δ for music in normalized PCM: 0.01–0.05.
/// </summary>
public class DeltaModulation : ICompressor
{
    public CompressionAlgorithm Algorithm => CompressionAlgorithm.DeltaModulation;

    public int OutputBitsPerSample(CompressionSettings settings) => 1;

    public byte[] Encode(float[] samples, CompressionSettings settings,
                         IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        float delta = settings.StepSize;
        int n = samples.Length;
        byte[] output = new byte[(n + 7) / 8];
        int reportEvery = Math.Max(1, n / 100);

        float predictor = 0f;
        for (int i = 0; i < n; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / n);
            }

            // Bit = 1 when current sample is at or above the predictor.
            bool up = samples[i] >= predictor;
            predictor += up ? delta : -delta;

            if (up)
                output[i >> 3] |= (byte)(1 << (7 - (i & 7)));
        }

        progress?.Report(1.0);
        return output;
    }

    public float[] Decode(byte[] payload, CompressionSettings settings, int expectedSampleCount,
                          IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        float delta = settings.StepSize;
        float[] output = new float[expectedSampleCount];
        int reportEvery = Math.Max(1, expectedSampleCount / 100);

        float predictor = 0f;
        for (int i = 0; i < expectedSampleCount; i++)
        {
            if (i % reportEvery == 0)
            {
                if (cancellationToken.IsCancellationRequested) break;
                progress?.Report((double)i / expectedSampleCount);
            }

            int bit = (payload[i >> 3] >> (7 - (i & 7))) & 1;
            predictor += bit == 1 ? delta : -delta;

            // Hard-clip to PCM range — without this, sustained one-direction streams
            // would let the predictor drift to ±∞.
            if (predictor > 1f) predictor = 1f;
            else if (predictor < -1f) predictor = -1f;

            output[i] = predictor;
        }

        progress?.Report(1.0);
        return output;
    }
}
