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
using System.Text.Json.Nodes;
using FluentAssertions;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiValueFormatTests
{
    private readonly QueryApiValueFormat _subject = new();

    [Fact]
    public void CreateTypedEnvelope_WrapsTheValueUnderTypeAndValue()
    {
        var envelope = _subject.CreateTypedEnvelope("String", JsonValue.Create("hi"));

        envelope.ToJsonString().Should().Be("""{"$type":"String","_value":"hi"}""");
    }

    [Fact]
    public void CreateTypedEnvelope_AllowsANullValue()
    {
        var envelope = _subject.CreateTypedEnvelope("Null", null);

        envelope.ToJsonString().Should().Be("""{"$type":"Null","_value":null}""");
    }

    [Theory]
    [InlineData(0.0, "0")]
    [InlineData(3.5, "3.5")]
    [InlineData(-34.25, "-34.25")]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.PositiveInfinity, "Infinity")]
    [InlineData(double.NegativeInfinity, "-Infinity")]
    public void FormatFloat_ProducesTheWireText(double value, string expected)
    {
        var text = _subject.FormatFloat(value);

        text.Should().Be(expected);
    }

    [Fact]
    public void FormatFloat_KeepsTheSignOfNegativeZero()
    {
        var text = _subject.FormatFloat(-0.0);

        text.Should().Be("-0");
    }

    [Theory]
    [InlineData("0", 0.0)]
    [InlineData("3.5", 3.5)]
    [InlineData("-34.25", -34.25)]
    [InlineData("NaN", double.NaN)]
    [InlineData("Infinity", double.PositiveInfinity)]
    [InlineData("-Infinity", double.NegativeInfinity)]
    public void ParseFloat_ReadsTheWireText(string text, double expected)
    {
        var value = _subject.ParseFloat(text);

        value.Should().Be(expected);
    }

    [Theory]
    [InlineData(1.7976931348623157E+308)]
    [InlineData(double.Epsilon)]
    [InlineData(9007199254740991.0)]
    [InlineData(-(2 + 1 + 2e-51))]
    [InlineData(0.1)]
    public void FormatFloat_ThenParseFloat_RoundTripsExactly(double value)
    {
        var parsed = _subject.ParseFloat(_subject.FormatFloat(value));

        parsed.Should().Be(value);
    }

    [Fact]
    public void ParseFloat_ThrowsFormatException_ForTextThatIsNotANumber()
    {
        var parse = () => _subject.ParseFloat("abc");

        parse.Should().Throw<FormatException>();
    }
}
