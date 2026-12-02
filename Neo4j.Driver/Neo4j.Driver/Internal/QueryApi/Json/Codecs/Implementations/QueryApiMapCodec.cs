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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiMapCodec : IQueryApiContainerCodec
{
    private readonly IQueryApiValueFormat _valueFormat;

    public QueryApiMapCodec(IQueryApiValueFormat valueFormat)
    {
        _valueFormat = valueFormat;
    }

    public IEnumerable<object?> GetChildValues(object value)
    {
        return Entries(value).Select(entry => entry.Value);
    }

    public bool CanRead(string typeName)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        return typeName == "Map";
    }

    public object? Read(JsonElement element, IJsonValueDecoder recurse)
    {
        ArgumentNullException.ThrowIfNull(recurse);
        var result = new Dictionary<string, object?>();
        foreach (var prop in element.GetProperty("_value").EnumerateObject())
            result[prop.Name] = recurse.Decode(prop.Value);
        return result;
    }

    public bool CanWrite(object? value) => value is IDictionary or IDictionary<string, object?>;

    public JsonNode? Write(object? value, IJsonValueEncoder recurse)
    {
        if (value is not (IDictionary or IDictionary<string, object?>))
        {
            throw new ArgumentException("Value must be a dictionary.", nameof(value));
        }

        ArgumentNullException.ThrowIfNull(recurse);

        var obj = new JsonObject();
        foreach (var (key, val) in Entries(value))
        {
            obj[KeyAsString(key)] = recurse.Encode(val);
        }

        return _valueFormat.CreateTypedEnvelope("Map", obj);
    }

    private static IEnumerable<(object Key, object? Value)> Entries(object value)
    {
        if (value is IDictionary dictionary)
        {
            var entries = dictionary.GetEnumerator();
            while (entries.MoveNext())
            {
                yield return (entries.Key, entries.Value);
            }
        }
        else
        {
            foreach (var (key, val) in (IDictionary<string, object?>)value)
            {
                yield return (key, val);
            }
        }
    }

    private static string KeyAsString(object key)
    {
        return key as string ?? throw new ProtocolException(
            $"Map keys must be strings, but found a key of type {key.GetType().FullName}.");
    }
}
