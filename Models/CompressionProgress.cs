namespace SonicZip.Models;

/// <summary>
/// A single real-time progress sample emitted during compression/decompression.
/// Reported from a background thread; the VM marshals it to the UI via <see cref="System.Progress{T}"/>.
/// </summary>
/// <param name="Fraction">Progress through the samples, 0..1.</param>
/// <param name="Ratio">Running compression ratio (original ÷ compressed), e.g. 16 for DM.</param>
/// <param name="SpeedMBps">Processing throughput in MB of input audio per second.</param>
public readonly record struct CompressionProgress(double Fraction, double Ratio, double SpeedMBps);
