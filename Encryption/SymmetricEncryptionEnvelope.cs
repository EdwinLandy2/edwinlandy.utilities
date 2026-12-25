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

namespace EdwinLandy.Utilities.Encryption;

/// <summary>
/// Self-describing encrypted payload containing ciphertext, IV/nonce, optional authentication tag,
/// and non-secret key derivation parameters needed for decryption.
/// </summary>
public sealed class SymmetricEncryptionEnvelope
{
    /// <summary>
    /// Gets the ciphertext bytes.
    /// </summary>
    public required byte[] EncryptedData { get; init; }

    /// <summary>
    /// Gets the non-secret key derivation parameters used to derive the encryption key.
    /// </summary>
    public required SymmetricEncryptionOvertKeyParameters KeyParameters { get; init; }

    /// <summary>
    /// Gets the initialization vector (for CBC) or nonce (for GCM).
    /// </summary>
    public required byte[] IV { get; init; }

    /// <summary>
    /// Gets the authentication tag for AEAD algorithms such as <see cref="EncryptionAlgorithm.Aes256Gcm"/>,
    /// or <see langword="null"/> for non-authenticated algorithms.
    /// </summary>
    public byte[]? AuthenticationTag { get; init; }
}
