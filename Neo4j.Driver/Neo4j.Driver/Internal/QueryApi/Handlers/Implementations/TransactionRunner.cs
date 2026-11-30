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

internal class TransactionRunner : ITransactionRunner
{
    private readonly IQueryApiClient _client;
    private readonly IQueryApiResultCursorBuilder _cursorBuilder;
    private readonly ITransactionLifecycle _lifecycle;
    private readonly ILogger _logger;
    private readonly IQueryApiRequestBuilder _requestBuilder;
    private readonly IQueryApiTransactionContextTracker _txContextTracker;
    private Task _previousRun = Task.CompletedTask;

    public TransactionRunner(
        IQueryApiRequestBuilder requestBuilder,
        IQueryApiClient client,
        IQueryApiResultCursorBuilder cursorBuilder,
        IQueryApiTransactionContextTracker txContextTracker,
        ITransactionLifecycle lifecycle,
        ILogger logger)
    {
        _requestBuilder = requestBuilder;
        _client = client;
        _cursorBuilder = cursorBuilder;
        _txContextTracker = txContextTracker;
        _lifecycle = lifecycle;
        _logger = logger;
    }

    public async Task<IResultCursor> RunAsync(Query query, CancellationToken cancellationToken = default)
    {
        var thisRun = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var previousRun = Interlocked.Exchange(ref _previousRun, thisRun.Task);
        try
        {
            await previousRun.ConfigureAwait(false);
            _lifecycle.EnsureCanRun();
            return await SendAsync(query, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            thisRun.SetResult();
        }
    }

    private async Task<IResultCursor> SendAsync(Query query, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Running query in tx {txId}: {query}", _txContextTracker.Context!.TxId, query.Text);

        using var request = await BuildRequestAsync(query, cancellationToken).ConfigureAwait(false);
        var result = await _client.ExecuteQueryAsync(request, cancellationToken).ConfigureAwait(false);

        IResponsePipelineError? pendingError = null;
        if (result.Failure is not null)
        {
            pendingError = new ResponsePipelineError(result.Failure);
            _lifecycle.FailDeferred(pendingError);
        }

        var body = result.Body;
        _logger.LogDebug(
            "Run complete: {fieldCount} field(s), {rowCount} row(s)",
            body.Data?.Fields?.Length ?? 0,
            body.Data?.Values?.Length ?? 0);

        return _cursorBuilder.Build(body, pendingError, query);
    }

    private async Task<HttpRequestMessage> BuildRequestAsync(Query query, CancellationToken cancellationToken)
    {
        var body = new RequestBody
        {
            Statement = query.Text,
            Parameters = query.Parameters.Count > 0 ? new QueryApiParameterDictionary(query.Parameters) : null
        };

        var request = await _requestBuilder
            .PostAsync($"query/v2/tx/{_txContextTracker.Context!.TxId}", body, cancellationToken)
            .ConfigureAwait(false);

        return request;
    }

    internal record RequestBody : IQueryApiRequestBody
    {
        public string? Statement { get; init; }
        public QueryApiParameterDictionary? Parameters { get; init; }
        public bool IncludeCounters { get; } = true;

        public IReadOnlyCollection<object?> GetParameterValues()
        {
            return Parameters is null ? [] : [.. Parameters.Values];
        }
    }
}
