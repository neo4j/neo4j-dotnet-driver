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

#nullable enable

using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiAutoCommitRequestTests
{
    private static QueryApiAutoCommitRequest AutoCommitWith(Query query, TransactionConfig? config = null)
    {
        return new QueryApiAutoCommitRequest(
            ["bm-1"],
            "banana_bob",
            AccessMode.Read,
            config ?? TransactionConfig.Default,
            query);
    }

    [Fact]
    public void CarriesTheStatementAndAsksForCounters()
    {
        var request = AutoCommitWith(new Query("RETURN 1"));

        request.Statement.Should().Be("RETURN 1");
        request.IncludeCounters.Should().BeTrue();
    }

    [Fact]
    public void CarriesTheBeginRequestFields()
    {
        var request = AutoCommitWith(new Query("RETURN 1"));

        request.Bookmarks.Should().Equal("bm-1");
        request.ImpersonatedUser.Should().Be("banana_bob");
        request.AccessMode.Should().Be("Read");
    }

    [Fact]
    public void CarriesTheParameters()
    {
        var parameters = new Dictionary<string, object> { ["p"] = 1 };

        var request = AutoCommitWith(new Query("RETURN $p", parameters));

        request.Parameters!.ToDictionary(pair => pair.Key, pair => pair.Value).Should().BeEquivalentTo(parameters);
    }

    [Fact]
    public void OmitsTheParameters_WhenThereAreNone()
    {
        var request = AutoCommitWith(new Query("RETURN 1"));

        request.Parameters.Should().BeNull();
    }

    [Fact]
    public void CountsParameterAndMetadataValuesForTheMediaVersion()
    {
        var query = new Query("RETURN $p", new Dictionary<string, object> { ["p"] = 1 });
        var metadata = new Dictionary<string, object> { ["app"] = "tests" };

        var request = AutoCommitWith(query, new TransactionConfig(metadata));

        request.GetParameterValues().Should().BeEquivalentTo(new object[] { 1, "tests" });
    }
}
