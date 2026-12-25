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
/// Exception thrown when a matching <see cref="SymmetricEncryptionSecretKeyPassword"/> cannot be found
/// for the requested <see cref="SymmetricEncryptionSecretKeyPasswordId"/>.
/// </summary>
public sealed class SecretKeyPasswordNotFoundException : Exception
{
    /// <summary>
    /// Gets the password identifier that could not be located.
    /// </summary>
    public SymmetricEncryptionSecretKeyPasswordId? PasswordId { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="SecretKeyPasswordNotFoundException"/> class.
    /// </summary>
    public SecretKeyPasswordNotFoundException()
        : base("Password not found in password list.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SecretKeyPasswordNotFoundException"/> class with a message.
    /// </summary>
    /// <param name="message">The error message.</param>
    public SecretKeyPasswordNotFoundException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SecretKeyPasswordNotFoundException"/> class with a message and inner exception.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public SecretKeyPasswordNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SecretKeyPasswordNotFoundException"/> class for a specific password ID.
    /// </summary>
    /// <param name="passwordId">The missing password identifier.</param>
    public SecretKeyPasswordNotFoundException(SymmetricEncryptionSecretKeyPasswordId passwordId)
        : base($"Password '{passwordId}' was not found in the supplied password list.")
    {
        PasswordId = passwordId;
    }
}
