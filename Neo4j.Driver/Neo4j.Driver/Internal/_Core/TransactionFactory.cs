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

namespace Neo4j.Driver.Internal;

internal class TransactionFactory : ITransactionFactory
{
    private readonly ILogger _logger;
    private readonly Func<ITransactionScope> _scopeFactory;

    public TransactionFactory(Func<ITransactionScope> scopeFactory, ILogger logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task<IInternalAsyncTransaction> BeginTransactionAsync(
        TransactionOptions options,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Opening {mode} transaction", options.AccessMode);

        var scope = _scopeFactory();
        var transaction = scope.Transaction();
        transaction.Disposed += GetTransactionDisposedHandler(scope);

        try
        {
            await transaction.BeginAsync(options, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            scope.Dispose();
            throw;
        }

        return transaction;
    }

    private static AsyncEventHandler GetTransactionDisposedHandler(IDisposable scope)
    {
        return TransactionDisposed;

        Task TransactionDisposed(object? o, EventArgs eventArgs)
        {
            scope.Dispose();
            return Task.CompletedTask;
        }
    }
}
