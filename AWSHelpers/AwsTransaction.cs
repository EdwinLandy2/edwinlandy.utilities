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

namespace EdwinLandy.Utilities.AWS;

/// <summary>
/// Base class encapsulating an AWS request, response, and service client lifecycle.
/// </summary>
/// <typeparam name="TRequest">The AWS request type.</typeparam>
/// <typeparam name="TResponse">The AWS response type.</typeparam>
/// <typeparam name="TClient">The AWS service client interface or type.</typeparam>
public abstract class AwsTransaction<TRequest, TResponse, TClient> : IDisposable
    where TRequest : AmazonWebServiceRequest
    where TResponse : AmazonWebServiceResponse
    where TClient : IAmazonService, IDisposable
{
    private readonly bool _ownsClient;
    private bool _disposed;

    /// <summary>
    /// Gets the AWS service client used to execute this transaction.
    /// </summary>
    public TClient Client { get; }

    /// <summary>
    /// Gets or sets the AWS request to send.
    /// </summary>
    public TRequest Request { get; protected set; } = default!;

    /// <summary>
    /// Gets the AWS response returned by the last <see cref="ExecuteAsync"/> call, if executed.
    /// </summary>
    public TResponse? Response { get; protected set; }

    /// <summary>
    /// Initializes a new instance of <see cref="AwsTransaction{TRequest, TResponse, TClient}"/>.
    /// </summary>
    /// <param name="client">The AWS service client.</param>
    /// <param name="ownsClient">Whether this transaction owns and should dispose <paramref name="client"/>.</param>
    protected AwsTransaction(TClient client, bool ownsClient = true)
    {
        ArgumentNullException.ThrowIfNull(client);
        Client = client;
        _ownsClient = ownsClient;
    }

    /// <summary>
    /// Executes the configured AWS request asynchronously and populates <see cref="Response"/>.
    /// </summary>
    public abstract Task<TResponse> ExecuteAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Releases managed resources owned by this transaction.
    /// </summary>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing && _ownsClient)
        {
            Client.Dispose();
        }

        _disposed = true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }
}
