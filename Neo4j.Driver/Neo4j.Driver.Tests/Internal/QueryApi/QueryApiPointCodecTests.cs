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

using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;
using static Neo4j.Driver.Tests.Internal.QueryApi.QueryApiCodecAssert;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiPointCodecTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiPointCodec>();

    public QueryApiPointCodecTests()
    {
        var format = _autoMocker.StubEnvelopes();
        format.Setup(x => x.FormatFloat(It.IsAny<double>()))
            .Returns((double value) => $"f({value.ToString(CultureInfo.InvariantCulture)})");
        format.Setup(x => x.ParseFloat(It.IsAny<string>()))
            .Returns((string text) => double.Parse(text.Replace("f(", "").Replace(")", ""), CultureInfo.InvariantCulture));
    }

    private QueryApiPointCodec Subject() => _autoMocker.CreateInstance<QueryApiPointCodec>();

    [Fact]
    public void Write_FormatsEachCoordinateThroughTheValueFormat()
    {
        var result = Subject().Write(new Point(4979, 1.5, 2.5, 3.5), Mock.Of<IJsonValueEncoder>())!;

        result["$type"]!.GetValue<string>().Should().Be("Point");
        result["_value"]!.GetValue<string>().Should().Be("SRID=4979;POINT Z (f(1.5) f(2.5) f(3.5))");
    }

    [Fact]
    public void Write_TwoDimensionalPoint_HasNoZ()
    {
        var result = Subject().Write(new Point(7203, 1.5, -2.5), Mock.Of<IJsonValueEncoder>())!;

        result["_value"]!.GetValue<string>().Should().Be("SRID=7203;POINT (f(1.5) f(-2.5))");
    }

    [Fact]
    public void Read_ParsesEachCoordinateThroughTheValueFormat()
    {
        _autoMocker.GetMock<IQueryApiValueFormat>().Setup(x => x.ParseFloat("1")).Returns(100.0);
        _autoMocker.GetMock<IQueryApiValueFormat>().Setup(x => x.ParseFloat("2")).Returns(200.0);
        _autoMocker.GetMock<IQueryApiValueFormat>().Setup(x => x.ParseFloat("3")).Returns(300.0);

        var point = Read("SRID=9157;POINT Z (1 2 3)");

        point.Should().Be(new Point(9157, 100.0, 200.0, 300.0));
    }

    public static IEnumerable<object[]> ShapeCases() =>
    [
        ["SRID=7203;POINT(1 2)", new Point(7203, 1.0, 2.0)],
        ["SRID=4326;  POINT   (  1.5   -2.5  )", new Point(4326, 1.5, -2.5)],
        ["SRID=9157;POINT Z (1 2 3)", new Point(9157, 1.0, 2.0, 3.0)],
        ["SRID=9157;POINT Z (-Infinity Infinity NaN)", new Point(9157, -1.0, 1.0, 0.0)]
    ];

    [Theory]
    [MemberData(nameof(ShapeCases))]
    public void Read_AcceptsLenientWktShapes(string wireValue, Point expected)
    {
        var parse = _autoMocker.GetMock<IQueryApiValueFormat>();
        parse.Setup(x => x.ParseFloat(It.IsAny<string>()))
            .Returns((string text) => text switch { "-Infinity" => -1.0, "Infinity" => 1.0, "NaN" => 0.0, _ => double.Parse(text, CultureInfo.InvariantCulture) });

        Read(wireValue).Should().Be(expected);
    }

    [Fact]
    public void Read_Throws_ForTextThatIsNotAWktPoint()
    {
        var read = () => Read("POINT (1 2)");

        read.Should().Throw<ProtocolException>();
    }

    private object? Read(string wireValue)
    {
        using var document = JsonDocument.Parse($$"""{"$type":"Point","_value":"{{wireValue}}"}""");
        return Subject().Read(document.RootElement, Mock.Of<IJsonValueDecoder>());
    }

    [Fact]
    public void CanRead_CorrectTypes()
    {
        CanRead(Subject(), "Point");
    }

    [Fact]
    public void CanWrite_TrueForPoint()
    {
        Subject().CanWrite(new Point(7203, 0.0, 0.0)).Should().BeTrue();
    }

    [Fact]
    public void CanWrite_FalseForOtherTypes()
    {
        CanWrite(Subject());
    }
}
