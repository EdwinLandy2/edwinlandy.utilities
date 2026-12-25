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
using Amazon.Runtime;
using EdwinLandy.Utilities.CredentialManagement;

namespace EdwinLandy.Utilities.AWS.Iam;

/// <summary>
/// Represents ephemeral AWS STS / EC2 instance profile session credentials.
/// </summary>
public sealed class TemporaryCredential : Credential, IAwsCredential
{
    /// <summary>
    /// Gets the temporary AWS access key ID.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the temporary AWS secret access key.
    /// </summary>
    public string Secret { get; }

    /// <summary>
    /// Gets the AWS session token.
    /// </summary>
    public string Token { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="TemporaryCredential"/> with explicit key, secret, and token.
    /// Temporary credentials are ephemeral and always have version 1.
    /// </summary>
    [JsonConstructor]
    public TemporaryCredential(string name, string key, string secret, string token)
        : base(name, version: 1)
    {
        Key = key;
        Secret = secret;
        Token = token;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="TemporaryCredential"/> from AWS SDK <see cref="ImmutableCredentials"/>.
    /// </summary>
    public TemporaryCredential(string name, ImmutableCredentials instanceCredentials)
        : this(
            name,
            (instanceCredentials ?? throw new ArgumentNullException(nameof(instanceCredentials))).AccessKey,
            instanceCredentials.SecretKey,
            instanceCredentials.Token)
    {
    }

    /// <inheritdoc />
    public override bool IsProper() => PropernessChecker(this).Result;

    /// <summary>
    /// Validates that <see cref="Key"/>, <see cref="Secret"/>, and <see cref="Token"/> are non-empty.
    /// </summary>
    public static CredentialCheckerResult PropernessChecker(TemporaryCredential credential)
    {
        ArgumentNullException.ThrowIfNull(credential);

        if (string.IsNullOrWhiteSpace(credential.Key)
            || string.IsNullOrWhiteSpace(credential.Secret)
            || string.IsNullOrWhiteSpace(credential.Token))
        {
            return new CredentialCheckerResult(false, "Key, Secret, and Token properties must not be null or empty.");
        }

        return new CredentialCheckerResult(true, "Passed properness checks.");
    }

    /// <inheritdoc />
    public AWSCredentials GetAwsCredentials() => new SessionAWSCredentials(Key, Secret, Token);
}
