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
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Neo4j.Driver;

/// <summary>
/// A live session with a Neo4j instance. Sessions serve a role in transaction isolation and ordering semantics.
/// Within a session, transactions run sequentially one after another. Session objects are not thread safe, if you want to
/// run concurrent operations against the database, simply create multiple session objects.
/// </summary>
public interface IAsyncSession : IAsyncQueryRunner
{
    /// <summary>
    /// Gets the bookmark received following the last successfully completed <see cref="IAsyncTransaction"/>. If no
    /// bookmark was received or if this transaction was rolled back, the bookmark value will not be changed.
    /// </summary>
    Bookmarks LastBookmarks { get; }

    /// <summary>Gets the session configurations back</summary>
    SessionConfig SessionConfig { get; }

    /// <summary>
    /// Asynchronously begin a new transaction in this session using server default transaction configurations. A
    /// session can have at most one transaction running at a time, if you want to run multiple concurrent transactions, you
    /// should use multiple concurrent sessions. All data operations in Neo4j are transactional. However, for convenience we
    /// provide a <see cref="IAsyncQueryRunner.RunAsync(Query)"/> method directly on this session interface as well. When you
    /// use that method, your query automatically gets wrapped in a transaction. If you want to run multiple queries in the
    /// same transaction, you should wrap them in a transaction using this method.
    /// </summary>
    /// <returns>A task of a new transaction.</returns>
    Task<IAsyncTransaction> BeginTransactionAsync();

    /// <summary>
    /// Asynchronously begin a new transaction with a specific <see cref="TransactionConfig"/> in this session. A
    /// session can have at most one transaction running at a time, if you want to run multiple concurrent transactions, you
    /// should use multiple concurrent sessions. All data operations in Neo4j are transactional. However, for convenience we
    /// provide a <see cref="IAsyncQueryRunner.RunAsync(Query)"/> method directly on this session interface as well. When you
    /// use that method, your query automatically gets wrapped in a transaction. If you want to run multiple queries in the
    /// same transaction, you should wrap them in a transaction using this method.
    /// </summary>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction. This configuration overrides server side default transaction configurations. See
    /// <see cref="TransactionConfig"/>
    /// </param>
    /// <returns>A task of a new transaction.</returns>
    Task<IAsyncTransaction> BeginTransactionAsync(Action<TransactionConfigBuilder> action);

    /// <summary>
    /// Asynchronously begin a new transaction specifying an access mode <see cref="Neo4j.Driver.AccessMode"/>
    /// A session can have at most one transaction running at a time, if you want to run multiple concurrent transactions,
    /// you should use multiple concurrent sessions. All data operations in Neo4j are transactional. However, for
    /// convenience we provide a <see cref="IAsyncQueryRunner.RunAsync(Query)"/> method directly on this session
    /// interface as well. When you use that method, your query automatically gets wrapped in a transaction. If you want
    /// to run multiple queries in the same transaction, you should wrap them in a transaction using this method.
    /// </summary>
    /// <param name="mode">
    /// Given a <see cref="Neo4j.Driver.AccessMode"/> specifying whether the query should be run on a read or write
    /// server. 
    /// </param>
    /// <returns>A task of a new transaction.</returns>
    Task<IAsyncTransaction> BeginTransactionAsync(AccessMode mode);

    /// <summary>
    /// Asynchronously begin a new transaction specifying an access mode <see cref="Neo4j.Driver.AccessMode"/> and with
    /// a specific <see cref="TransactionConfig"/> in this session. A session can have at most one transaction running
    /// at a time, if you want to run multiple concurrent transactions, you should use multiple concurrent sessions. All
    /// data operations in Neo4j are transactional. However, for convenience we provide a
    /// <see cref="IAsyncQueryRunner.RunAsync(Query)"/> method directly on this session interface as well. When you use
    /// that method, your query automatically gets wrapped in a transaction. If you want to run multiple queries in the
    /// same transaction, you should wrap them in a transaction using this method.
    /// </summary>
    /// <param name="mode">
    /// Given a <see cref="Neo4j.Driver.AccessMode"/> specifying whether the query should be run on a read or write
    /// server. 
    /// </param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction. This configuration overrides server side default transaction configurations. See
    /// <see cref="TransactionConfig"/>
    /// </param>
    /// <returns>A task of a new transaction.</returns>
    Task<IAsyncTransaction> BeginTransactionAsync(AccessMode mode, Action<TransactionConfigBuilder> action);

