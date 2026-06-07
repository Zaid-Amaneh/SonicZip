using System.IO;

namespace SonicZip.Models;

public class AudioFile
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName => Path.GetFileName(FilePath);
    public AudioProperties Properties { get; set; } = new();
}
