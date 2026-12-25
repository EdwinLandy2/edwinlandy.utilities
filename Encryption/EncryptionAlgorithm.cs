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
/// Supported symmetric encryption algorithms.
/// </summary>
public enum EncryptionAlgorithm
{
    /// <summary>
    /// AES with a 256-bit key in CBC mode with PKCS#7 padding.
    /// Supports streaming via <see cref="SymmetricEncryptorStream"/> and <see cref="SymmetricDecryptorStream"/>.
    /// </summary>
    Aes256Cbc,

    /// <summary>
    /// AES with a 256-bit key in GCM authenticated encryption mode (AEAD).
    /// Provides both confidentiality and integrity via an authentication tag.
    /// </summary>
    Aes256Gcm,
}
