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

using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Neo4j.Driver.Internal.QueryApi;

internal class AutoCommitRunner : IAutoCommitRunner
{
    private readonly ISessionBookmarks _sessionBookmarks;
    private readonly IQueryApiClient _client;
    private readonly IQueryApiResultCursorBuilder _cursorBuilder;
    private readonly ILogger _logger;
    private readonly IQueryApiRequestBuilder _requestBuilder;
    private readonly ISessionContext _sessionContext;

    public AutoCommitRunner(
        IQueryApiRequestBuilder requestBuilder,
        IQueryApiClient client,
        IQueryApiResultCursorBuilder cursorBuilder,
        ISessionContext sessionContext,
        ISessionBookmarks sessionBookmarks,
        ILogger logger)
    {
        _requestBuilder = requestBuilder;
        _client = client;
        _cursorBuilder = cursorBuilder;
        _sessionContext = sessionContext;
        _sessionBookmarks = sessionBookmarks;
        _logger = logger;
    }

    public async Task<IResultCursor> RunAsync(
        Query query,
        TransactionConfig config,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Auto-commit: {query}", query.Text);

        var bookmarks = await _sessionBookmarks.GetBookmarksToSendAsync(cancellationToken).ConfigureAwait(false);
        using var request = await BuildRequestAsync(query, config, bookmarks, cancellationToken).ConfigureAwait(false);
        var result = await _client.ExecuteQueryAsync(request, cancellationToken).ConfigureAwait(false);

        var body = result.Body;
        if (result.Failure is null)
        {
            await _sessionBookmarks.UpdateBookmarksAsync(body.Bookmarks ?? [], cancellationToken).ConfigureAwait(false);
        }

        _logger.LogDebug(
            "Auto-commit complete: {fieldCount} field(s), {rowCount} row(s)",
            body.Data?.Fields?.Length ?? 0,
            body.Data?.Values?.Length ?? 0);

        var pendingError = result.Failure is null ? null : new ResponsePipelineError(result.Failure);
        return _cursorBuilder.Build(body, pendingError, query);
    }

    private async Task<HttpRequestMessage> BuildRequestAsync(
        Query query,
        TransactionConfig config,
        IReadOnlyList<string> bookmarks,
        CancellationToken cancellationToken)
    {
        var transactionConfig = new QueryApiTransactionConfig(config);
        var body = new RequestBody
        {
            Statement = query.Text,
            Parameters = query.Parameters.Count > 0 ? new QueryApiParameterDictionary(query.Parameters) : null,
            Bookmarks = bookmarks.Count > 0 ? [.. bookmarks] : null,
            ImpersonatedUser = _sessionContext.ImpersonatedUser,
            AccessMode = _sessionContext.AccessMode == AccessMode.Read ? "Read" : "Write",
            TxMetadata = transactionConfig.TxMetadata,
            MaxExecutionTime = transactionConfig.MaxExecutionTime
        };

        var request = await _requestBuilder.PostAsync("query/v2", body, cancellationToken).ConfigureAwait(false);
        return request;
    }

    internal record RequestBody : IQueryApiRequestBody
    {
        public string? Statement { get; init; }
        public QueryApiParameterDictionary? Parameters { get; init; }
        public string[]? Bookmarks { get; init; }
        public string? ImpersonatedUser { get; init; }
        public string? AccessMode { get; init; }
        public bool IncludeCounters { get; } = true;
        public QueryApiParameterDictionary? TxMetadata { get; init; }
        public int? MaxExecutionTime { get; init; }

        public IReadOnlyCollection<object?> GetParameterValues()
        {
            return [.. Parameters?.Values ?? [], .. TxMetadata?.Values ?? []];
        }
    }
}
