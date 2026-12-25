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
using Amazon.IdentityManagement;
using Amazon.IdentityManagement.Model;
using Amazon.Runtime;
using EdwinLandy.Utilities.CredentialManagement;

namespace EdwinLandy.Utilities.AWS.Iam;

/// <summary>
/// An AWS IAM user access key credential supporting rotation versioning.
/// </summary>
public sealed class UserCredential : Credential, IAwsCredential
{
    /// <summary>
    /// Gets the AWS access key ID.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the AWS secret access key.
    /// </summary>
    public string Secret { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="UserCredential"/>.
    /// </summary>
    /// <param name="key">The IAM access key ID.</param>
    /// <param name="secret">The IAM secret access key.</param>
    /// <param name="name">The logical name identifying this credential.</param>
    /// <param name="version">The incremental version number used for key rotation.</param>
    [JsonConstructor]
    public UserCredential(string key, string secret, string name, int version = 1)
        : base(name, version)
    {
        Key = key;
        Secret = secret;
    }

    /// <inheritdoc />
    public override bool IsProper() => PropernessChecker(this).Result;

    /// <summary>
    /// Validates that <see cref="Key"/> and <see cref="Secret"/> are non-empty.
    /// </summary>
    public static CredentialCheckerResult PropernessChecker(UserCredential credential)
    {
        ArgumentNullException.ThrowIfNull(credential);

        if (string.IsNullOrWhiteSpace(credential.Key) || string.IsNullOrWhiteSpace(credential.Secret))
        {
            return new CredentialCheckerResult(false, "Both Key and Secret values must not be null or empty.");
        }

        return new CredentialCheckerResult(true, "Properness checker passed.");
    }

    /// <summary>
    /// Checks whether this credential's access key is currently active in AWS IAM.
    /// </summary>
    /// <param name="credential">The IAM user credential to verify.</param>
    /// <param name="iamClient">Optional pre-configured IAM client (useful for testing).</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    public static async Task<CredentialCheckerResult> CurrentnessCheckerAsync(
        UserCredential credential,
        IAmazonIdentityManagementService? iamClient = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credential);

        using ListAccessKeyTransaction transaction = iamClient is not null
            ? new ListAccessKeyTransaction(iamClient)
            : new ListAccessKeyTransaction(credential);

        try
        {
            ListAccessKeysResponse response = await transaction.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            bool isActive = (response.AccessKeyMetadata ?? []).Any(
                meta => string.Equals(meta.AccessKeyId, credential.Key, StringComparison.Ordinal)
                    && meta.Status == StatusType.Active);

            return isActive
                ? new CredentialCheckerResult(true, "Access key is active in AWS IAM.")
                : new CredentialCheckerResult(false, "Access key was not found or is not active in AWS IAM.");
        }
        catch (AmazonServiceException ex)
        {
            return new CredentialCheckerResult(false, $"IAM verification failed: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public AWSCredentials GetAwsCredentials() => new BasicAWSCredentials(Key, Secret);
}
