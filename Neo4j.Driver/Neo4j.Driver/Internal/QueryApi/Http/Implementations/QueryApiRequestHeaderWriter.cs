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
using System.Net.Http;
using System.Net.Http.Headers;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiRequestHeaderWriter : IQueryApiRequestHeaderWriter
{
    public void ApplyMediaType(HttpRequestMessage request, QueryApiMediaVersion version)
    {
        var mediaType = ToMediaType(version);

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(ToMediaType(QueryApiMediaVersion.V1_1)));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(ToMediaType(QueryApiMediaVersion.V1_0), 0.95));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json", 0.9));

        request.Content?.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
    }

    private static string ToMediaType(QueryApiMediaVersion version)
    {
        return version switch
        {
            QueryApiMediaVersion.V1_0 => "application/vnd.neo4j.query",
            QueryApiMediaVersion.V1_1 => "application/vnd.neo4j.query.v1.1",
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, null)
        };
    }
}
