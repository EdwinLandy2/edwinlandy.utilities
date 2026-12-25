// Copyright (C) 2014-2026 Edwin Landy
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.

using System.Security.Cryptography;

namespace EdwinLandy.Utilities.Encryption;

/// <summary>
/// Cryptographically strong pseudorandom number and password generation utilities.
/// </summary>
public static class Prng
{
    // Printable ASCII characters from 33 ('!') to 126 ('~'), excluding space.
    private const string PrintableAsciiCharacters =
        "!\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

    /// <summary>
    /// Generates an array of cryptographically strong random bytes of the specified exact length.
    /// </summary>
    /// <param name="length">The exact number of random bytes to generate.</param>
    /// <returns>An array filled with cryptographically strong random bytes.</returns>
    public static byte[] GetRandomBytes(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return RandomNumberGenerator.GetBytes(length);
    }

    /// <summary>
    /// Generates an array of cryptographically strong random bytes whose length is uniformly chosen
    /// between <paramref name="minLength"/> and <paramref name="maxLength"/> (inclusive).
    /// </summary>
    /// <param name="minLength">The minimum number of bytes to return.</param>
    /// <param name="maxLength">The maximum number of bytes to return (inclusive).</param>
    /// <returns>An array filled with cryptographically strong random bytes.</returns>
    public static byte[] GetRandomBytes(int minLength = 16, int maxLength = 32)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, minLength);

        int length = minLength == maxLength
            ? minLength
            : maxLength == int.MaxValue
                ? RandomNumberGenerator.GetInt32(minLength, int.MaxValue)
                : RandomNumberGenerator.GetInt32(minLength, maxLength + 1);

        return RandomNumberGenerator.GetBytes(length);
    }

    /// <summary>
    /// Generates a cryptographically random Base64-encoded string derived from random bytes.
    /// </summary>
    /// <param name="minLength">The minimum number of random bytes before Base64 encoding.</param>
    /// <param name="maxLength">The maximum number of random bytes before Base64 encoding (inclusive).</param>
    /// <returns>A Base64 string representing random bytes.</returns>
    public static string GetRandomBase64Password(int minLength = 16, int maxLength = 32) =>
        Convert.ToBase64String(GetRandomBytes(minLength, maxLength));

    /// <summary>
    /// Generates a cryptographically random password composed of printable non-space ASCII characters (33-126)
    /// without modulo bias.
    /// </summary>
    /// <param name="length">The number of characters in the generated password.</param>
    /// <returns>A random printable ASCII password.</returns>
    public static string GetRandomPrintablePassword(int length = 16)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return length == 0
            ? string.Empty
            : RandomNumberGenerator.GetString(PrintableAsciiCharacters, length);
    }
}