    /// <summary>Asynchronously execute given unit of work as a transaction with a specific <see cref="TransactionConfig"/>.</summary>
    /// <typeparam name="TResult"></typeparam>
    /// <param name="work">The <see cref="Func{IAsyncQueryRunner, Task}"/> to be applied to a new read transaction.</param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction. This configuration overrides server side default transaction configurations. See
    /// <see cref="TransactionConfig"/>
    /// </param>
    /// <returns>A task that represents the asynchronous execution operation.</returns>
    Task<TResult> ExecuteReadAsync<TResult>(
        Func<IAsyncQueryRunner, Task<TResult>> work,
        Action<TransactionConfigBuilder> action = null);

    /// <inheritdoc cref="ExecuteReadAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/>
    [Obsolete(
        "Do not return IResultCursor from a transaction function. The cursor is backed by the transaction, " +
        "which is committed and closed before the caller can use it. " +
        "Consume results inside the delegate instead, e.g. return await cursor.ToListAsync().",
        error: false)]
    Task<IResultCursor> ExecuteReadAsync(
        Func<IAsyncQueryRunner, Task<IResultCursor>> work,
        Action<TransactionConfigBuilder> action = null) =>
        ExecuteReadAsync<IResultCursor>(work, action);

    /// <summary>Asynchronously execute given unit of work as a transaction with a specific <see cref="TransactionConfig"/>.</summary>
    /// <param name="work">The <see cref="Func{IAsyncQueryRunner, Task}"/> to be applied to a new read transaction.</param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction. This configuration overrides server side default transaction configurations. See
    /// <see cref="TransactionConfig"/>
    /// </param>
    /// <returns>A task that represents the asynchronous execution operation.</returns>
    Task ExecuteReadAsync(Func<IAsyncQueryRunner, Task> work, Action<TransactionConfigBuilder> action = null);

    /// <summary>Asynchronously execute given unit of work as a transaction with a specific <see cref="TransactionConfig"/>.</summary>
    /// <typeparam name="TResult"></typeparam>
    /// <param name="work">The <see cref="Func{IAsyncQueryRunner, Task}"/> to be applied to a new write transaction.</param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction. This configuration overrides server side default transaction configurations. See
    /// <see cref="TransactionConfig"/>
    /// </param>
    /// <returns>A task that represents the asynchronous execution operation.</returns>
    Task<TResult> ExecuteWriteAsync<TResult>(
        Func<IAsyncQueryRunner, Task<TResult>> work,
        Action<TransactionConfigBuilder> action = null);

    /// <inheritdoc cref="ExecuteWriteAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/>
    [Obsolete(
        "Do not return IResultCursor from a transaction function. The cursor is backed by the transaction, " +
        "which is committed and closed before the caller can use it. " +
        "Consume results inside the delegate instead, e.g. return await cursor.ToListAsync().",
        error: false)]
    Task<IResultCursor> ExecuteWriteAsync(
        Func<IAsyncQueryRunner, Task<IResultCursor>> work,
        Action<TransactionConfigBuilder> action = null) =>
        ExecuteWriteAsync<IResultCursor>(work, action);

