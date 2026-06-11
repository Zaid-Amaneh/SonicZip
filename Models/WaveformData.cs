namespace SonicZip.Models;

public sealed class WaveformData
{
    public float[] Min { get; init; } = [];
    public float[] Max { get; init; } = [];

    public int BucketCount => Max.Length;
}
