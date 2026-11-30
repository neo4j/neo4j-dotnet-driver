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
using System.Threading;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiHttpClientFactory : IQueryApiHttpClientFactory
{
    private readonly Config _config;
    private readonly IQueryApiHttpSecurity _security;

    public QueryApiHttpClientFactory(Config config, IQueryApiHttpSecurity security)
    {
        _config = config;
        _security = security;
    }

    public SocketsHttpHandler CreateHandler()
    {
        var handler = new SocketsHttpHandler
        {
            ConnectTimeout = _config.ConnectionTimeout,
            MaxConnectionsPerServer =
                _config.MaxConnectionPoolSize == Config.Infinite ? int.MaxValue : _config.MaxConnectionPoolSize,
            PooledConnectionIdleTimeout = _config.ConnectionIdleTimeout,
            PooledConnectionLifetime = _config.MaxConnectionLifetime
        };

        _security.Apply(handler);
        return handler;
    }

    public HttpClient CreateClient()
    {
        var client = new HttpClient(CreateHandler()) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Config.DefaultUserAgent);
        return client;
    }
}
