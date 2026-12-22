namespace TeinteLab.Color;

/// <summary>
/// Standard transfer functions used by the color pipeline.
/// </summary>
public static class TransferFunctions
{
    /// <summary>Decodes an sRGB-encoded value to linear light.</summary>
    public static double SrgbToLinear(double value)
    {
        var clamped = Math.Clamp(value, 0.0, 1.0);
        return clamped <= 0.04045
            ? clamped / 12.92
            : Math.Pow((clamped + 0.055) / 1.055, 2.4);
    }

    /// <summary>Encodes a linear-light value with the sRGB transfer function.</summary>
    public static double LinearToSrgb(double value)
    {
        var clamped = Math.Clamp(value, 0.0, 1.0);
        return clamped <= 0.0031308
            ? clamped * 12.92
            : (1.055 * Math.Pow(clamped, 1.0 / 2.4)) - 0.055;
    }

    /// <summary>
    /// Samples the sRGB electro-optical transfer function for an ICC 'curv' tag.
    /// </summary>
    public static ushort[] SampleSrgbEotf(int count = 1024)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 2);

        var samples = new ushort[count];
        for (var i = 0; i < count; i++)
        {
            var encoded = i / (double)(count - 1);
            samples[i] = (ushort)Math.Round(SrgbToLinear(encoded) * 65535.0, MidpointRounding.AwayFromZero);
        }

        return samples;
    }
}
