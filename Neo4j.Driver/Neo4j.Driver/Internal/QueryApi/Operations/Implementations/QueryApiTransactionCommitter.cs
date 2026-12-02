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

internal class QueryApiTransactionCommitter : ITransactionCommitter
{
    private readonly ISessionBookmarks _sessionBookmarks;
    private readonly IQueryApiClient _client;
    private readonly ILogger _logger;
    private readonly IQueryApiUrlBuilder _urlBuilder;
    private readonly IQueryApiRequestBuilder _requestBuilder;
    private readonly IQueryApiTransactionContextTracker _txContextTracker;

    public QueryApiTransactionCommitter(
        IQueryApiRequestBuilder requestBuilder,
        IQueryApiClient client,
        IQueryApiTransactionContextTracker txContextTracker,
        ISessionBookmarks sessionBookmarks,
        IQueryApiUrlBuilder urlBuilder,
        ILogger logger)
    {
        _requestBuilder = requestBuilder;
        _client = client;
        _txContextTracker = txContextTracker;
        _sessionBookmarks = sessionBookmarks;
        _urlBuilder = urlBuilder;
        _logger = logger;
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        var txId = _txContextTracker.GetContext().TxId;
        _logger.LogDebug("Committing transaction {txId}", txId);
        using var request = await _requestBuilder
            .PostAsync(_urlBuilder.CommitPath(txId), null, cancellationToken)
            .ConfigureAwait(false);

        var result = await _client.ExecuteAsync<ResponseBody>(request, cancellationToken).ConfigureAwait(false);

        var bookmarks = result.Body.Bookmarks ?? [];
        await _sessionBookmarks.UpdateBookmarksAsync(bookmarks, cancellationToken).ConfigureAwait(false);

        var len = bookmarks.Length;
        _logger.LogDebug("Committed transaction" + (len == 0 ? "" : $" and got {len} bookmarks"));
    }

    internal record ResponseBody : QueryApiResponse
    {
        public string[]? Bookmarks { get; init; }
    }
}
