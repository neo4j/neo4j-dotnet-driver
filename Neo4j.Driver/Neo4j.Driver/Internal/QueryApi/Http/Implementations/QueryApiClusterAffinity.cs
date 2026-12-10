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

using System.Net.Http;
using System.Net.Http.Headers;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiClusterAffinity : IQueryApiClusterAffinity
{
    private const string HeaderName = "neo4j-cluster-affinity";

    private readonly IQueryApiTransactionContextTracker _contextTracker;

    public QueryApiClusterAffinity(IQueryApiTransactionContextTracker contextTracker)
    {
        _contextTracker = contextTracker;
    }

    public string? Read(HttpResponseHeaders headers)
    {
        return headers.TryGetValues(HeaderName, out var values)
            ? string.Join(",", values)
            : null;
    }

    public void Apply(HttpRequestMessage request)
    {
        if (_contextTracker.TryGetContext(out var context) && context.ClusterAffinity is { } affinity)
        {
            request.Headers.TryAddWithoutValidation(HeaderName, affinity);
        }
    }
}