    /// <summary>Asynchronously execute given unit of work as a transaction with a specific <see cref="TransactionConfig"/>.</summary>
    /// <param name="work">The <see cref="Func{IAsyncQueryRunner, Task}"/> to be applied to a new write transaction.</param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction. This configuration overrides server side default transaction configurations. See
    /// <see cref="TransactionConfig"/>
    /// </param>
    /// <returns>A task that represents the asynchronous execution operation.</returns>
    Task ExecuteWriteAsync(Func<IAsyncQueryRunner, Task> work, Action<TransactionConfigBuilder> action = null);

    /// <summary>
    /// Close all resources used in this Session. If any transaction is left open in this session without commit or
    /// rollback, then this method will rollback the transaction.
    /// </summary>
    /// <returns>A task representing the completion of successfully closed the session.</returns>
    Task CloseAsync();

    /// <summary>
    /// Asynchronously run a query within an AutoCommit transaction. Uses the specific <see cref="TransactionConfig"/>
    /// and returns a task of result stream. This method accepts a String representing a Cypher query which will be
    /// compiled into a query object that can be used to efficiently execute this query multiple times. This method
    /// optionally accepts a set of parameters which will be injected into the query object query by Neo4j.
    /// </summary>
    /// <remarks>
    /// The auto-commit transaction is guaranteed to be committed at some point between this call and the result being fully
    /// consumed, either by reading every record or by calling <see cref="IResultCursor.ConsumeAsync"/>. Until then it may or
    /// may not have been committed yet.<br/>
    /// If the result is still unconsumed when the session runs another query or is closed or disposed, the driver consumes it
    /// first. Any failure while doing so, including a failure to commit, is thrown from that later call rather than from the
    /// call that ran the query. Always consume the result explicitly.
    /// <br/>
    /// Unlike <see cref="ExecuteReadAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/>,
    /// <see cref="ExecuteWriteAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/> and
    /// <see cref="IDriver.ExecutableQuery(string)"/>, the query is not retried after a transient error. A network issue or
    /// deadlock makes the result throw when it is consumed, nothing is committed, and the caller has to retry manually.
    /// Prefer those retrying APIs unless there is a good reason to use an auto-commit transaction.
    /// </remarks>
    /// <param name="query">A Cypher query.</param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction.
    /// </param>
    /// <returns>A task of a stream of result values and associated metadata.</returns>
    Task<IResultCursor> RunAsync(string query, Action<TransactionConfigBuilder> action = null);

    /// <summary>
    /// Asynchronously run a query within an AutoCommit transaction. Uses the specific <see cref="TransactionConfig"/>
    /// and returns a task of result stream. This method accepts a String representing a Cypher query which will be
    /// compiled into a query object that can be used to efficiently execute this query multiple times. This method
    /// optionally accepts a set of parameters which will be injected into the query object by Neo4j.
    /// </summary>
    /// <remarks>
    /// The auto-commit transaction is guaranteed to be committed at some point between this call and the result being fully
    /// consumed, either by reading every record or by calling <see cref="IResultCursor.ConsumeAsync"/>. Until then it may or
    /// may not have been committed yet.<br/>
    /// If the result is still unconsumed when the session runs another query or is closed or disposed, the driver consumes it
    /// first. Any failure while doing so, including a failure to commit, is thrown from that later call rather than from the
    /// call that ran the query. Always consume the result explicitly.
    /// <br/>
    /// Unlike <see cref="ExecuteReadAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/>,
    /// <see cref="ExecuteWriteAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/> and
    /// <see cref="IDriver.ExecutableQuery(string)"/>, the query is not retried after a transient error. A network issue or
    /// deadlock makes the result throw when it is consumed, nothing is committed, and the caller has to retry manually.
    /// Prefer those retrying APIs unless there is a good reason to use an auto-commit transaction.
    /// </remarks>
    /// <param name="query">A Cypher query.</param>
    /// <param name="parameters">
    /// The query parameters. See <see cref="Query(string, object)"/> for a full description of how
    /// objects are converted to Cypher parameter maps, including support for anonymous types, POCOs,
    /// dictionaries, nested objects, property renaming with
    /// <see cref="Mapping.CypherParameterMappingAttribute"/>, and global name translation.
    /// </param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction.
    /// </param>
    /// <returns>A task of a stream of result values and associated metadata.</returns>
    Task<IResultCursor> RunAsync(string query, object parameters, Action<TransactionConfigBuilder> action = null)
    {
        return RunAsync(new Query(query, parameters), action);
    }

