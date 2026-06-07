using System.IO;
using SonicZip.Models;

namespace SonicZip.Compression;

/// <summary>
/// In-memory representation of a .sz compressed-audio file plus its binary I/O.
///
/// File layout (little-endian):
///   Bytes  Field
///   -----  -----
///   0..3   Magic: 'S','Z',0,Version (current version = 1)
///   4      AlgorithmId (byte enum value)
///   5      Channels (1 = mono, 2 = stereo)
///   6      OriginalBitsPerSample (8, 16, 24...)
///   7      Reserved (0)
///   8..11  SampleRate (Int32)
///   12..19 TotalSampleFrames (Int64) — frames per channel
///   20..23 StepSize (Single) — algorithm-specific (DM Δ)
///   24..27 QuantizationLevels (Int32) — algorithm-specific (DPCM/NLQ)
///   28..31 PayloadLength (Int32) — bytes that follow
///   32...  Payload bytes (algorithm-specific)
/// </summary>
public class CompressedAudioFile
{
    public const byte CurrentVersion = 1;

    public byte Version { get; set; } = CurrentVersion;
    public CompressionAlgorithm Algorithm { get; set; }
    public int Channels { get; set; }
    public int OriginalBitsPerSample { get; set; }
    public int SampleRate { get; set; }
    public long TotalSampleFrames { get; set; }
    public float StepSize { get; set; }
    public int QuantizationLevels { get; set; }
    public byte[] Payload { get; set; } = [];

    /// <summary>Total interleaved samples = frames × channels.</summary>
    public int TotalInterleavedSamples => checked((int)(TotalSampleFrames * Channels));

    public CompressionSettings ToSettings() => new()
    {
        Algorithm = Algorithm,
        SampleRate = SampleRate,
        StepSize = StepSize,
        QuantizationLevels = QuantizationLevels
    };

    public void Save(string path)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        bw.Write((byte)'S');
        bw.Write((byte)'Z');
        bw.Write((byte)0);
        bw.Write(Version);

        bw.Write((byte)Algorithm);
        bw.Write((byte)Channels);
        bw.Write((byte)OriginalBitsPerSample);
        bw.Write((byte)0); // reserved

        bw.Write(SampleRate);
        bw.Write(TotalSampleFrames);
        bw.Write(StepSize);
        bw.Write(QuantizationLevels);
        bw.Write(Payload.Length);
        bw.Write(Payload);
    }

    public static CompressedAudioFile Load(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var br = new BinaryReader(fs);

        var m0 = br.ReadByte();
        var m1 = br.ReadByte();
        var m2 = br.ReadByte();
        if (m0 != (byte)'S' || m1 != (byte)'Z' || m2 != 0)
            throw new InvalidDataException("Not a SonicZip (.sz) file.");

        var version = br.ReadByte();
        if (version > CurrentVersion)
            throw new InvalidDataException($"Unsupported .sz file version {version}.");

        var algorithm = (CompressionAlgorithm)br.ReadByte();
        var channels = br.ReadByte();
        var originalBits = br.ReadByte();
        br.ReadByte(); // reserved

        var sampleRate = br.ReadInt32();
        var totalFrames = br.ReadInt64();
        var stepSize = br.ReadSingle();
        var quantLevels = br.ReadInt32();
        var payloadLen = br.ReadInt32();
        var payload = br.ReadBytes(payloadLen);

        return new CompressedAudioFile
        {
            Version = version,
            Algorithm = algorithm,
            Channels = channels,
            OriginalBitsPerSample = originalBits,
            SampleRate = sampleRate,
            TotalSampleFrames = totalFrames,
            StepSize = stepSize,
            QuantizationLevels = quantLevels,
            Payload = payload
        };
    }
}
