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

using Amazon.Runtime;
using Amazon.S3;

namespace EdwinLandy.Utilities.AWS.S3;

/// <summary>
/// Base class for Amazon S3 transactions.
/// </summary>
public abstract class S3Transaction<TRequest, TResponse> : AwsTransaction<TRequest, TResponse, IAmazonS3>
    where TRequest : AmazonWebServiceRequest
    where TResponse : AmazonWebServiceResponse
{
    /// <summary>
    /// Initializes an S3 transaction creating its own <see cref="AmazonS3Client"/> from <paramref name="config"/>.
    /// </summary>
    protected S3Transaction(AwsClientConfig config)
        : base(
            new AmazonS3Client(
                (config ?? throw new ArgumentNullException(nameof(config))).Credential.GetAwsCredentials(),
                config.Region),
            ownsClient: true)
    {
    }

    /// <summary>
    /// Initializes an S3 transaction using a caller-supplied <see cref="IAmazonS3"/> client.
    /// </summary>
    protected S3Transaction(IAmazonS3 client)
        : base(client, ownsClient: false)
    {
    }
}
