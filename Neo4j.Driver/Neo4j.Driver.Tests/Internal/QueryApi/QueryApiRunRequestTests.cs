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

public class QueryApiRunRequestTests
{
    [Fact]
    public void CarriesTheStatementAndAsksForCounters()
    {
        var request = new QueryApiRunRequest(new Query("RETURN 1"));

        request.Statement.Should().Be("RETURN 1");
        request.IncludeCounters.Should().BeTrue();
        request.Parameters.Should().BeNull();
    }

    [Fact]
    public void CarriesTheParametersAndCountsThemForTheMediaVersion()
    {
        var parameters = new Dictionary<string, object> { ["p"] = 1 };

        var request = new QueryApiRunRequest(new Query("RETURN $p", parameters));

        request.Parameters!.ToDictionary(pair => pair.Key, pair => pair.Value).Should().BeEquivalentTo(parameters);
        request.GetParameterValues().Should().BeEquivalentTo(new object[] { 1 });
    }
}
