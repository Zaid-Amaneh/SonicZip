# 🎵 SonicZip — Audio Compression Desktop App

A Windows desktop application for **audio file compression**, built with **C# / WPF (.NET 10)**.
Load an audio file, inspect its properties, play it back, compress it with one of four
algorithms while watching real-time graphs, decompress it, and export a report.

> Built for the Damascus University — Faculty of Informatics Engineering — *Multimedia Systems* course (2026).

---

## ✨ Features

| # | Feature |
|---|---|
| 1 | Load audio via file picker **and** drag & drop |
| 2 | Preview playback (play / pause / stop / seek) before compression |
| 3 | Auto-display properties: size, duration, sample rate, channels, bit rate, bits/sample, encoding |
| 4 | Compress with **4 algorithms** (see below) |
| 5 | Decompress back to a playable WAV |
| 6 | Configurable settings: algorithm, sample rate (resampling), quantization levels, step size |
| 7 | Real-time monitoring: progress bar + live charts (compression ratio + processing speed) |
| 8 | Cancel compression mid-execution |
| 9 | Reset to original file & default settings |
| 10 | Final report (sizes, savings %, ratio, elapsed time, settings) + **export to `.txt`** |
| 11 | Save the compressed file to disk (`.sz` format) |

**Bonus utility:** a discreet *"Convert to WAV"* option to turn any audio file (MP3, M4A, AAC, WMA, AIFF…) into a 16-bit WAV.

---

## 🧮 Compression algorithms

| Algorithm | Family | Bits/sample | Ratio vs 16-bit PCM |
|---|---|---|---|
| **Delta Modulation (DM)** | 1-bit predictive (fixed step Δ) | 1 | 16 : 1 |
| **Adaptive Delta Modulation (ADM)** | 1-bit predictive (adaptive step) | 1 | 16 : 1 |
| **DPCM** | multi-bit predictive (quantized difference) | 2–8 | 16/B : 1 |
| **Nonlinear Quantization (μ-law)** | perceptual, non-predictive (companding) | 2–8 | 16/B : 1 |

Three distinct families: 1-bit delta, predictive multi-bit, and perceptual companding.

---

## 🛠 Tech stack

- **C# / WPF** targeting **.NET 10** (`net10.0-windows`)
- **MVVM** via [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/) (`[ObservableProperty]`, `[RelayCommand]`)
- **[NAudio](https://github.com/naudio/NAudio)** — audio loading, playback (WASAPI), resampling, format inspection
- **[LiveCharts2](https://livecharts.dev/)** — real-time charts

> ℹ️ Restoring LiveCharts2 emits `NU1701` warnings (its transitive WPF deps target .NET Framework). These are harmless — the charts render correctly at runtime on .NET 10.

---

## 🏗 Architecture (MVVM)

```
SonicZip/
├── Models/          # Plain data (AudioFile, AudioProperties, CompressionSettings, CompressionReport, CompressionProgress)
├── ViewModels/      # MainViewModel — UI state + commands
├── Views/           # XAML UserControls (Properties, Playback, Settings, Compression, Monitoring)
├── Services/        # FileDialog, AudioFile, AudioSample, Playback, Compression (wrap files / NAudio / dialogs)
├── Compression/     # Pure-C# codecs — no WPF/NAudio deps
│   ├── ICompressor.cs
│   ├── Algorithms/  # DeltaModulation, AdaptiveDeltaModulation, Dpcm, NonlinearQuantization
│   ├── BitStream.cs            # multi-bit packer/unpacker
│   ├── CompressedAudioFile.cs  # the .sz binary format
│   └── CompressorFactory.cs
├── Helpers/         # Value converters
├── App.xaml(.cs)    # Composition root (manual DI)
└── MainWindow.xaml(.cs)
```

**Key principle:** the `Compression/` layer is pure C# (takes `float[]`, returns `byte[]`) — no UI or audio-library dependencies — so the algorithms are testable and reusable. Services wrap the outside world; the ViewModel orchestrates.

---

## 📦 The `.sz` compressed format

A custom binary format: a **32-byte header** + the algorithm-specific payload.

| Offset | Field | Notes |
|---|---|---|
| 0–3 | Magic + version | `'S' 'Z' 0x00 0x01` |
| 4 | Algorithm id | picks the decoder |
| 5–7 | Channels, original bits/sample, reserved | |
| 8–11 | Sample rate | |
| 12–19 | Total sample frames | |
| 20–23 | Step size (Δ) | DM / ADM |
| 24–27 | Quantization levels | DPCM / μ-law |
| 28–31 | Payload length | |
| 32+ | Payload | compressed bytes |

The header is self-describing, so decompression needs no external information.

---

## 🚀 Getting started

### Prerequisites
- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Visual Studio 2022+ (optional) or the `dotnet` CLI

### Build & run
```bash
# from the project folder
dotnet build
dotnet run --project SonicZip.csproj
```
Or open `SonicZip.slnx` in Visual Studio and press **F5**.

---

## 🎚 Usage

1. **Load** — drag a `.wav`/`.mp3` onto the window, or click **Open File**.
2. **Inspect & play** — properties appear automatically; use the transport controls to preview.
3. **Configure** — pick an algorithm and its setting (Δ for DM/ADM, quantization levels for DPCM/μ-law), and optionally a target sample rate.
4. **Compress** — click **Compress**, watch the progress bar + live charts; cancel anytime.
5. **Decompress** — pick a `.sz` file; the decoded WAV auto-loads for playback.
6. **Report** — view the result card and **Export report (.txt)**.
7. **Reset** — restore the original file and default settings.

---

## 🧪 Testing notes

- **Use WAV files for measuring compression.** WAV is raw PCM, so our algorithms compress real data and the ratios are meaningful.
- **MP3 is already compressed** (a lossy perceptual codec). Loading an MP3 decodes it to full-size PCM first, so compressing then decompressing yields a WAV **larger than the original MP3** — that's expected (it returns to raw PCM), and comparing against the MP3 size is not a fair measure of our codecs.

---

## 📚 Academic context

Course project for **Multimedia Systems (2026)**, Damascus University.
Implements all 11 required features with 4 compression algorithms (the spec requires ≥ 3).

---

## 📄 License

Educational project — free to use for learning purposes.
