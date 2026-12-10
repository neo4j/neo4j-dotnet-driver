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

using System.Linq;
using System.Net;
using System.Net.Http;
using FluentAssertions;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiClusterAffinityTests
{
    private const string HeaderName = "neo4j-cluster-affinity";

    private static QueryApiClusterAffinity SubjectWith(string txId, string? affinity)
    {
        var tracker = new QueryApiTransactionContextTracker(new LoggingContextTracker());
        tracker.Set(new QueryApiTransactionContext(txId, affinity, AuthTokens.None));
        return new QueryApiClusterAffinity(tracker);
    }

    private static QueryApiClusterAffinity SubjectWithoutTransaction()
    {
        return new QueryApiClusterAffinity(new QueryApiTransactionContextTracker(new LoggingContextTracker()));
    }

    [Fact]
    public void Read_ReturnsAffinityValue_WhenResponseCarriesHeader()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Accepted);
        response.Headers.TryAddWithoutValidation(HeaderName, "shard-42");

        var result = SubjectWithoutTransaction().Read(response.Headers);

        result.Should().Be("shard-42");
    }

    [Fact]
    public void Read_ReturnsNull_WhenResponseDoesNotCarryHeader()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Accepted);

        var result = SubjectWithoutTransaction().Read(response.Headers);

        result.Should().BeNull();
    }

    [Fact]
    public void Read_JoinsMultipleHeaderValues_WithComma()
    {
        var response = new HttpResponseMessage(HttpStatusCode.Accepted);
        response.Headers.TryAddWithoutValidation(HeaderName, "shard-1");
        response.Headers.TryAddWithoutValidation(HeaderName, "shard-2");

        var result = SubjectWithoutTransaction().Read(response.Headers);

        result.Should().Be("shard-1,shard-2");
    }

    [Fact]
    public void Apply_AddsClusterAffinityHeader_WhenContextCarriesAffinityValue()
    {
        var request = new HttpRequestMessage();

        SubjectWith("tx-1", "shard-42").Apply(request);

        request.Headers.TryGetValues(HeaderName, out var values).Should().BeTrue();
        values!.Single().Should().Be("shard-42");
    }

    [Fact]
    public void Apply_DoesNotAddHeader_WhenContextHasNoClusterAffinity()
    {
        var request = new HttpRequestMessage();

        SubjectWith("tx-1", null).Apply(request);

        request.Headers.Contains(HeaderName).Should().BeFalse();
    }

    [Fact]
    public void Apply_DoesNotAddHeader_WhenNoTransactionHasBegun()
    {
        var request = new HttpRequestMessage();

        SubjectWithoutTransaction().Apply(request);

        request.Headers.Contains(HeaderName).Should().BeFalse();
    }
}
