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
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Neo4j.Driver.Internal;

internal class ScopedTransaction : IScopedTransaction
{
    private readonly ITransactionBeginner _beginner;
    private readonly ITransactionCommitter _committer;
    private readonly ITransactionLifecycle _lifecycle;
    private readonly ILogger _logger;
    private readonly ITransactionRollbacker _rollback;
    private readonly ITransactionRunner _runner;
    private readonly List<Task<IResultCursor>> _runs = [];

    private bool _disposed;
    private bool _released;

    public ScopedTransaction(
        ITransactionBeginner beginner,
        ITransactionRunner runner,
        ITransactionCommitter committer,
        ITransactionRollbacker rollback,
        ITransactionLifecycle lifecycle,
        ILogger logger)
    {
        _beginner = beginner;
        _runner = runner;
        _committer = committer;
        _rollback = rollback;
        _lifecycle = lifecycle;
        _logger = logger;
    }

    public event AsyncEventHandler? Disposed;

    public TransactionConfig TransactionConfig { get; private set; } = TransactionConfig.Default;

    public bool IsOpen
    {
        get { return _lifecycle.GetState() == TransactionState.Active; }
    }

    public void EnsureDeferredFailureThrown()
    {
        _lifecycle.EnsureDeferredFailureThrown();
    }

    public bool IsErrored(out Exception ex)
    {
        var errored = _lifecycle.TryGetError(out var error);
        ex = error!;
        return errored;
    }

    public async Task BeginAsync(TransactionOptions options, CancellationToken cancellationToken = default)
    {
        await _beginner.BeginAsync(options, cancellationToken).ConfigureAwait(false);
        TransactionConfig = options.TransactionConfig;
        _lifecycle.Activate();
    }

    public async Task CommitAsync()
    {
        _lifecycle.EnsureCanCommit();
        _logger.LogDebug("Committing transaction");
        try
        {
            await ConsumeAndCommitAsync().ConfigureAwait(false);
        }
        finally
        {
            await ReleaseIfFinishedAsync().ConfigureAwait(false);
        }
    }

    private async Task ConsumeAndCommitAsync()
    {
        try
        {
            await ConsumeCursorsAsync().ConfigureAwait(false);
            await SendCommitAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _lifecycle.Fail(ex);
            throw;
        }

        _lifecycle.Committed();
    }

    public async Task RollbackAsync()
    {
        _lifecycle.EnsureCanRollback();
        try
        {
            await ConsumeCursorsAsync().ConfigureAwait(false);
            if (_lifecycle.GetState() == TransactionState.Failed)
            {
                return;
            }

            _logger.LogDebug("Rolling back transaction");
            await SendRollbackAsync().ConfigureAwait(false);
        }
        finally
        {
            await ReleaseIfFinishedAsync().ConfigureAwait(false);
        }
    }

    public Task<IResultCursor> RunAsync(string query)
    {
        return RunAsync(new Query(query));
    }

    public Task<IResultCursor> RunAsync(string query, object parameters)
    {
        return RunAsync(new Query(query, parameters));
    }

    public Task<IResultCursor> RunAsync(string query, IDictionary<string, object> parameters)
    {
        return RunAsync(new Query(query, parameters));
    }

    public Task<IResultCursor> RunAsync(Query query)
    {
        var run = SendRunAsync(query);
        _runs.Add(run);
        return run;
    }

    private async Task<IResultCursor> SendRunAsync(Query query)
    {
        _lifecycle.EnsureCanRun();
        try
        {
            return await _runner.RunAsync(query).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex.HasServerErrorCode())
        {
            _lifecycle.Fail(ex);
            throw;
        }
        finally
        {
            await ReleaseIfFinishedAsync().ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (IsOpen)
            {
                _logger.LogDebug("Disposing open transaction — rolling back");
                await RollbackAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            await ReleaseAsync().ConfigureAwait(false);
        }
    }

    private Task ReleaseIfFinishedAsync()
    {
        var finished = _lifecycle.GetState() is TransactionState.Committed
            or TransactionState.RolledBack
            or TransactionState.Failed;
        return finished ? ReleaseAsync() : Task.CompletedTask;
    }

    private async Task ReleaseAsync()
    {
        if (_released)
        {
            return;
        }

        _released = true;
        await Disposed.FireAsync().ConfigureAwait(false);
    }

    private async Task ConsumeCursorsAsync()
    {
        foreach (var run in _runs)
        {
            await Task.WhenAny(run).ConfigureAwait(false);
            if (run.IsCompletedSuccessfully)
            {
                var cursor = await run.ConfigureAwait(false);
                await cursor.ConsumeAsync().ConfigureAwait(false);
            }
        }
    }

    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private async Task SendCommitAsync()
    {
        try
        {
            await _committer.CommitAsync().ConfigureAwait(false);
        }
        catch (ServiceUnavailableException e)
        {
            throw new IncompleteCommitException(
                "The connection to the server was lost while committing the transaction, " +
                "so it is unknown whether the transaction was committed.",
                e);
        }
    }

    private async Task SendRollbackAsync()
    {
        try
        {
            await _rollback.RollbackAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _lifecycle.Fail(ex);
            throw;
        }

        _lifecycle.RolledBack();
    }
}
