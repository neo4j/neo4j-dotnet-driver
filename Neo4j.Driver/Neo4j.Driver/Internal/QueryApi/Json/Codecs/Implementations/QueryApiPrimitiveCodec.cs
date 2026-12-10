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
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiPrimitiveCodec : IQueryApiTypeCodec
{
    private static readonly HashSet<string> ReadableTypes =
        ["Null", "Boolean", "Integer", "Float", "String", "Base64", "Unsupported"];

    private readonly IBase64Codec _base64Codec;
    private readonly IQueryApiValueFormat _valueFormat;

    public QueryApiPrimitiveCodec(IBase64Codec base64Codec, IQueryApiValueFormat valueFormat)
    {
        _base64Codec = base64Codec;
        _valueFormat = valueFormat;
    }

    public bool CanRead(string typeName) => ReadableTypes.Contains(typeName);

    public object? Read(JsonElement element, IJsonValueDecoder recurse)
    {
        var typeName = element.GetProperty("$type").GetString()!;
        var value = element.GetProperty("_value");

        return typeName switch
        {
            "Null" => null,
            "Boolean" => value.GetBoolean(),
            "Integer" => long.Parse(value.GetString()!, CultureInfo.InvariantCulture),
            "Float" => _valueFormat.ParseFloat(value.GetString()!),
            "String" => value.GetString(),
            "Base64" => _base64Codec.Decode(value.GetString()!),
            "Unsupported" => new UnsupportedType("Unsupported", 0, 0, value.GetString()!),
            _ => throw new NotSupportedException($"Unsupported Neo4j type: {typeName}")
        };
    }

    public bool CanWrite(object? value)
    {
        return value is
            null
            or bool
            or double or float
            or long or int or short or sbyte or byte
            or decimal
            or char
            or string
            or byte[];
    }

    public JsonNode? Write(object? value, IJsonValueEncoder recurse)
    {
        return value switch
        {
            null => _valueFormat.CreateTypedEnvelope("Null", null),
            bool b => _valueFormat.CreateTypedEnvelope("Boolean", JsonValue.Create(b)),
            double d => _valueFormat.CreateTypedEnvelope("Float", JsonValue.Create(_valueFormat.FormatFloat(d))),
            float f => _valueFormat.CreateTypedEnvelope("Float", JsonValue.Create(_valueFormat.FormatFloat(f))),
            decimal m => _valueFormat.CreateTypedEnvelope("Float", JsonValue.Create(_valueFormat.FormatFloat(Convert.ToDouble(m)))),
            long or int or short or sbyte or byte => _valueFormat.CreateTypedEnvelope("Integer", JsonValue.Create(FormatInteger(value))),
            char c => _valueFormat.CreateTypedEnvelope("String", JsonValue.Create(c.ToString())),
            string s => _valueFormat.CreateTypedEnvelope("String", JsonValue.Create(s)),
            byte[] bytes => _valueFormat.CreateTypedEnvelope("Base64", JsonValue.Create(_base64Codec.Encode(bytes))),
            _ => throw new InvalidOperationException($"Unsupported type: {value.GetType().Name}")
        };
    }

    private static string FormatInteger(object value)
    {
        return Convert.ToInt64(value).ToString(CultureInfo.InvariantCulture);
    }
}
