using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using SonicZip.Compression;
using SonicZip.Models;
using SonicZip.Services;

namespace SonicZip.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IFileDialogService _fileDialog;
    private readonly IAudioFileService _audioFileService;
    private readonly IPlaybackService _playback;
    private readonly ICompressionService _compression;
    private readonly IAudioSampleService _audioSamples;

    private bool _suppressSeek;
    private CancellationTokenSource? _cts;

    // The file the user explicitly opened/dropped (not the auto-loaded decompress output).
    // Reset (#9) restores this.
    private string? _originalFilePath;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    [NotifyCanExecuteChangedFor(nameof(PauseCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(CompressCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowWaveformCommand))]
    [NotifyPropertyChangedFor(nameof(HasFile))]
    private AudioFile? currentFile;

    [ObservableProperty]
    private CompressionSettings settings = new();

    [ObservableProperty]
    private double progress;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CompressCommand))]
    [NotifyCanExecuteChangedFor(nameof(DecompressCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportReportCommand))]
    [NotifyCanExecuteChangedFor(nameof(ConvertToWavCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowWaveformCommand))]
    private bool isBusy;

    [ObservableProperty]
    private string statusMessage = "Ready. Drop a .wav or .mp3 file here, or click Open File.";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    [NotifyCanExecuteChangedFor(nameof(PauseCommand))]
    private bool isPlaying;

    [ObservableProperty]
    private double playbackPositionSeconds;

    [ObservableProperty]
    private double playbackDurationSeconds;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportReportCommand))]
    private CompressionReport? lastReport;

    /// <summary>Downsampled waveform of the current file (null = waveform hidden).</summary>
    [ObservableProperty]
    private WaveformData? waveform;

    // ---- Real-time monitoring (requirement #7) ----

    [ObservableProperty]
    private double currentRatio;

    [ObservableProperty]
    private double currentSpeedMBps;

    /// <summary>Running compression-ratio samples for the live chart.</summary>
    public ObservableCollection<double> RatioHistory { get; } = [];

    /// <summary>Running processing-speed samples (MB/s) for the live chart.</summary>
    public ObservableCollection<double> SpeedHistory { get; } = [];

    /// <summary>LiveCharts series bound to <see cref="RatioHistory"/> (compression ratio over time).</summary>
    public ISeries[] RatioSeries { get; }

    /// <summary>LiveCharts series bound to <see cref="SpeedHistory"/> (processing speed over time).</summary>
    public ISeries[] SpeedSeries { get; }

    public bool HasFile => CurrentFile is not null;

    public IReadOnlyList<CompressionAlgorithm> SupportedAlgorithms =>
        CompressorFactory.SupportedAlgorithms;

    /// <summary>Power-of-two quantization-level choices for DPCM (16=4-bit … 256=8-bit).</summary>
    public IReadOnlyList<int> QuantizationLevelOptions { get; } = [16, 32, 64, 128, 256];

    /// <summary>Target sample-rate choices (0 = keep original). Resampling is an extra compression lever.</summary>
    public IReadOnlyList<SampleRateOption> SampleRateOptions { get; } =
    [
        new("Original (no change)", 0),
        new("8 000 Hz", 8000),
        new("11 025 Hz", 11025),
        new("16 000 Hz", 16000),
        new("22 050 Hz", 22050),
        new("44 100 Hz", 44100),
        new("48 000 Hz", 48000),
    ];

    public MainViewModel(
        IFileDialogService fileDialog,
        IAudioFileService audioFileService,
        IPlaybackService playback,
        ICompressionService compression,
        IAudioSampleService audioSamples)
    {
        _fileDialog = fileDialog;
        _audioFileService = audioFileService;
        _playback = playback;
        _compression = compression;
        _audioSamples = audioSamples;

        _playback.PositionChanged += OnPlaybackPositionChanged;
        _playback.PlaybackStopped += OnPlaybackStopped;

        RatioSeries =
        [
            new LineSeries<double>
            {
                Values = RatioHistory,
                Name = "Compression ratio",
                GeometrySize = 0
            }
        ];
        SpeedSeries =
        [
            new LineSeries<double>
            {
                Values = SpeedHistory,
                Name = "Speed (MB/s)",
                GeometrySize = 0
            }
        ];
    }

    // ---- File loading ----

    [RelayCommand]
    private async Task OpenFileAsync()
    {
        var path = _fileDialog.PickAudioFile();
        if (path is null) return;
        await LoadFileAsync(path);
    }

    [RelayCommand]
    private Task LoadFile(string path) => LoadFileAsync(path);

    private async Task LoadFileAsync(string path, bool setAsOriginal = true)
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            StatusMessage = $"Loading {Path.GetFileName(path)}...";

            _playback.Stop();

            var file = await _audioFileService.LoadAsync(path);
            CurrentFile = file;
            Waveform = null; // clear any previous file's waveform
            if (setAsOriginal) _originalFilePath = path;

            _playback.Load(path);
            PlaybackDurationSeconds = _playback.Duration.TotalSeconds;
            PlaybackPositionSeconds = 0;

            StatusMessage = $"Loaded {file.FileName} ({file.Properties.Duration:mm\\:ss})";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load file: {ex.Message}";
            CurrentFile = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---- Playback ----
    // Button state reflects playback: Play when a file is loaded and not already playing;
    // Pause only while playing; Stop whenever a file is loaded.
    private bool CanPlay() => HasFile && !IsPlaying;
    private bool CanPause() => IsPlaying;

    [RelayCommand(CanExecute = nameof(CanPlay))]
    private void Play()
    {
        _playback.Play();
        IsPlaying = _playback.IsPlaying;
    }

    [RelayCommand(CanExecute = nameof(CanPause))]
    private void Pause()
    {
        _playback.Pause();
        IsPlaying = _playback.IsPlaying;
    }

    [RelayCommand(CanExecute = nameof(HasFile))]
    private void Stop()
    {
        _playback.Stop();
        IsPlaying = _playback.IsPlaying;
        PlaybackPositionSeconds = 0;
    }

    // ---- Compression ----

    private bool CanCompress() => HasFile && !IsBusy;

    // Builds a self-describing output name so the algorithm + its key option are visible
    // in the file name, e.g. "song_DPCM_q256.sz" or "song_ADM_step0.02.sz".
    private static string BuildSuggestedCompressedName(string sourceFileName, CompressionSettings settings)
    {
        var baseName = Path.GetFileNameWithoutExtension(sourceFileName);
        var inv = CultureInfo.InvariantCulture;
        string tag = settings.Algorithm switch
        {
            CompressionAlgorithm.DeltaModulation         => $"DM_step{settings.StepSize.ToString("0.###", inv)}",
            CompressionAlgorithm.AdaptiveDeltaModulation => $"ADM_step{settings.StepSize.ToString("0.###", inv)}",
            CompressionAlgorithm.DPCM                    => $"DPCM_q{settings.QuantizationLevels}",
            CompressionAlgorithm.NonlinearQuantization   => $"NLQ_q{settings.QuantizationLevels}",
            _ => settings.Algorithm.ToString()
        };
        if (settings.SampleRate > 0) tag += $"_{settings.SampleRate}hz";
        return $"{baseName}_{tag}.sz";
    }

    [RelayCommand(CanExecute = nameof(CanCompress))]
    private async Task CompressAsync()
    {
        if (CurrentFile is null) return;

        var suggested = BuildSuggestedCompressedName(CurrentFile.FileName, Settings);
        var outPath = _fileDialog.PickSaveCompressed(suggested);
        if (outPath is null) return;

        try
        {
            IsBusy = true;
            ResetMonitoring();
            StatusMessage = $"Compressing with {Settings.Algorithm}...";
            // Free the source file from playback so we can re-read it cleanly.
            _playback.Stop();

            _cts = new CancellationTokenSource();
            var progress = new Progress<CompressionProgress>(OnCompressionProgress);

            var report = await _compression.CompressAsync(
                CurrentFile.FilePath, Settings, outPath, progress, _cts.Token);

            if (report is null)   // cancelled — no file written
            {
                StatusMessage = "Compression cancelled.";
                Progress = 0;
                return;
            }

            LastReport = report;
            Progress = 100;

            StatusMessage =
                $"Compressed → {Path.GetFileName(outPath)} " +
                $"({report.SavingsPercent:F1}% saved, {report.ElapsedTime.TotalSeconds:F2}s).";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Compression failed: {ex.Message}";
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsBusy = false;
        }
    }

    private bool CanDecompress() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanDecompress))]
    private async Task DecompressAsync()
    {
        var inPath = _fileDialog.PickCompressedFile();
        if (inPath is null) return;

        var suggested = Path.GetFileNameWithoutExtension(inPath) + "_decoded.wav";
        var outPath = _fileDialog.PickSaveWav(suggested);
        if (outPath is null) return;

        try
        {
            IsBusy = true;
            ResetMonitoring();
            StatusMessage = $"Decompressing {Path.GetFileName(inPath)}...";
            _playback.Stop();

            _cts = new CancellationTokenSource();
            var progress = new Progress<CompressionProgress>(OnCompressionProgress);

            var report = await _compression.DecompressAsync(inPath, outPath, progress, _cts.Token);

            if (report is null)   // cancelled — no WAV written
            {
                StatusMessage = "Decompression cancelled.";
                Progress = 0;
                return;
            }

            LastReport = report;
            Progress = 100;

            // Convenience: load the decompressed WAV as the current file so the user can play it.
            // Not marked as the "original" — Reset should restore the user's source file, not this.
            await LoadFileAsync(outPath, setAsOriginal: false);

            StatusMessage =
                $"Decompressed → {Path.GetFileName(outPath)} " +
                $"({report.ElapsedTime.TotalSeconds:F2}s). Loaded for preview.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Decompression failed: {ex.Message}";
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsBusy = false;
        }
    }

    // ---- Cancel + monitoring helpers ----

    private bool CanCancel() => IsBusy;

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        _cts?.Cancel();
        StatusMessage = "Cancelling...";
    }

    private void ResetMonitoring()
    {
        Progress = 0;
        CurrentRatio = 0;
        CurrentSpeedMBps = 0;
        RatioHistory.Clear();
        SpeedHistory.Clear();
    }

    private void OnCompressionProgress(CompressionProgress p)
    {
        Progress = p.Fraction * 100.0;
        CurrentRatio = p.Ratio;
        CurrentSpeedMBps = p.SpeedMBps;

        RatioHistory.Add(p.Ratio);
        SpeedHistory.Add(p.SpeedMBps);

        // Keep the live charts bounded.
        const int maxPoints = 300;
        if (RatioHistory.Count > maxPoints) RatioHistory.RemoveAt(0);
        if (SpeedHistory.Count > maxPoints) SpeedHistory.RemoveAt(0);
    }

    // ---- Reset (#9) + report export (#10) ----

    private bool CanReset() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanReset))]
    private async Task ResetAsync()
    {
        _playback.Stop();
        IsPlaying = false;
        PlaybackPositionSeconds = 0;

        Settings = new CompressionSettings();   // restore default algorithm/Δ/quantization
        LastReport = null;
        Waveform = null;
        ResetMonitoring();

        if (_originalFilePath is not null && File.Exists(_originalFilePath))
        {
            // Restore the original source file (undoes a decompress that replaced the current file).
            await LoadFileAsync(_originalFilePath, setAsOriginal: true);
            StatusMessage = "Reset to original file and default settings.";
        }
        else
        {
            CurrentFile = null;
            PlaybackDurationSeconds = 0;
            StatusMessage = "Reset. Drop a .wav or .mp3 file here, or click Open File.";
        }
    }

    private bool CanExportReport() => LastReport is not null && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanExportReport))]
    private void ExportReport()
    {
        if (LastReport is null) return;

        var path = _fileDialog.PickSaveText("SonicZip_report.txt");
        if (path is null) return;

        try
        {
            File.WriteAllText(path, BuildReportText(LastReport));
            StatusMessage = $"Report saved → {Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to save report: {ex.Message}";
        }
    }

    private static string BuildReportText(CompressionReport r)
    {
        var inv = CultureInfo.InvariantCulture;
        static string Size(long b) =>
            b >= 1024 * 1024 ? $"{b / 1048576.0:0.##} MB" : $"{b / 1024.0:0.##} KB";

        var sb = new StringBuilder();
        sb.AppendLine("SonicZip — Compression Report");
        sb.AppendLine("==================================");
        sb.AppendLine($"Algorithm:          {r.SettingsSummary}");
        sb.AppendLine($"Sample rate:        {r.SampleRate} Hz");
        sb.AppendLine($"Channels:           {r.Channels}");
        sb.AppendLine($"Bits per sample:    {r.OriginalBitsPerSample}");
        sb.AppendLine("----------------------------------");
        sb.AppendLine($"Original size:      {Size(r.OriginalSizeBytes)} ({r.OriginalSizeBytes:N0} bytes)");
        sb.AppendLine($"Output size:        {Size(r.CompressedSizeBytes)} ({r.CompressedSizeBytes:N0} bytes)");
        sb.AppendLine($"Savings:            {r.SavingsPercent.ToString("0.0", inv)} %");
        sb.AppendLine($"Compression ratio:  {r.CompressionRatio.ToString("0.00", inv)} : 1");
        sb.AppendLine($"Elapsed time:       {r.ElapsedTime.TotalSeconds.ToString("0.000", inv)} s");
        return sb.ToString();
    }

    // ---- Tools: convert any audio → WAV (secondary utility) ----

    private bool CanConvert() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanConvert))]
    private async Task ConvertToWavAsync()
    {
        var inPath = _fileDialog.PickAnyAudioFile();
        if (inPath is null) return;

        var suggested = Path.GetFileNameWithoutExtension(inPath) + ".wav";
        var outPath = _fileDialog.PickSaveWav(suggested);
        if (outPath is null) return;

        try
        {
            IsBusy = true;
            StatusMessage = $"Converting {Path.GetFileName(inPath)} to WAV...";
            await _audioSamples.ConvertToWavAsync(inPath, outPath);
            StatusMessage = $"Converted → {Path.GetFileName(outPath)}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Conversion failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---- Waveform visualization (side option) ----

    private bool CanShowWaveform() => HasFile && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanShowWaveform))]
    private async Task ShowWaveformAsync()
    {
        if (CurrentFile is null) return;
        try
        {
            IsBusy = true;
            StatusMessage = "Generating waveform...";
            var pcm = await _audioSamples.ReadSamplesAsync(CurrentFile.FilePath);
            var data = await Task.Run(() => BuildWaveform(pcm.Samples, pcm.Channels, 2000));
            Waveform = data;
            StatusMessage = $"Waveform of {CurrentFile.FileName}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Waveform failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void HideWaveform() => Waveform = null;

    /// <summary>Mono-mix the samples and reduce them to <paramref name="buckets"/> min/max pairs for drawing.</summary>
    private static WaveformData BuildWaveform(float[] samples, int channels, int buckets)
    {
        if (channels <= 0) channels = 1;
        long frames = samples.Length / channels;
        if (frames <= 0) return new WaveformData();
        if (buckets > frames) buckets = (int)frames;

        var min = new float[buckets];
        var max = new float[buckets];

        for (int b = 0; b < buckets; b++)
        {
            long start = (long)b * frames / buckets;
            long end = (long)(b + 1) * frames / buckets;
            if (end <= start) end = start + 1;

            float mn = float.MaxValue, mx = float.MinValue;
            for (long f = start; f < end; f++)
            {
                int baseIdx = (int)(f * channels);
                float sum = 0f;
                for (int c = 0; c < channels; c++) sum += samples[baseIdx + c];
                float mono = sum / channels;
                if (mono < mn) mn = mono;
                if (mono > mx) mx = mono;
            }
            min[b] = mn;
            max[b] = mx;
        }

        return new WaveformData { Min = min, Max = max };
    }

    // ---- Slider seek glue ----

    partial void OnPlaybackPositionSecondsChanged(double value)
    {
        if (_suppressSeek) return;
        var current = _playback.Position.TotalSeconds;
        if (Math.Abs(current - value) > 0.5)
            _playback.Seek(TimeSpan.FromSeconds(value));
    }

    private void OnPlaybackPositionChanged(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            _suppressSeek = true;
            PlaybackPositionSeconds = _playback.Position.TotalSeconds;
            _suppressSeek = false;
            IsPlaying = _playback.IsPlaying;
        });
    }

    private void OnPlaybackStopped(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            IsPlaying = false;
        });
    }
}

/// <summary>A selectable target sample rate for the Settings panel (Value 0 = keep original).</summary>
public sealed record SampleRateOption(string Label, int Value);
