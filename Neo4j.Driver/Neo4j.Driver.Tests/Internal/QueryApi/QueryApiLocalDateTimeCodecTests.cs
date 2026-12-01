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
using System.Text.Json.Nodes;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;
using static Neo4j.Driver.Tests.Internal.QueryApi.QueryApiCodecAssert;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiLocalDateTimeCodecTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiLocalDateTimeCodec>();

    private QueryApiLocalDateTimeCodec Subject() => _autoMocker.CreateInstance<QueryApiLocalDateTimeCodec>();

    [Fact]
    public void Write_WrapsWhatTheTemporalFormatProduces_InATypedEnvelope()
    {
        var value = new LocalDateTime(2024, 2, 29, 13, 45, 30, 0);
        _autoMocker.GetMock<IQueryApiTemporalFormat>().Setup(x => x.FormatLocalDateTime(value)).Returns("formatted");
        var envelope = new JsonObject();
        _autoMocker.GetMock<IQueryApiValueFormat>()
            .Setup(x => x.CreateTypedEnvelope("LocalDateTime", It.Is<JsonNode?>(n => n!.GetValue<string>() == "formatted")))
            .Returns(envelope);

        var result = Subject().Write(value, Mock.Of<IJsonValueEncoder>());

        result.Should().BeSameAs(envelope);
    }

    [Fact]
    public void Read_ReturnsWhatTheTemporalFormatParses()
    {
        var parsed = new LocalDateTime(2024, 2, 29, 13, 45, 30, 0);
        _autoMocker.GetMock<IQueryApiTemporalFormat>().Setup(x => x.ParseLocalDateTime("wire")).Returns(parsed);
        using var document = JsonDocument.Parse("""{"$type":"LocalDateTime","_value":"wire"}""");

        var result = Subject().Read(document.RootElement, Mock.Of<IJsonValueDecoder>());

        result.Should().BeSameAs(parsed);
    }

    [Fact]
    public void Read_Throws_WhenTheTemporalFormatCannotParseTheValue()
    {
        using var document = JsonDocument.Parse("""{"$type":"LocalDateTime","_value":"wire"}""");

        var read = () => Subject().Read(document.RootElement, Mock.Of<IJsonValueDecoder>());

        read.Should().Throw<ProtocolException>().Which.Message.Should().Contain("wire");
    }

    [Fact]
    public void CanRead_CorrectTypes() => CanRead(Subject(), "LocalDateTime");

    [Fact]
    public void CanWrite_TrueForLocalDateTime() =>
        Subject().CanWrite(new LocalDateTime(2024, 1, 1, 0, 0, 0, 0)).Should().BeTrue();

    [Fact]
    public void CanWrite_FalseForOtherTypes() => CanWrite(Subject());
}
