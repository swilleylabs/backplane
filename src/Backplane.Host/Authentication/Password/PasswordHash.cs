using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Backplane.Host.Authentication.Password;

/// <summary>Creates and checks password hashes in ASP.NET Core Identity's format (salted PBKDF2, base64).</summary>
internal static class PasswordHash
{
    // The iteration count is stored in each hash, so raising it later doesn't break existing ones.
    private const int Iterations = 210_000;

    // Format marker, three 4-byte header fields, 16-byte salt, 32-byte key.
    private const byte FormatMarker = 0x01;
    private const int Length = 1 + (3 * 4) + 16 + 32;

    private static readonly object _user = new();
    private static readonly PasswordHasher<object> _hasher =
        new(Options.Create(new PasswordHasherOptions { IterationCount = Iterations }));

    public static string Create(string password) => _hasher.HashPassword(_user, password);

    public static bool Matches(string hash, string password) =>
        _hasher.VerifyHashedPassword(_user, hash, password) != PasswordVerificationResult.Failed;

    /// <summary>Whether the text looks like a hash, so a plain-text password in its place is caught at startup.</summary>
    public static bool IsWellFormed(string text)
    {
        Span<byte> bytes = stackalloc byte[Length + 1];
        return Convert.TryFromBase64String(text, bytes, out var written) && written == Length && bytes[0] == FormatMarker;
    }
}
