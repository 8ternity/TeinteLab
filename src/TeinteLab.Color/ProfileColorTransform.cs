namespace TeinteLab.Color;

/// <summary>
/// Applies the profile-layer adjustments to sRGB colors in the same order as the
/// committed ICC path: a 1D tone curve in the encoded domain, followed by the
/// linear-light RGB matrix (white-point adaptation, channel gains, hue rotation,
/// saturation). Used by the in-app real-time preview so users see changes even
/// when the display driver refuses gamma ramps.
/// </summary>
public sealed class ProfileColorTransform
{
    /// <summary>Number of tone-curve samples used by the preview.</summary>
    public const int LutEntries = 1024;

    private readonly double[] _toneLut;
    private readonly Mat3 _matrix;

    public ProfileColorTransform(AdjustmentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var clamped = settings.Clamped();
        _toneLut = CurveBuilder.BuildLut(clamped, LutEntries);
        _matrix = MatrixBuilder.BuildRgbMatrix(clamped);
    }

    /// <summary>Transforms one sRGB color through the profile-layer pipeline.</summary>
    public (byte R, byte G, byte B) Apply(byte r, byte g, byte b)
    {
        // 1. Tone curve, per channel, in the encoded domain.
        var red = Tone(r);
        var green = Tone(g);
        var blue = Tone(b);

        // 2. Color matrix in linear light: temperature/tint (Bradford adaptation),
        //    channel gains, hue rotation and saturation.
        var linear = new Vec3(
            TransferFunctions.SrgbToLinear(red),
            TransferFunctions.SrgbToLinear(green),
            TransferFunctions.SrgbToLinear(blue));
        var adjusted = _matrix.Multiply(linear);

        // 3. Clamp to the displayable cube and re-encode.
        return (
            ToByte(TransferFunctions.LinearToSrgb(adjusted.X)),
            ToByte(TransferFunctions.LinearToSrgb(adjusted.Y)),
            ToByte(TransferFunctions.LinearToSrgb(adjusted.Z)));
    }

    private double Tone(byte value)
    {
        var encoded = value / 255.0;
        var index = (int)Math.Round(encoded * (LutEntries - 1), MidpointRounding.AwayFromZero);
        index = Math.Clamp(index, 0, LutEntries - 1);
        return _toneLut[index];
    }

    private static byte ToByte(double encoded)
    {
        var scaled = Math.Clamp(encoded, 0.0, 1.0) * 255.0;
        return (byte)Math.Clamp(Math.Round(scaled, MidpointRounding.AwayFromZero), 0, 255);
    }
}
