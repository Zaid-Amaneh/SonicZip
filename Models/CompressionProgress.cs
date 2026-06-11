namespace SonicZip.Models;

public readonly record struct CompressionProgress(double Fraction, double Ratio, double SpeedMBps);
