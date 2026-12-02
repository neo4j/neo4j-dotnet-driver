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

using System.Text.Json;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;
using static Neo4j.Driver.Tests.Internal.QueryApi.QueryApiCodecAssert;

#pragma warning disable CS0618 // IRelationship.Id/StartNodeId/EndNodeId are obsolete

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiRelationshipCodecTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiRelationshipCodec>();
    private readonly QueryApiRelationshipCodec _subject;

    public QueryApiRelationshipCodecTests()
    {
        _subject = _autoMocker.CreateInstance<QueryApiRelationshipCodec>();
    }

    [Fact]
    public void CanRead_CorrectTypes() => CanRead(_subject, "Relationship");

    [Fact]
    public void CanWrite_FalseForAllTypes() => CanWrite(_subject);

    [Fact]
    public void Write_Throws()
    {
        _subject
            .Invoking(s => s.Write(null, Mock.Of<IJsonValueEncoder>()))
            .Should()
            .Throw<System.NotSupportedException>();
    }

    [Fact]
    public void Read_EmptyRelationship_HasIdsTypeAndNoProperties()
    {
        using var doc = JsonDocument.Parse(
            """
            {
                "$type": "Relationship",
                "_value": {
                    "_element_id": "rel0",
                    "_start_node_element_id": "start0",
                    "_end_node_element_id": "end0",
                    "_type": "KNOWS",
                    "_properties": {}
                }
            }
            """);

        var relationship = (IRelationship)_subject.Read(doc.RootElement, Mock.Of<IJsonValueDecoder>())!;

        relationship.ElementId.Should().Be("rel0");
        relationship.StartNodeElementId.Should().Be("start0");
        relationship.EndNodeElementId.Should().Be("end0");
        relationship.Type.Should().Be("KNOWS");
        relationship.Properties.Should().BeEmpty();
    }

    [Fact]
    public void Read_TypeAndProperties_DecodesEachPropertyValue()
    {
        using var doc = JsonDocument.Parse(
            """
            {
                "$type": "Relationship",
                "_value": {
                    "_element_id": "🔗",
                    "_start_node_element_id": "🅰",
                    "_end_node_element_id": "🅱",
                    "_type": "SINCE",
                    "_properties": {
                        "since": { "$type": "Integer", "_value": "999" },
                        "active": { "$type": "Boolean", "_value": "!active!" }
                    }
                }
            }
            """);

        var props = doc.RootElement.GetProperty("_value").GetProperty("_properties");
        var sinceElement = props.GetProperty("since");
        var activeElement = props.GetProperty("active");

        var decoder = new Mock<IJsonValueDecoder>();
        decoder.Setup(d => d.Decode(It.Is<JsonElement>(e => e.GetRawText() == sinceElement.GetRawText())))
            .Returns(2020L);

        decoder.Setup(d => d.Decode(It.Is<JsonElement>(e => e.GetRawText() == activeElement.GetRawText())))
            .Returns(true);

        var relationship = (IRelationship)_subject.Read(doc.RootElement, decoder.Object)!;

        relationship.ElementId.Should().Be("🔗");
        relationship.StartNodeElementId.Should().Be("🅰");
        relationship.EndNodeElementId.Should().Be("🅱");
        relationship.Type.Should().Be("SINCE");
        relationship.Properties.Should().HaveCount(2);
        relationship.Properties["since"].Should().Be(2020L);
        relationship.Properties["active"].Should().Be(true);
    }

    private const string RelationshipJson =
        """
        {"$type":"Relationship","_value":{"_element_id":"5:db:1","_start_node_element_id":"4:db:2",
        "_end_node_element_id":"4:db:3","_type":"KNOWS","_properties":{}}}
        """;

    [Fact]
    public void Read_LegacyIds_ComeFromTheLegacyIdReader()
    {
        var reader = _autoMocker.GetMock<IQueryApiLegacyIdReader>();
        reader.Setup(x => x.ReadLegacyId("5:db:1")).Returns(101);
        reader.Setup(x => x.ReadLegacyId("4:db:2")).Returns(102);
        reader.Setup(x => x.ReadLegacyId("4:db:3")).Returns(103);
        using var doc = JsonDocument.Parse(RelationshipJson);
        var relationship = (IRelationship)_subject.Read(doc.RootElement, Mock.Of<IJsonValueDecoder>())!;

        var ids = (relationship.Id, relationship.StartNodeId, relationship.EndNodeId);

        ids.Should().Be((101L, 102L, 103L));
    }

    [Fact]
    public void Read_WhenTheLegacyIdsCannotBeRead_StillDecodes_AndOnlyReadingAnIdThrows()
    {
        _autoMocker.GetMock<IQueryApiLegacyIdReader>()
            .Setup(x => x.ReadLegacyId(It.IsAny<string>()))
            .Throws(new ProtocolException("no legacy id"));
        using var doc = JsonDocument.Parse(RelationshipJson);

        var relationship = (IRelationship)_subject.Read(doc.RootElement, Mock.Of<IJsonValueDecoder>())!;
        var readId = () => relationship.Id;
        var readStart = () => relationship.StartNodeId;
        var readEnd = () => relationship.EndNodeId;

        relationship.ElementId.Should().Be("5:db:1");
        readId.Should().Throw<ProtocolException>();
        readStart.Should().Throw<ProtocolException>();
        readEnd.Should().Throw<ProtocolException>();
    }
}
