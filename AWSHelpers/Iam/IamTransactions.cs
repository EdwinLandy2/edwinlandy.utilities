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

using Amazon.IdentityManagement;
using Amazon.IdentityManagement.Model;
using Amazon.Runtime;

namespace EdwinLandy.Utilities.AWS.Iam;

/// <summary>
/// Base class for AWS IAM transactions.
/// </summary>
public abstract class IamTransaction<TRequest, TResponse> : AwsTransaction<TRequest, TResponse, IAmazonIdentityManagementService>
    where TRequest : AmazonWebServiceRequest
    where TResponse : AmazonWebServiceResponse
{
    /// <summary>
    /// Initializes an IAM transaction creating its own <see cref="AmazonIdentityManagementServiceClient"/>.
    /// </summary>
    protected IamTransaction(IAwsCredential credential)
        : base(
            new AmazonIdentityManagementServiceClient(
                (credential ?? throw new ArgumentNullException(nameof(credential))).GetAwsCredentials()),
            ownsClient: true)
    {
    }

    /// <summary>
    /// Initializes an IAM transaction using a caller-supplied <see cref="IAmazonIdentityManagementService"/>.
    /// </summary>
    protected IamTransaction(IAmazonIdentityManagementService client)
        : base(client, ownsClient: false)
    {
    }
}

/// <summary>
/// Lists IAM access keys for the current or specified IAM user.
/// </summary>
public sealed class ListAccessKeyTransaction : IamTransaction<ListAccessKeysRequest, ListAccessKeysResponse>
{
    /// <summary>
    /// Initializes a new <see cref="ListAccessKeyTransaction"/> using the supplied credential.
    /// </summary>
    public ListAccessKeyTransaction(IAwsCredential credential, string? userName = null)
        : base(credential)
    {
        Request = new ListAccessKeysRequest { UserName = userName };
    }

    /// <summary>
    /// Initializes a new <see cref="ListAccessKeyTransaction"/> using an injected IAM client.
    /// </summary>
    public ListAccessKeyTransaction(IAmazonIdentityManagementService client, string? userName = null)
        : base(client)
    {
        Request = new ListAccessKeysRequest { UserName = userName };
    }

    /// <inheritdoc />
    public override async Task<ListAccessKeysResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Response = await Client.ListAccessKeysAsync(Request, cancellationToken).ConfigureAwait(false);
        return Response;
    }
}
