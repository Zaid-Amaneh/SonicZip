namespace SonicZip.Services;

public interface IPlaybackService : IDisposable
{
    bool IsPlaying { get; }
    TimeSpan Position { get; }
    TimeSpan Duration { get; }

    event EventHandler? PositionChanged;
    event EventHandler? PlaybackStopped;

    void Load(string path);
    void Play();
    void Pause();
    void Stop();
    void Seek(TimeSpan position);
}
