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

using System;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiProtocolAdapterTests
{
    private readonly Mock<IConnectivityVerifier> _connectivityVerifier = new();
    private readonly Mock<ISessionFactory> _sessionFactory = new();

    private QueryApiProtocolAdapter CreateAdapter() =>
        new(_connectivityVerifier.Object, _sessionFactory.Object);

    [Fact]
    public void Constructor_NullConnectivityVerifier_Throws()
    {
        var act = () => new QueryApiProtocolAdapter(null!, _sessionFactory.Object);
        act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("connectivityVerifier");
    }

    [Fact]
    public void Constructor_NullSessionFactory_Throws()
    {
        var act = () => new QueryApiProtocolAdapter(_connectivityVerifier.Object, null!);
        act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("sessionFactory");
    }

    [Fact]
    public void CreateSession_DelegatesToFactory()
    {
        var config = new SessionConfig();
        var expected = new Mock<IInternalAsyncSession>().Object;
        _sessionFactory.Setup(f => f.CreateSession(config, true)).Returns(expected);

        var result = CreateAdapter().CreateSession(config, reactive: false, telemetryEnabled: true);

        result.Should().BeSameAs(expected);
    }

    [Fact]
    public void CreateSession_Reactive_ThrowsNotSupported()
    {
        var act = () => CreateAdapter().CreateSession(new SessionConfig(), reactive: true, telemetryEnabled: false);
        act.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public async Task SupportsReAuthAsync_ReturnsTrue()
    {
        var result = await CreateAdapter().SupportsReAuthAsync();

        result.Should().BeTrue();
    }

    [Fact]
    public void GetRoutingTable_ReturnsAnEmptyTableForTheDatabase()
    {
        var table = CreateAdapter().GetRoutingTable("movies");

        table.Database.Should().Be("movies");
        table.Readers.Should().BeEmpty();
        table.Writers.Should().BeEmpty();
    }

    [Fact]
    public async Task ForceRoutingTableUpdateAsync_ReturnsAnEmptyTableForTheDatabase()
    {
        var table = await CreateAdapter().ForceRoutingTableUpdateAsync("movies", Bookmarks.From(Array.Empty<string>()));

        table.Database.Should().Be("movies");
        table.Readers.Should().BeEmpty();
        table.Writers.Should().BeEmpty();
    }

    [Fact]
    public async Task SupportsMultiDbAsync_ReturnsTrue()
    {
        var result = await CreateAdapter().SupportsMultiDbAsync();
        result.Should().BeTrue();
    }

    private (Mock<IInternalAsyncSession> Session, Mock<IResultCursor> Cursor) FactoryCreatesAPingSession()
    {
        var cursor = new Mock<IResultCursor>();
        var session = new Mock<IInternalAsyncSession>();
        session.Setup(s => s.RunAsync("CALL db.ping()")).ReturnsAsync(cursor.Object);
        _sessionFactory
            .Setup(f => f.CreateSession(It.IsAny<SessionConfig>(), It.IsAny<bool>()))
            .Returns(session.Object);
        return (session, cursor);
    }

    [Fact]
    public async Task VerifyConnectivityAndGetInfoAsync_ReturnsServerInfoFromVerifier()
    {
        var serverInfo = new Mock<IServerInfo>().Object;
        _connectivityVerifier
            .Setup(h => h.VerifyAsync(default))
            .ReturnsAsync(serverInfo);
        FactoryCreatesAPingSession();

        var result = await CreateAdapter().VerifyConnectivityAndGetInfoAsync();

        result.Should().BeSameAs(serverInfo);
    }

    [Fact]
    public async Task VerifyConnectivityAndGetInfoAsync_VerifierThrows_Propagates()
    {
        var exception = new ServiceUnavailableException("down");
        _connectivityVerifier
            .Setup(h => h.VerifyAsync(default))
            .ThrowsAsync(exception);

        var act = () => CreateAdapter().VerifyConnectivityAndGetInfoAsync();

        await act.Should().ThrowAsync<ServiceUnavailableException>().WithMessage("down");
    }

    [Fact]
    public async Task VerifyConnectivityAndGetInfoAsync_PingsTheSystemDatabaseWithTheDriversAuth()
    {
        _connectivityVerifier.Setup(h => h.VerifyAsync(default)).ReturnsAsync(new Mock<IServerInfo>().Object);
        var (session, cursor) = FactoryCreatesAPingSession();
        SessionConfig? created = null;
        _sessionFactory
            .Setup(f => f.CreateSession(It.IsAny<SessionConfig>(), It.IsAny<bool>()))
            .Callback<SessionConfig, bool>((config, _) => created = config)
            .Returns(session.Object);
        var consumed = false;
        cursor.Setup(c => c.ConsumeAsync()).Callback(() => consumed = true).ReturnsAsync(Mock.Of<IResultSummary>());

        await CreateAdapter().VerifyConnectivityAndGetInfoAsync();

        created!.Database.Should().Be("system");
        created.AuthToken.Should().BeNull();
        consumed.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyConnectivityAndGetInfoAsync_WhenThePingIsRejected_Throws()
    {
        _connectivityVerifier.Setup(h => h.VerifyAsync(default)).ReturnsAsync(new Mock<IServerInfo>().Object);
        var (session, _) = FactoryCreatesAPingSession();
        session.Setup(s => s.RunAsync("CALL db.ping()"))
            .ThrowsAsync(new AuthenticationException("The client is unauthorized due to authentication failure."));

        var act = () => CreateAdapter().VerifyConnectivityAndGetInfoAsync();

        await act.Should().ThrowAsync<AuthenticationException>();
    }

    [Fact]
    public async Task VerifyConnectivityAndGetInfoAsync_WhenThePingFailsWhileBeingConsumed_Throws()
    {
        _connectivityVerifier.Setup(h => h.VerifyAsync(default)).ReturnsAsync(new Mock<IServerInfo>().Object);
        var (_, cursor) = FactoryCreatesAPingSession();
        cursor.Setup(c => c.ConsumeAsync())
            .ThrowsAsync(new ClientException("Neo.ClientError.Security.Forbidden", "forbidden"));

        var act = () => CreateAdapter().VerifyConnectivityAndGetInfoAsync();

        await act.Should().ThrowAsync<ClientException>();
    }

    [Fact]
    public async Task VerifyAuthenticationAsync_PingsTheSystemDatabaseWithTheGivenToken_AndReturnsTrue()
    {
        var token = AuthTokens.Basic("neo4j", "secret");
        var (session, _) = FactoryCreatesAPingSession();
        SessionConfig? created = null;
        _sessionFactory
            .Setup(f => f.CreateSession(It.IsAny<SessionConfig>(), It.IsAny<bool>()))
            .Callback<SessionConfig, bool>((config, _) => created = config)
            .Returns(session.Object);

        var result = await CreateAdapter().VerifyAuthenticationAsync(token);

        result.Should().BeTrue();
        created!.Database.Should().Be("system");
        created.AuthToken.Should().BeSameAs(token);
    }

    [Theory]
    [InlineData("Neo.ClientError.Security.CredentialsExpired")]
    [InlineData("Neo.ClientError.Security.Forbidden")]
    [InlineData("Neo.ClientError.Security.TokenExpired")]
    [InlineData("Neo.ClientError.Security.Unauthorized")]
    public async Task VerifyAuthenticationAsync_ReturnsFalse_WhenThePingIsRejectedForCredentials(string code)
    {
        var (session, _) = FactoryCreatesAPingSession();
        session.Setup(s => s.RunAsync("CALL db.ping()")).ThrowsAsync(new ClientException(code, "rejected"));

        var result = await CreateAdapter().VerifyAuthenticationAsync(AuthTokens.None);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyAuthenticationAsync_ReturnsFalse_WhenTheCredentialRejectionArrivesWhileConsuming()
    {
        var (_, cursor) = FactoryCreatesAPingSession();
        cursor.Setup(c => c.ConsumeAsync())
            .ThrowsAsync(new ClientException("Neo.ClientError.Security.Unauthorized", "rejected"));

        var result = await CreateAdapter().VerifyAuthenticationAsync(AuthTokens.None);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyAuthenticationAsync_Throws_WhenThePingFailsForAnyOtherReason()
    {
        var (session, _) = FactoryCreatesAPingSession();
        session.Setup(s => s.RunAsync("CALL db.ping()")).ThrowsAsync(new ServiceUnavailableException("down"));

        var act = () => CreateAdapter().VerifyAuthenticationAsync(AuthTokens.None);

        await act.Should().ThrowAsync<ServiceUnavailableException>();
    }
}
