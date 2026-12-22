namespace TeinteLab.Color;

/// <summary>
/// Builds the linear-light RGB matrix that is converted to the MHC2 XYZ adjustment.
/// For SDR output, Windows applies this matrix in the BT.709 wire color space, so
/// the helpers here always use sRGB/BT.709 primaries and luminance weights.
/// </summary>
public static class MatrixBuilder
{
    /// <summary>
    /// Builds the effective linear RGB-to-RGB matrix for the profile layer.
    /// Order: white point adaptation, channel gains, hue rotation, saturation,
    /// then white-point headroom scaling.
    /// </summary>
    public static Mat3 BuildRgbMatrix(AdjustmentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var matrix = Mat3.Identity;

        if (!IsNeutralWhitePoint(settings))
        {
            var targetWhite = WhitePoint.FromCct(settings.TemperatureKelvin, settings.Tint).ToXyz();
            var sourceWhite = RgbPrimaries.Srgb.White.ToXyz();

            // Bradford is an XYZ-to-XYZ transform. Convert it into the linear RGB
            // space that the rest of the profile matrix operates in:
            // A_rgb = XYZ->RGB * A_xyz * RGB->XYZ.
            var rgbToXyz = Colorimetry.RgbToXyz(RgbPrimaries.Srgb);
            var adaptation = rgbToXyz.Inverse * Colorimetry.Bradford(sourceWhite, targetWhite) * rgbToXyz;
            matrix = adaptation * matrix;
        }

        if (!IsNear(settings.GainR, 1.0) || !IsNear(settings.GainG, 1.0) || !IsNear(settings.GainB, 1.0))
        {
            matrix = Mat3.Diagonal(settings.GainR, settings.GainG, settings.GainB) * matrix;
        }

        if (!IsNear(settings.HueRotationDegrees, 0.0))
        {
            matrix = BuildHueRotation(settings.HueRotationDegrees) * matrix;
        }

        if (!IsNear(settings.Saturation, 1.0))
        {
            matrix = BuildSaturationMatrix(settings.Saturation) * matrix;
        }

        // Keep white inside the unit cube so that the profile does not clip.
        var white = matrix * Vec3.One;
        var maximum = white.MaxComponent;
        if (maximum > 1.0)
        {
            matrix = matrix.Scaled(1.0 / maximum);
        }

        return matrix;
    }

    /// <summary>
    /// Converts an RGB-to-RGB matrix into the XYZ-to-XYZ adjustment expected by
    /// the MHC2 tag. Windows applies its own source RGB-to-XYZ and XYZ-to-target
    /// RGB stages around this matrix.
    /// </summary>
    public static Mat3 BuildMhc2Matrix(AdjustmentSettings settings)
    {
        var rgbMatrix = BuildRgbMatrix(settings);

        if (rgbMatrix.IsApproximatelyEqual(Mat3.Identity))
        {
            return Mat3.Identity;
        }

        var rgbToXyz = Colorimetry.RgbToXyz(RgbPrimaries.Srgb);
        return rgbToXyz * rgbMatrix * rgbToXyz.Inverse;
    }

    /// <summary>
    /// Saturation matrix that preserves the white point:
    /// <c>S = s*I + (1-s)*ones*w^T</c>.
    /// </summary>
    public static Mat3 BuildSaturationMatrix(double saturation)
    {
        var weights = Colorimetry.SrgbLuminanceWeights;
        var chroma = 1.0 - saturation;

        return new Mat3(
            saturation + (chroma * weights.X), chroma * weights.Y, chroma * weights.Z,
            chroma * weights.X, saturation + (chroma * weights.Y), chroma * weights.Z,
            chroma * weights.X, chroma * weights.Y, saturation + (chroma * weights.Z));
    }

    /// <summary>
    /// Rotation around the neutral axis in linear RGB. Preserves white exactly.
    /// </summary>
    public static Mat3 BuildHueRotation(double degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var k = 1.0 / Math.Sqrt(3.0);

        var skew = new Mat3(
            0, -k, k,
            k, 0, -k,
            -k, k, 0);

        return Mat3.Identity + skew.Scaled(sine) + (skew * skew).Scaled(1.0 - cosine);
    }

    private static bool IsNeutralWhitePoint(AdjustmentSettings settings) =>
        IsNear(settings.TemperatureKelvin, 6500.0) && IsNear(settings.Tint, 0.0);

    private static bool IsNear(double value, double expected) => Math.Abs(value - expected) < 1e-12;
}
