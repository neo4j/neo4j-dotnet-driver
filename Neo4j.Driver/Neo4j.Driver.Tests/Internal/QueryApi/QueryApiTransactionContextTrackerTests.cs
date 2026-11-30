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
using FluentAssertions;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.MessageHandling;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiTransactionContextTrackerTests
{
    private readonly LoggingContextTracker _loggingContextTracker = new();

    private QueryApiTransactionContextTracker CreateTracker()
    {
        return new QueryApiTransactionContextTracker(_loggingContextTracker);
    }

    [Fact]
    public void Set_AddsTheTransactionToTheLoggingContext()
    {
        var subject = CreateTracker();

        subject.Set(new QueryApiTransactionContext("tx-1", null, AuthTokens.None));

        _loggingContextTracker.Contexts.Should().ContainSingle(c => c.Key == "transaction");
    }

    [Fact]
    public void Dispose_ReleasesTheTransactionLoggingContext()
    {
        var subject = CreateTracker();
        subject.Set(new QueryApiTransactionContext("tx-1", null, AuthTokens.None));

        subject.Dispose();

        _loggingContextTracker.Contexts.Should().BeEmpty();
    }

    [Fact]
    public void GetContext_Throws_WhenNoTransactionHasBegun()
    {
        var subject = CreateTracker();

        var act = () => subject.GetContext();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void GetContext_ReturnsTheContextThatWasSet()
    {
        var subject = CreateTracker();
        var context = new QueryApiTransactionContext("tx-1", null, AuthTokens.None);
        subject.Set(context);

        var result = subject.GetContext();

        result.Should().BeSameAs(context);
    }

    [Fact]
    public void TryGetContext_ReturnsFalse_WhenNoTransactionHasBegun()
    {
        var subject = CreateTracker();

        var found = subject.TryGetContext(out _);

        found.Should().BeFalse();
    }

    [Fact]
    public void TryGetContext_ReturnsTheContextThatWasSet()
    {
        var subject = CreateTracker();
        var context = new QueryApiTransactionContext("tx-1", null, AuthTokens.None);
        subject.Set(context);

        var found = subject.TryGetContext(out var result);

        found.Should().BeTrue();
        result.Should().BeSameAs(context);
    }
}
