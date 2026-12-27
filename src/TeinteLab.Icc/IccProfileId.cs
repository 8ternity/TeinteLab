using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace TeinteLab.Icc;

/// <summary>ICC profile ID helpers (MD5 over the profile with volatile fields zeroed).</summary>
public static class IccProfileId
{
    [SuppressMessage(
        "Security",
        "CA5351:Do Not Use Broken Cryptographic Algorithms",
        Justification = "The ICC specification defines the profile ID as an MD5 digest. It is not used for security.")]
    public static byte[] Compute(ReadOnlySpan<byte> profile)
    {
        if (profile.Length < 100)
        {
            throw new ArgumentException("Profile is too short to contain an ICC header.", nameof(profile));
        }

        var copy = profile.ToArray();
        Array.Clear(copy, 44, 4);  // profile flags
        Array.Clear(copy, 64, 4);  // rendering intent
        Array.Clear(copy, 84, 16); // profile ID
        return MD5.HashData(copy);
    }

    public static string ToHex(ReadOnlySpan<byte> id) => Convert.ToHexString(id).ToLowerInvariant();
}
