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
/// Represents a credential capable of producing AWS SDK <see cref="AWSCredentials"/>.
/// </summary>
public interface IAwsCredential
{
    /// <summary>
    /// Converts this credential into an AWS SDK <see cref="AWSCredentials"/> instance.
    /// </summary>
    AWSCredentials GetAwsCredentials();
}
