using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace SonicZip.Services;

public class PlaybackService : IPlaybackService
{
    private IWavePlayer? _output;
    private AudioFileReader? _reader;
    private readonly DispatcherTimer _timer;

    public bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;
    public TimeSpan Position => _reader?.CurrentTime ?? TimeSpan.Zero;
    public TimeSpan Duration => _reader?.TotalTime ?? TimeSpan.Zero;

    public event EventHandler? PositionChanged;
    public event EventHandler? PlaybackStopped;

    public PlaybackService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Load(string path)
    {
        Stop();
        DisposeReaderAndOutput();

        _reader = new AudioFileReader(path);

        // WasapiOut uses the modern Windows audio stack and handles 32-bit float PCM
        // (what AudioFileReader produces) natively — avoids the distortion that WaveOutEvent
        // can introduce when drivers don't handle float well.
        _output = new WasapiOut(AudioClientShareMode.Shared, useEventSync: true, latency: 100);
        _output.Init(_reader);
        _output.PlaybackStopped += OnPlaybackStopped;

        PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Play()
    {
        if (_output is null) return;
        _output.Play();
        _timer.Start();
    }

    public void Pause()
    {
        if (_output is null) return;
        _output.Pause();
        _timer.Stop();
        PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        if (_output is null) return;
        _output.Stop();
        _timer.Stop();
        if (_reader is not null) _reader.Position = 0;
        PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Seek(TimeSpan position)
    {
        if (_reader is null) return;
        if (position < TimeSpan.Zero) position = TimeSpan.Zero;
        if (position > _reader.TotalTime) position = _reader.TotalTime;
        _reader.CurrentTime = position;
        PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        _timer.Stop();
        PlaybackStopped?.Invoke(this, EventArgs.Empty);
        PositionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void DisposeReaderAndOutput()
    {
        if (_output is not null)
        {
            _output.PlaybackStopped -= OnPlaybackStopped;
            _output.Dispose();
            _output = null;
        }
        _reader?.Dispose();
        _reader = null;
    }

    public void Dispose()
    {
        _timer.Stop();
        DisposeReaderAndOutput();
        GC.SuppressFinalize(this);
    }
}
