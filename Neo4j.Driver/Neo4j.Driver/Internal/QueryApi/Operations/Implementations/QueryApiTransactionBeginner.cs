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
using System.Threading;
using System.Threading.Tasks;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiTransactionBeginner : ITransactionBeginner
{
    private readonly IQueryApiClusterAffinity _clusterAffinity;
    private readonly ISessionBookmarks _sessionBookmarks;
    private readonly IQueryApiClient _client;
    private readonly IQueryApiTransactionContextTracker _contextTracker;
    private readonly ILogger _logger;
    private readonly IQueryApiUrlBuilder _urlBuilder;
    private readonly IQueryApiRequestBuilder _requestBuilder;
    private readonly ISessionContext _sessionContext;

    public QueryApiTransactionBeginner(
        IQueryApiRequestBuilder requestBuilder,
        IQueryApiClient client,
        IQueryApiClusterAffinity clusterAffinity,
        ISessionContext sessionContext,
        IQueryApiUrlBuilder urlBuilder,
        ISessionBookmarks sessionBookmarks,
        IQueryApiTransactionContextTracker contextTracker,
        ILogger logger)
    {
        _requestBuilder = requestBuilder;
        _client = client;
        _clusterAffinity = clusterAffinity;
        _sessionContext = sessionContext;
        _urlBuilder = urlBuilder;
        _sessionBookmarks = sessionBookmarks;
        _contextTracker = contextTracker;
        _logger = logger;
    }

    public async Task BeginAsync(TransactionOptions options, CancellationToken cancellationToken = default)
    {
        var bookmarks = await _sessionBookmarks.GetBookmarksToSendAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogDebug("Beginning transaction with {bookmarkCount} bookmark(s)", bookmarks.Length);

        var requestBody = new QueryApiBeginRequest(
            bookmarks,
            _sessionContext.ImpersonatedUser,
            options.AccessMode,
            options.TransactionConfig);
        using var request = await _requestBuilder.PostAsync(_urlBuilder.BeginPath(), requestBody, cancellationToken).ConfigureAwait(false);
        var result = await _client.ExecuteAsync<QueryApiBeginResponse>(request, cancellationToken).ConfigureAwait(false);

        if (result.Body.Transaction?.Id is not {} txId)
        {
            throw new InvalidOperationException("Server did not return a transaction ID.");
        }

        var context = new QueryApiTransactionContext(txId, _clusterAffinity.Read(result.ResponseHeaders), request.AuthToken);
        _contextTracker.Set(context);
        _logger.LogDebug("Transaction begun");
    }
}
