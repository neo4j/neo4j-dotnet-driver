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
using System.Linq;
using System.Threading.Tasks;
using Neo4j.Driver.Internal.Routing;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiProtocolAdapter : IQueryApiProtocolAdapter
{
    private static readonly string[] CredentialRejectionCodes =
    [
        "Neo.ClientError.Security.CredentialsExpired",
        "Neo.ClientError.Security.Forbidden",
        "Neo.ClientError.Security.TokenExpired",
        "Neo.ClientError.Security.Unauthorized"
    ];

    private readonly IConnectivityVerifier _connectivityVerifier;
    private readonly ISessionFactory _sessionFactory;

    public QueryApiProtocolAdapter(
        IConnectivityVerifier connectivityVerifier,
        ISessionFactory sessionFactory)
    {
        _connectivityVerifier = connectivityVerifier ??
            throw new ArgumentNullException(nameof(connectivityVerifier));

        _sessionFactory = sessionFactory ??
            throw new ArgumentNullException(nameof(sessionFactory));
    }

    public IInternalAsyncSession CreateSession(SessionConfig config, bool reactive, bool telemetryEnabled)
    {
        return reactive 
            ? throw new NotSupportedException("Reactive sessions are not supported by the Query API.") 
            : _sessionFactory.CreateSession(config, telemetryEnabled);
    }

    public Task<bool> SupportsMultiDbAsync()
    {
        return Task.FromResult(true);
    }
    
    public Task<bool> SupportsReAuthAsync()
    {
        return Task.FromResult(true);
    }

    public IRoutingTable GetRoutingTable(string database)
    {
        return new RoutingTable(database, []);
    }

    public Task<IRoutingTable> ForceRoutingTableUpdateAsync(string database, Bookmarks bookmarks)
    {
        return Task.FromResult<IRoutingTable>(new RoutingTable(database, []));
    }

    public async Task<IServerInfo> VerifyConnectivityAndGetInfoAsync()
    {
        var serverInfo = await _connectivityVerifier.VerifyAsync().ConfigureAwait(false);
        await PingAsync(SessionConfig.Builder.WithDatabase("system").Build()).ConfigureAwait(false);
        return serverInfo;
    }

    public async Task<bool> VerifyAuthenticationAsync(IAuthToken authToken)
    {
        var config = SessionConfig.Builder.WithAuthToken(authToken).WithDatabase("system").Build();
        try
        {
            await PingAsync(config).ConfigureAwait(false);
            return true;
        }
        catch (Neo4jException exception) when (CredentialRejectionCodes.Contains(exception.Code))
        {
            return false;
        }
    }

    private async Task PingAsync(SessionConfig config)
    {
        var session = _sessionFactory.CreateSession(config, false);
        await using (session.ConfigureAwait(false))
        {
            var cursor = await session.RunAsync("CALL db.ping()").ConfigureAwait(false);
            await cursor.ConsumeAsync().ConfigureAwait(false);
        }
    }
}