    /// <summary>
    /// Asynchronously run a query within an AutoCommit transaction. Uses the specific <see cref="TransactionConfig"/>
    /// and returns a task of result stream. This method accepts a String representing a Cypher query which will be
    /// compiled into a query object that can be used to efficiently execute this query multiple times. This method
    /// optionally accepts a set of parameters which will be injected into the query object query by Neo4j.
    /// </summary>
    /// <remarks>
    /// The auto-commit transaction is guaranteed to be committed at some point between this call and the result being fully
    /// consumed, either by reading every record or by calling <see cref="IResultCursor.ConsumeAsync"/>. Until then it may or
    /// may not have been committed yet.<br/>
    /// If the result is still unconsumed when the session runs another query or is closed or disposed, the driver consumes it
    /// first. Any failure while doing so, including a failure to commit, is thrown from that later call rather than from the
    /// call that ran the query. Always consume the result explicitly.
    /// <br/>
    /// Unlike <see cref="ExecuteReadAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/>,
    /// <see cref="ExecuteWriteAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/> and
    /// <see cref="IDriver.ExecutableQuery(string)"/>, the query is not retried after a transient error. A network issue or
    /// deadlock makes the result throw when it is consumed, nothing is committed, and the caller has to retry manually.
    /// Prefer those retrying APIs unless there is a good reason to use an auto-commit transaction.
    /// </remarks>
    /// <param name="query">A Cypher query.</param>
    /// <param name="parameters">Input parameters for the query.</param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction.
    /// </param>
    /// <returns>A task of a stream of result values and associated metadata.</returns>
    Task<IResultCursor> RunAsync(
        string query,
        IDictionary<string, object> parameters,
        Action<TransactionConfigBuilder> action = null);

    /// <summary>
    /// Asynchronously run a query within an AutoCommit transaction. Uses the specific <see cref="TransactionConfig"/>
    /// and return a task of result stream.
    /// </summary>
    /// <remarks>
    /// The auto-commit transaction is guaranteed to be committed at some point between this call and the result being fully
    /// consumed, either by reading every record or by calling <see cref="IResultCursor.ConsumeAsync"/>. Until then it may or
    /// may not have been committed yet.<br/>
    /// If the result is still unconsumed when the session runs another query or is closed or disposed, the driver consumes it
    /// first. Any failure while doing so, including a failure to commit, is thrown from that later call rather than from the
    /// call that ran the query. Always consume the result explicitly.
    /// <br/>
    /// Unlike <see cref="ExecuteReadAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/>,
    /// <see cref="ExecuteWriteAsync{TResult}(Func{IAsyncQueryRunner,Task{TResult}},Action{TransactionConfigBuilder})"/> and
    /// <see cref="IDriver.ExecutableQuery(string)"/>, the query is not retried after a transient error. A network issue or
    /// deadlock makes the result throw when it is consumed, nothing is committed, and the caller has to retry manually.
    /// Prefer those retrying APIs unless there is a good reason to use an auto-commit transaction.
    /// </remarks>
    /// <param name="query">A Cypher query, <see cref="Query"/>.</param>
    /// <param name="action">
    /// Given a <see cref="TransactionConfigBuilder"/>, defines how to set the configurations for the new
    /// transaction.
    /// </param>
    /// <returns>A task of a stream of result values and associated metadata.</returns>
    Task<IResultCursor> RunAsync(Query query, Action<TransactionConfigBuilder> action = null);
}
