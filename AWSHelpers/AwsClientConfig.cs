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

using Amazon;

namespace EdwinLandy.Utilities.AWS;

/// <summary>
/// Configuration pairing an <see cref="IAwsCredential"/> with a target AWS <see cref="RegionEndpoint"/>.
/// </summary>
public sealed record AwsClientConfig
{
    /// <summary>
    /// Gets the AWS credential used to authenticate requests.
    /// </summary>
    public IAwsCredential Credential { get; }

    /// <summary>
    /// Gets the target AWS region endpoint.
    /// </summary>
    public RegionEndpoint Region { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="AwsClientConfig"/>.
    /// </summary>
    /// <param name="credential">The AWS credential.</param>
    /// <param name="region">The target AWS region.</param>
    public AwsClientConfig(IAwsCredential credential, RegionEndpoint region)
    {
        ArgumentNullException.ThrowIfNull(credential);
        ArgumentNullException.ThrowIfNull(region);

        Credential = credential;
        Region = region;
    }
}
