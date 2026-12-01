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

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiLocalTimeCodec : IQueryApiTypeCodec
{
    private readonly IQueryApiTemporalFormat _temporalFormat;
    private readonly IQueryApiValueFormat _valueFormat;

    public QueryApiLocalTimeCodec(IQueryApiTemporalFormat temporalFormat, IQueryApiValueFormat valueFormat)
    {
        _temporalFormat = temporalFormat;
        _valueFormat = valueFormat;
    }

    public bool CanRead(string typeName)
    {
        return typeName == "LocalTime";
    }

    public object? Read(JsonElement element, IJsonValueDecoder recurse)
    {
        var value = element.GetProperty("_value").GetString()
            ?? throw new ProtocolException("LocalTime value was null.");

        return _temporalFormat.ParseLocalTime(value)
            ?? throw new ProtocolException($"LocalTime value '{value}' is not a valid ISO-8601 time.");
    }

    public bool CanWrite(object? value)
    {
        return value is LocalTime;
    }

    public JsonNode? Write(object? value, IJsonValueEncoder recurse)
    {
        var text = _temporalFormat.FormatLocalTime((LocalTime)value!);
        return _valueFormat.CreateTypedEnvelope("LocalTime", JsonValue.Create(text));
    }
}
