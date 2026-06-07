using System.Globalization;

namespace SonicZip.Models;

public class CompressionReport
{
    public long OriginalSizeBytes { get; set; }
    public long CompressedSizeBytes { get; set; }
    public TimeSpan ElapsedTime { get; set; }
    public CompressionSettings Settings { get; set; } = new();

    // Audio properties of the source PCM (for the final report, requirement #10).
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public int OriginalBitsPerSample { get; set; }

    public double SavingsPercent =>
        OriginalSizeBytes == 0 ? 0 : (1.0 - (double)CompressedSizeBytes / OriginalSizeBytes) * 100.0;

    public double CompressionRatio =>
        CompressedSizeBytes == 0 ? 0 : (double)OriginalSizeBytes / CompressedSizeBytes;

    /// <summary>Human-readable algorithm + its key option, e.g. "DPCM (256 levels)".</summary>
    public string SettingsSummary => Settings.Algorithm switch
    {
        CompressionAlgorithm.DeltaModulation =>
            $"Delta Modulation (Δ = {Settings.StepSize.ToString("0.###", CultureInfo.InvariantCulture)})",
        CompressionAlgorithm.AdaptiveDeltaModulation =>
            $"Adaptive Delta Modulation (Δmin = {Settings.StepSize.ToString("0.###", CultureInfo.InvariantCulture)})",
        CompressionAlgorithm.DPCM =>
            $"DPCM ({Settings.QuantizationLevels} levels)",
        CompressionAlgorithm.NonlinearQuantization =>
            $"Nonlinear Quantization — μ-law ({Settings.QuantizationLevels} levels)",
        _ => Settings.Algorithm.ToString()
    };
}
