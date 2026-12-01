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

using System.Net.Http;
using System.Threading;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiHttpClientFactoryTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiHttpClientFactory>();

    private QueryApiHttpClientFactory CreateFactory()
    {
        _autoMocker.GetMock<IQueryApiHttpHandlerFactory>()
            .Setup(x => x.CreateHandler())
            .Returns(() => new SocketsHttpHandler());
        return _autoMocker.CreateInstance<QueryApiHttpClientFactory>();
    }

    [Fact]
    public void CreateClient_HasNoRequestTimeout_SoTheServerTimeoutAndTheCallersTokenGovern()
    {
        var factory = CreateFactory();

        using var client = factory.CreateClient();

        client.Timeout.Should().Be(Timeout.InfiniteTimeSpan);
    }

    [Fact]
    public void CreateClient_SendsTheDriversUserAgent()
    {
        var factory = CreateFactory();

        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.UserAgent.ToString().Should().Be(Config.DefaultUserAgent);
    }
}
