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

namespace EdwinLandy.Utilities.CredentialManagement;

/// <summary>
/// Base class for named, versioned credentials supporting credential rotation.
/// </summary>
public abstract class Credential : IComparable<Credential>
{
    /// <summary>
    /// Gets or sets the logical name of the credential.
    /// </summary>
    public string Name
    {
        get;
        set
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value;
        }
    }

    /// <summary>
    /// Gets or sets the credential version number for credential rotation.
    /// </summary>
    public int Version
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            field = value;
        }
    }

    /// <summary>
    /// Initializes a new instance of <see cref="Credential"/>.
    /// </summary>
    /// <param name="name">The logical name of the credential.</param>
    /// <param name="version">The rotation version number (defaults to 1).</param>
    protected Credential(string name, int version = 1)
    {
        Name = name;
        Version = version;
    }

    /// <summary>
    /// Validates whether this credential satisfies structural and content requirements.
    /// </summary>
    public abstract bool IsProper();

    /// <inheritdoc />
    public int CompareTo(Credential? other) =>
        other is null ? 1 : Version.CompareTo(other.Version);
}

/// <summary>
/// Represents the outcome of a credential validation or currentness check.
/// </summary>
/// <param name="Result">Whether the check passed.</param>
/// <param name="ResultReason">A human-readable explanation of the check outcome.</param>
public sealed record CredentialCheckerResult(bool Result, string ResultReason);

/// <summary>
/// Exception thrown when a credential check fails with a structured result or underlying error.
/// </summary>
public sealed class CredentialCheckerException : Exception
{
    /// <summary>
    /// Gets the associated <see cref="CredentialCheckerResult"/>, if available.
    /// </summary>
    public CredentialCheckerResult? Result { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="CredentialCheckerException"/> with a message and checker result.
    /// </summary>
    public CredentialCheckerException(string message, CredentialCheckerResult result)
        : base(message)
    {
        Result = result;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="CredentialCheckerException"/> with a message and inner exception.
    /// </summary>
    public CredentialCheckerException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
