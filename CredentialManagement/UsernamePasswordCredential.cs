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

using System.Text.Json.Serialization;

namespace EdwinLandy.Utilities.CredentialManagement;

/// <summary>
/// A credential consisting of a username and password pair.
/// </summary>
public sealed class UsernamePasswordCredential : Credential
{
    /// <summary>
    /// Delegate signature for checking whether a <see cref="UsernamePasswordCredential"/> is valid or current.
    /// </summary>
    public delegate CredentialCheckerResult CredentialChecker(UsernamePasswordCredential credential);

    /// <summary>
    /// Gets the username.
    /// </summary>
    public string UserName { get; }

    /// <summary>
    /// Gets the password.
    /// </summary>
    public string Password { get; }

    /// <summary>
    /// Initializes a new <see cref="UsernamePasswordCredential"/>.
    /// </summary>
    /// <param name="userName">The username.</param>
    /// <param name="password">The password.</param>
    /// <param name="name">The logical credential name (defaults to <c>UsernamePasswordCredential</c>).</param>
    /// <param name="version">The credential rotation version (defaults to 1).</param>
    [JsonConstructor]
    public UsernamePasswordCredential(
        string userName,
        string password,
        string name = nameof(UsernamePasswordCredential),
        int version = 1)
        : base(name, version)
    {
        UserName = userName;
        Password = password;
    }

    /// <summary>
    /// Checks whether this credential is currently active using the supplied checker delegate.
    /// </summary>
    public bool IsCurrent(CredentialChecker currentnessChecker)
    {
        ArgumentNullException.ThrowIfNull(currentnessChecker);
        return currentnessChecker(this).Result;
    }

    /// <summary>
    /// Asynchronously checks whether this credential is currently active using the supplied async checker.
    /// </summary>
    public async Task<bool> IsCurrentAsync(
        Func<UsernamePasswordCredential, CancellationToken, Task<CredentialCheckerResult>> currentnessChecker,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(currentnessChecker);
        CredentialCheckerResult result = await currentnessChecker(this, cancellationToken).ConfigureAwait(false);
        return result.Result;
    }

    /// <inheritdoc />
    public override bool IsProper() => PropernessChecker(this).Result;

    /// <summary>
    /// Evaluates whether <paramref name="credential"/> has non-empty username and password values.
    /// </summary>
    public static CredentialCheckerResult PropernessChecker(UsernamePasswordCredential credential)
    {
        ArgumentNullException.ThrowIfNull(credential);

        if (string.IsNullOrEmpty(credential.UserName) || string.IsNullOrEmpty(credential.Password))
        {
            return new CredentialCheckerResult(
                false,
                "Both 'UserName' and 'Password' items must not be null or empty strings.");
        }

        return new CredentialCheckerResult(true, "Passed properness checks.");
    }
}
