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

using FluentAssertions;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiLegacyIdReaderTests
{
    private readonly QueryApiLegacyIdReader _subject = new();

    [Theory]
    [InlineData("4:c9b5ea5e-1c1f-4c58-9d4c-1b3a9ae46d0e:0", 0)]
    [InlineData("4:c9b5ea5e-1c1f-4c58-9d4c-1b3a9ae46d0e:123456789012", 123456789012)]
    [InlineData("5:db:42", 42)]
    public void ReadLegacyId_TakesTheThirdSegmentOfTheElementId(string elementId, long expected)
    {
        var id = _subject.ReadLegacyId(elementId);

        id.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("node0")]
    [InlineData("4:db")]
    [InlineData("4:db:abc")]
    [InlineData("4:db:1:2")]
    [InlineData("4:db:")]
    public void ReadLegacyId_ThrowsProtocolException_WhenTheElementIdHasNoNumericThirdSegment(string elementId)
    {
        var read = () => _subject.ReadLegacyId(elementId);

        read.Should().Throw<ProtocolException>();
    }
}
