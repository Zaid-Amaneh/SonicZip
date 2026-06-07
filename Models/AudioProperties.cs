namespace SonicZip.Models;

public class AudioProperties
{
    public long FileSizeBytes { get; set; }
    public TimeSpan Duration { get; set; }
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public int BitRate { get; set; }
    public int BitsPerSample { get; set; }
    public string Encoding { get; set; } = string.Empty;
}
