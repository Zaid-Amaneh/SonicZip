using CommunityToolkit.Mvvm.ComponentModel;

namespace SonicZip.Models;

public enum CompressionAlgorithm
{
    DeltaModulation,
    AdaptiveDeltaModulation,
    DPCM,
    NonlinearQuantization,
    PredictiveDifferential
}

public partial class CompressionSettings : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowStepSize))]
    [NotifyPropertyChangedFor(nameof(ShowQuantization))]
    private CompressionAlgorithm algorithm = CompressionAlgorithm.DeltaModulation;

    // Target sample rate for compression. 0 = keep the source file's rate (no resample).
    // Any other value resamples the audio before encoding (a real, additional compression lever).
    [ObservableProperty]
    private int sampleRate = 0;

    [ObservableProperty]
    private int quantizationLevels = 256;

    // Delta Modulation step size (Δ), in normalized float-PCM units [-1..1].
    // Smaller = finer detail but more slope-overload on fast changes.
    // For ADM this is reused as the minimum step (Δmin).
    [ObservableProperty]
    private float stepSize = 0.02f;

    // --- Which settings controls are relevant for the chosen algorithm ---
    // Bound (via BooleanToVisibilityConverter) so the SettingsPanel shows the right control.

    /// <summary>Δ step size applies to the delta-modulation family (DM, ADM).</summary>
    public bool ShowStepSize =>
        Algorithm is CompressionAlgorithm.DeltaModulation
                  or CompressionAlgorithm.AdaptiveDeltaModulation;

    /// <summary>Quantization levels apply to quantization-based algorithms (DPCM, Nonlinear Quantization).</summary>
    public bool ShowQuantization =>
        Algorithm is CompressionAlgorithm.DPCM
                  or CompressionAlgorithm.NonlinearQuantization;
}
