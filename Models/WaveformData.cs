namespace SonicZip.Models;

/// <summary>
/// A downsampled waveform: per-bucket minimum and maximum amplitude (mono-mixed, range [-1, 1]).
/// One pair per horizontal "bucket" — the waveform view maps buckets to pixel columns and draws
/// a vertical line from min to max (the classic music-app waveform look).
/// </summary>
public sealed class WaveformData
{
    public float[] Min { get; init; } = [];
    public float[] Max { get; init; } = [];

    public int BucketCount => Max.Length;
}
