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
using System.Net.Http;
using System.Threading;
using FluentAssertions;
using FluentAssertions.Execution;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiHttpHandlerFactoryTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiHttpHandlerFactory>();

    private QueryApiHttpHandlerFactory CreateFactory(Action<ConfigBuilder>? config = null)
    {
        var builder = new ConfigBuilder(new Config());
        config?.Invoke(builder);
        _autoMocker.Use(builder.Build());
        return _autoMocker.CreateInstance<QueryApiHttpHandlerFactory>();
    }

    [Fact]
    public void CreateHandler_AppliesTheConnectionSettings_FromTheDriverConfig()
    {
        var factory = CreateFactory(
            builder => builder
                .WithConnectionTimeout(TimeSpan.FromSeconds(7))
                .WithMaxConnectionPoolSize(11)
                .WithConnectionIdleTimeout(TimeSpan.FromMinutes(3))
                .WithMaxConnectionLifetime(TimeSpan.FromMinutes(20)));

        using var handler = factory.CreateHandler();

        using var scope = new AssertionScope();
        handler.ConnectTimeout.Should().Be(TimeSpan.FromSeconds(7));
        handler.MaxConnectionsPerServer.Should().Be(11);
        handler.PooledConnectionIdleTimeout.Should().Be(TimeSpan.FromMinutes(3));
        handler.PooledConnectionLifetime.Should().Be(TimeSpan.FromMinutes(20));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-5000)]
    [InlineData(-60000)]
    public void CreateHandler_TreatsAnyNegativeIdleTimeoutAsNoLimit(int milliseconds)
    {
        var factory = CreateFactory(
            builder => builder.WithConnectionIdleTimeout(TimeSpan.FromMilliseconds(milliseconds)));

        using var handler = factory.CreateHandler();

        handler.PooledConnectionIdleTimeout.Should().Be(Timeout.InfiniteTimeSpan);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-5000)]
    [InlineData(-60000)]
    public void CreateHandler_TreatsAnyNegativeMaxLifetimeAsNoLimit(int milliseconds)
    {
        var factory = CreateFactory(
            builder => builder.WithMaxConnectionLifetime(TimeSpan.FromMilliseconds(milliseconds)));

        using var handler = factory.CreateHandler();

        handler.PooledConnectionLifetime.Should().Be(Timeout.InfiniteTimeSpan);
    }

    [Fact]
    public void CreateHandler_TreatsAnInfinitePoolSizeAsUnlimited()
    {
        var factory = CreateFactory(builder => builder.WithMaxConnectionPoolSize(Config.Infinite));

        using var handler = factory.CreateHandler();

        handler.MaxConnectionsPerServer.Should().Be(int.MaxValue);
    }

    [Fact]
    public void CreateHandler_SecuresTheHandler()
    {
        var factory = CreateFactory();

        using var handler = factory.CreateHandler();

        _autoMocker.GetMock<IQueryApiHttpSecurity>().Verify(x => x.Apply(handler), Times.Once);
    }
}
