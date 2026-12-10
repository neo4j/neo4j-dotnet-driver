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
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Moq.AutoMock;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiParameterDictionaryConverterTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiParameterDictionaryConverter>();

    private void StubEncoding(object value, JsonNode? encoded)
    {
        _autoMocker.GetMock<IJsonValueEncoder>().Setup(x => x.Encode(value)).Returns(encoded);
    }

    private string Write(IDictionary<string, object> parameters)
    {
        var converter = _autoMocker.CreateInstance<QueryApiParameterDictionaryConverter>();
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            converter.Write(writer, new QueryApiParameterDictionary(parameters), new JsonSerializerOptions());
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public void Write_WritesEachParameterAsItsEncodedValue()
    {
        var first = new object();
        var second = new object();
        StubEncoding(first, new JsonObject { ["$type"] = "Integer", ["_value"] = "1" });
        StubEncoding(second, JsonValue.Create("text"));

        var json = Write(new Dictionary<string, object> { ["a"] = first, ["b"] = second });

        json.Should().Be("""{"a":{"$type":"Integer","_value":"1"},"b":"text"}""");
    }

    [Fact]
    public void Write_WritesNullWhenTheEncoderReturnsNull()
    {
        var value = new object();
        StubEncoding(value, null);

        var json = Write(new Dictionary<string, object> { ["a"] = value });

        json.Should().Be("""{"a":null}""");
    }
}
