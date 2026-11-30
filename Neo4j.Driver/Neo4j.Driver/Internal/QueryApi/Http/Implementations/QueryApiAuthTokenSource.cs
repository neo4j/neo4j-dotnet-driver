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

using System.Threading;
using System.Threading.Tasks;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiAuthTokenSource : IQueryApiAuthTokenSource
{
    private readonly IQueryApiTransactionContextTracker _contextTracker;
    private readonly ISessionContext _sessionContext;

    public QueryApiAuthTokenSource(ISessionContext sessionContext, IQueryApiTransactionContextTracker contextTracker)
    {
        _sessionContext = sessionContext;
        _contextTracker = contextTracker;
    }

    public ValueTask<IAuthToken> GetAuthTokenAsync(CancellationToken cancellationToken = default)
    {
        return _contextTracker.TryGetContext(out var context)
            ? ValueTask.FromResult(context.AuthToken)
            : _sessionContext.GetAuthTokenAsync(cancellationToken);
    }
}
