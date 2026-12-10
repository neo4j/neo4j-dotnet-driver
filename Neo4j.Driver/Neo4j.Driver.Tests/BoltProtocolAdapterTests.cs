// Copyright (c) "Neo4j"
// Neo4j Sweden AB [https://neo4j.com]
// 
// Licensed under the Apache License, Version 2.0 (the "License").
// You may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
//     http://www.apache.org/licenses/LICENSE-2.0
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

#nullable enable

using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.Connector;
using Xunit;

namespace Neo4j.Driver.Tests;

public class BoltProtocolAdapterTests
{
    private readonly Mock<IConnectionProvider> _connectionProvider = new();

    private BoltProtocolAdapter CreateAdapter()
    {
        return new BoltProtocolAdapter(_connectionProvider.Object, TestDriverContext.MockContext);
    }

    private void AcquireReturnsAConnection()
    {
        _connectionProvider
            .Setup(x => x.AcquireAsync(It.IsAny<AccessMode>(), It.IsAny<string>(), It.IsAny<SessionConfig>(), It.IsAny<Bookmarks>(), It.IsAny<bool>()))
            .ReturnsAsync(Mock.Of<IConnection>());
    }

    [Fact]
    public async Task VerifyAuthenticationAsync_ReturnsTrue_WhenAConnectionCanBeAcquiredWithTheToken()
    {
        AcquireReturnsAConnection();

        var verified = await CreateAdapter().VerifyAuthenticationAsync(AuthTokens.Basic("neo4j", "secret"));

        verified.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyAuthenticationAsync_AcquiresAgainstTheSystemDatabaseWithTheToken()
    {
        AcquireReturnsAConnection();
        var token = AuthTokens.Basic("neo4j", "secret");
        SessionConfig? acquiredWith = null;
        _connectionProvider
            .Setup(x => x.AcquireAsync(It.IsAny<AccessMode>(), It.IsAny<string>(), It.IsAny<SessionConfig>(), It.IsAny<Bookmarks>(), It.IsAny<bool>()))
            .Callback<AccessMode, string, SessionConfig, Bookmarks, bool>((_, _, config, _, _) => acquiredWith = config)
            .ReturnsAsync(Mock.Of<IConnection>());

        await CreateAdapter().VerifyAuthenticationAsync(token);

        (acquiredWith?.Database, acquiredWith?.AuthToken).Should().Be(("system", token));
    }

    [Fact]
    public async Task VerifyAuthenticationAsync_ReturnsFalse_WhenTheServerRejectsTheCredentials()
    {
        _connectionProvider
            .Setup(x => x.AcquireAsync(It.IsAny<AccessMode>(), It.IsAny<string>(), It.IsAny<SessionConfig>(), It.IsAny<Bookmarks>(), It.IsAny<bool>()))
            .ThrowsAsync(new Neo4jException("Neo.ClientError.Security.Unauthorized", "bad credentials"));

        var verified = await CreateAdapter().VerifyAuthenticationAsync(AuthTokens.Basic("neo4j", "wrong"));

        verified.Should().BeFalse();
    }
}
