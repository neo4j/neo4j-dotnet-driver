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

using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.Core;

public class SessionContextTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<SessionContext>();

    private SessionContext SessionContextWith(IAuthToken? sessionToken)
    {
        var builder = SessionConfig.Builder;
        if (sessionToken is not null)
        {
            builder.WithAuthToken(sessionToken);
        }

        _autoMocker.Use(builder.Build());
        return _autoMocker.CreateInstance<SessionContext>();
    }

    [Fact]
    public async Task GetAuthTokenAsync_ReturnsTheSessionToken_WhenTheSessionHasOne()
    {
        var sessionToken = AuthTokens.Basic("session", "pass");
        _autoMocker.GetMock<IAuthTokenManager>()
            .Setup(m => m.GetTokenAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(AuthTokens.Basic("manager", "pass"));
        var subject = SessionContextWith(sessionToken);

        var token = await subject.GetAuthTokenAsync(TestContext.Current.CancellationToken);

        token.Should().BeSameAs(sessionToken);
    }

    [Fact]
    public async Task GetAuthTokenAsync_ReturnsTheManagersToken_WhenTheSessionHasNone()
    {
        var managerToken = AuthTokens.Basic("manager", "pass");
        _autoMocker.GetMock<IAuthTokenManager>()
            .Setup(m => m.GetTokenAsync(TestContext.Current.CancellationToken))
            .ReturnsAsync(managerToken);
        var subject = SessionContextWith(null);

        var token = await subject.GetAuthTokenAsync(TestContext.Current.CancellationToken);

        token.Should().BeSameAs(managerToken);
    }

    [Fact]
    public async Task HandleSecurityExceptionAsync_ReturnsFalse_ForASessionToken()
    {
        var sessionToken = AuthTokens.Basic("session", "pass");
        var failure = new SecurityException("Neo.ClientError.Security.Unauthorized", "no");
        _autoMocker.GetMock<IAuthTokenManager>()
            .Setup(m => m.HandleSecurityExceptionAsync(
                It.IsAny<IAuthToken>(),
                It.IsAny<SecurityException>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var subject = SessionContextWith(sessionToken);

        var handled = await subject.HandleSecurityExceptionAsync(
            sessionToken,
            failure,
            TestContext.Current.CancellationToken);

        handled.Should().BeFalse();
    }

    [Fact]
    public async Task HandleSecurityExceptionAsync_ReturnsWhatTheManagerSays_ForTheManagersToken()
    {
        var managerToken = AuthTokens.Basic("manager", "pass");
        var failure = new SecurityException("Neo.ClientError.Security.TokenExpired", "old");
        _autoMocker.GetMock<IAuthTokenManager>()
            .Setup(m => m.HandleSecurityExceptionAsync(managerToken, failure, TestContext.Current.CancellationToken))
            .ReturnsAsync(true);
        var subject = SessionContextWith(null);

        var handled = await subject.HandleSecurityExceptionAsync(
            managerToken,
            failure,
            TestContext.Current.CancellationToken);

        handled.Should().BeTrue();
    }
}
