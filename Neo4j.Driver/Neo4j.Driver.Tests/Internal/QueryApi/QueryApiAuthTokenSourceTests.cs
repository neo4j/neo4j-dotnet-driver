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
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiAuthTokenSourceTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiAuthTokenSource>();

    public QueryApiAuthTokenSourceTests()
    {
        _autoMocker.GetMock<ISessionContext>()
            .Setup(c => c.GetAuthTokenAsync(TestContext.Current.CancellationToken))
            .ReturnsAsync(AuthTokens.Bearer("from-the-session"));
    }

    [Fact]
    public async Task GetAuthTokenAsync_ReturnsTheSessionsToken_OutsideATransaction()
    {
        var subject = _autoMocker.CreateInstance<QueryApiAuthTokenSource>();

        var token = await subject.GetAuthTokenAsync(TestContext.Current.CancellationToken);

        token.Should().Be(AuthTokens.Bearer("from-the-session"));
    }

    [Fact]
    public async Task GetAuthTokenAsync_ReturnsTheTransactionsPinnedToken_InsteadOfTheSessions()
    {
        var pinned = AuthTokens.Bearer("pinned");
        var tracker = new QueryApiTransactionContextTracker(new LoggingContextTracker());
        tracker.Set(new QueryApiTransactionContext("tx-1", null, pinned));
        _autoMocker.Use<IQueryApiTransactionContextTracker>(tracker);
        var subject = _autoMocker.CreateInstance<QueryApiAuthTokenSource>();

        var token = await subject.GetAuthTokenAsync(TestContext.Current.CancellationToken);

        token.Should().BeSameAs(pinned);
    }
}
