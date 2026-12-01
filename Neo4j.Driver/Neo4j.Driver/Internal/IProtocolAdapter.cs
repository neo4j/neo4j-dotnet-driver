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

using System;
using System.Threading.Tasks;
using Neo4j.Driver.Internal.Routing;

namespace Neo4j.Driver.Internal;

/// <summary>
/// Abstraction over a Neo4j server (or cluster). Handles server-level concerns
/// (capabilities, connectivity, routing) and acts as a session factory.
/// The existing Bolt stack sits behind this interface unchanged.
/// </summary>
internal interface IProtocolAdapter : IAsyncDisposable
{
    IInternalAsyncSession CreateSession(
        SessionConfig config,
        bool reactive,
        bool telemetryEnabled);

    Task<bool> SupportsMultiDbAsync();
    Task<bool> SupportsReAuthAsync();
    Task<IServerInfo> VerifyConnectivityAndGetInfoAsync();
    Task<bool> VerifyAuthenticationAsync(IAuthToken authToken);
    IRoutingTable GetRoutingTable(string database);
    Task<IRoutingTable> ForceRoutingTableUpdateAsync(string database, Bookmarks bookmarks);
}
