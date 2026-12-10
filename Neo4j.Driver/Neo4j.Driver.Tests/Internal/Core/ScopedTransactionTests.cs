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
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.Core;

public class ScopedTransactionTests
{
    private const string TxId = "tx-1";

    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<ScopedTransaction>();
    private readonly ClientException _serverFailure = new("Neo.ClientError.Statement.ArithmeticError", "/ by zero");
    private readonly ServiceUnavailableException _connectionLost = new("Connection with the server breaks");

    public ScopedTransactionTests()
    {
        _autoMocker.Use<ITransactionLifecycle>(new TransactionLifecycle());
    }

    private async Task<ScopedTransaction> BegunTransactionAsync()
    {
        var transaction = _autoMocker.CreateInstance<ScopedTransaction>();
        await transaction.BeginAsync(new TransactionOptions(AccessMode.Write, TransactionConfig.Default));
        return transaction;
    }

    private async Task<ScopedTransaction> TransactionWhoseRunFailedAsync(Exception failure)
    {
        _autoMocker.GetMock<ITransactionRunner>()
            .SetupSequence(r => r.RunAsync(It.IsAny<Query>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure)
            .ReturnsAsync(Mock.Of<IResultCursor>());

        var subject = await BegunTransactionAsync();
        var run = () => subject.RunAsync(new Query("RETURN 1"));
        await run.Should().ThrowAsync<Exception>();
        return subject;
    }

    private async Task<ScopedTransaction> TransactionWhoseCommitFailedAsync(Exception failure)
    {
        _autoMocker.GetMock<ITransactionCommitter>()
            .SetupSequence(c => c.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure)
            .Returns(Task.CompletedTask);

        var subject = await BegunTransactionAsync();
        var commit = () => subject.CommitAsync();
        await commit.Should().ThrowAsync<Exception>();
        return subject;
    }

    private async Task<(ScopedTransaction Subject, Mock<IResultCursor> First, Mock<IResultCursor> Second)>
        TransactionWithTwoRunsAsync()
    {
        var first = new Mock<IResultCursor>();
        var second = new Mock<IResultCursor>();
        _autoMocker.GetMock<ITransactionRunner>()
            .SetupSequence(r => r.RunAsync(It.IsAny<Query>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(first.Object)
            .ReturnsAsync(second.Object);

        var subject = await BegunTransactionAsync();
        await subject.RunAsync(new Query("RETURN 1"));
        await subject.RunAsync(new Query("RETURN 2"));
        return (subject, first, second);
    }

    private Func<int> CountRollbackRequests(Exception? firstFailsWith = null)
    {
        var requests = 0;
        _autoMocker.GetMock<ITransactionRollbacker>()
            .Setup(r => r.RollbackAsync(It.IsAny<CancellationToken>()))
            .Returns(() => ++requests == 1 && firstFailsWith is not null
                ? Task.FromException(firstFailsWith)
                : Task.CompletedTask);

        return () => requests;
    }

    [Fact]
    public void TransactionConfig_ReturnsDefault()
    {
        var subject = _autoMocker.CreateInstance<ScopedTransaction>();

        subject.TransactionConfig.Should().BeSameAs(TransactionConfig.Default);
    }

    [Fact]
    public async Task TransactionConfig_IsTheConfigItBeganWith()
    {
        var config = new TransactionConfig(timeout: TimeSpan.FromSeconds(5));
        var subject = _autoMocker.CreateInstance<ScopedTransaction>();
        await subject.BeginAsync(new TransactionOptions(AccessMode.Write, config));

        var result = subject.TransactionConfig;

        result.Should().BeSameAs(config);
    }

    [Fact]
    public async Task RunAsync_ReturnsCursorFromRunner()
    {
        var query = new Query("RETURN 1");
        var expectedCursor = Mock.Of<IResultCursor>();

        _autoMocker.GetMock<ITransactionRunner>()
            .Setup(r => r.RunAsync(query, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedCursor);

        var subject = await BegunTransactionAsync();
        var result = await subject.RunAsync(query);

        result.Should().BeSameAs(expectedCursor);
    }

    [Fact]
    public async Task RunAsync_String_DelegatesToQueryOverload()
    {
        var expectedCursor = Mock.Of<IResultCursor>();

        _autoMocker.GetMock<ITransactionRunner>()
            .Setup(r => r.RunAsync(It.Is<Query>(q => q.Text == "RETURN 1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedCursor);

        var subject = await BegunTransactionAsync();
        var result = await subject.RunAsync("RETURN 1");

        result.Should().BeSameAs(expectedCursor);
    }

    [Fact]
    public async Task CommitAsync_ThrowsAfterCommit()
    {
        var subject = await BegunTransactionAsync();
        await subject.CommitAsync();

        var act = () => subject.CommitAsync();
        await act.Should().ThrowAsync<TransactionClosedException>();
    }

    [Fact]
    public async Task RollbackAsync_ThrowsAfterCommit()
    {
        var subject = await BegunTransactionAsync();
        await subject.CommitAsync();

        var act = () => subject.RollbackAsync();
        await act.Should().ThrowAsync<TransactionClosedException>();
    }

    [Fact]
    public async Task RunAsync_ThrowsAfterCommit()
    {
        var subject = await BegunTransactionAsync();
        await subject.CommitAsync();

        var act = () => subject.RunAsync(new Query("RETURN 1"));
        await act.Should().ThrowAsync<TransactionClosedException>();
    }

    [Fact]
    public async Task RunAsync_ThrowsAfterRollback()
    {
        var subject = await BegunTransactionAsync();
        await subject.RollbackAsync();

        var act = () => subject.RunAsync(new Query("RETURN 1"));
        await act.Should().ThrowAsync<TransactionClosedException>();
    }

    [Fact]
    public async Task CommitAsync_ThrowsAfterRollback()
    {
        var subject = await BegunTransactionAsync();
        await subject.RollbackAsync();

        var act = () => subject.CommitAsync();
        await act.Should().ThrowAsync<TransactionClosedException>();
    }

    [Fact]
    public void IsOpen_FalseBeforeBegin()
    {
        _autoMocker.CreateInstance<ScopedTransaction>().IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task IsOpen_TrueAfterBegin()
    {
        (await BegunTransactionAsync()).IsOpen.Should().BeTrue();
    }

    [Fact]
    public async Task IsOpen_FalseAfterCommit()
    {
        var subject = await BegunTransactionAsync();
        await subject.CommitAsync();

        subject.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task IsOpen_FalseAfterRollback()
    {
        var subject = await BegunTransactionAsync();
        await subject.RollbackAsync();

        subject.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task DisposeAsync_WhenOpen_RollsBack()
    {
        var rollbackCalled = false;

        _autoMocker.GetMock<ITransactionRollbacker>()
            .Setup(h => h.RollbackAsync(It.IsAny<CancellationToken>()))
            .Callback(() => rollbackCalled = true)
            .Returns(Task.CompletedTask);

        var subject = await BegunTransactionAsync();
        await subject.DisposeAsync();

        rollbackCalled.Should().BeTrue();
        subject.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task DisposeAsync_WhenCommitted_DoesNotRollBack()
    {
        var rollbackCalled = false;

        _autoMocker.GetMock<ITransactionRollbacker>()
            .Setup(h => h.RollbackAsync(It.IsAny<CancellationToken>()))
            .Callback(() => rollbackCalled = true)
            .Returns(Task.CompletedTask);

        var subject = await BegunTransactionAsync();
        await subject.CommitAsync();
        await subject.DisposeAsync();

        rollbackCalled.Should().BeFalse();
    }

    [Fact]
    public async Task DisposeAsync_WhenAlreadyRolledBack_DoesNotRollBackAgain()
    {
        var rollbackCount = 0;

        _autoMocker.GetMock<ITransactionRollbacker>()
            .Setup(h => h.RollbackAsync(It.IsAny<CancellationToken>()))
            .Callback(() => rollbackCount++)
            .Returns(Task.CompletedTask);

        var subject = await BegunTransactionAsync();

        await subject.RollbackAsync();
        await subject.DisposeAsync();

        rollbackCount.Should().Be(1);
    }

    [Fact]
    public async Task DisposeAsync_WhenBeginFailed_DoesNotRollBack()
    {
        var rollbackCalled = false;

        _autoMocker.GetMock<ITransactionBeginner>()
            .Setup(b => b.BeginAsync(It.IsAny<TransactionOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ClientException("Neo.ClientError.Statement.SyntaxError", "nope"));

        _autoMocker.GetMock<ITransactionRollbacker>()
            .Setup(h => h.RollbackAsync(It.IsAny<CancellationToken>()))
            .Callback(() => rollbackCalled = true)
            .Returns(Task.CompletedTask);

        var subject = _autoMocker.CreateInstance<ScopedTransaction>();
        var begin = () => subject.BeginAsync(new TransactionOptions(AccessMode.Write, TransactionConfig.Default));
        await begin.Should().ThrowAsync<ClientException>();

        await subject.DisposeAsync();

        rollbackCalled.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_ExplainsTheTransactionWasCommitted_AfterCommit()
    {
        var subject = await BegunTransactionAsync();
        await subject.CommitAsync();

        var act = () => subject.RunAsync(new Query("RETURN 1"));

        (await act.Should().ThrowAsync<TransactionClosedException>())
            .WithMessage("Cannot run query in this transaction, because it has already been committed.");
    }

    [Fact]
    public async Task IsOpen_IsFalse_AfterARunFailedWithAServerError()
    {
        var subject = await TransactionWhoseRunFailedAsync(_serverFailure);

        var isOpen = subject.IsOpen;

        isOpen.Should().BeFalse();
    }

    [Fact]
    public async Task IsErrored_ReturnsTheOriginal_AfterARunFailedWithAServerError()
    {
        var subject = await TransactionWhoseRunFailedAsync(_serverFailure);

        var isErrored = subject.IsErrored(out var error);

        isErrored.Should().BeTrue();
        error.Should().BeSameAs(_serverFailure);
    }

    [Fact]
    public async Task RunAsync_ThrowsTransactionTerminated_AfterARunFailedWithAServerError()
    {
        var subject = await TransactionWhoseRunFailedAsync(_serverFailure);

        var act = () => subject.RunAsync(new Query("RETURN 1"));

        (await act.Should().ThrowAsync<TransactionTerminatedException>())
            .Which.InnerException.Should().BeSameAs(_serverFailure);
    }

    [Fact]
    public async Task CommitAsync_ThrowsTransactionTerminated_AfterARunFailedWithAServerError()
    {
        var subject = await TransactionWhoseRunFailedAsync(_serverFailure);

        var act = () => subject.CommitAsync();

        (await act.Should().ThrowAsync<TransactionTerminatedException>())
            .Which.InnerException.Should().BeSameAs(_serverFailure);
    }

    [Fact]
    public async Task RollbackAsync_SendsNothing_AfterARunFailedWithAServerError()
    {
        var rollbackRequests = CountRollbackRequests();
        var subject = await TransactionWhoseRunFailedAsync(_serverFailure);

        await subject.RollbackAsync();

        rollbackRequests().Should().Be(0);
    }

    [Fact]
    public async Task DisposeAsync_SendsNoRollback_AfterARunFailedWithAServerError()
    {
        var rollbackRequests = CountRollbackRequests();
        var subject = await TransactionWhoseRunFailedAsync(_serverFailure);

        await subject.DisposeAsync();

        rollbackRequests().Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_WithoutAServerCode_LeavesTheTransactionOpenForRollback()
    {
        var rollbackRequests = CountRollbackRequests();
        var subject = await TransactionWhoseRunFailedAsync(new ServiceUnavailableException("HTTP 503"));
        var isOpen = subject.IsOpen;

        await subject.DisposeAsync();

        isOpen.Should().BeTrue();
        rollbackRequests().Should().Be(1);
    }

    [Fact]
    public async Task IsOpen_IsFalse_AfterACommitFailedWithAServerError()
    {
        var subject = await TransactionWhoseCommitFailedAsync(_serverFailure);

        var isOpen = subject.IsOpen;

        isOpen.Should().BeFalse();
    }

    [Fact]
    public async Task DisposeAsync_SendsNoRollback_AfterACommitFailedWithAServerError()
    {
        var rollbackRequests = CountRollbackRequests();
        var subject = await TransactionWhoseCommitFailedAsync(_serverFailure);

        await subject.DisposeAsync();

        rollbackRequests().Should().Be(0);
    }

    [Fact]
    public async Task CommitAsync_ThrowsTransactionTerminated_AfterACommitFailedWithAServerError()
    {
        var subject = await TransactionWhoseCommitFailedAsync(_serverFailure);

        var act = () => subject.CommitAsync();

        (await act.Should().ThrowAsync<TransactionTerminatedException>())
            .Which.InnerException.Should().BeSameAs(_serverFailure);
    }

    [Fact]
    public async Task CommitAsync_WithoutAServerCode_EndsTheTransaction()
    {
        var rollbackRequests = CountRollbackRequests();
        var subject = await TransactionWhoseCommitFailedAsync(new HttpRequestException("response ended prematurely"));
        var isOpen = subject.IsOpen;

        await subject.DisposeAsync();

        isOpen.Should().BeFalse();
        rollbackRequests().Should().Be(0);
    }

    [Fact]
    public async Task RollbackAsync_WithAServerError_EndsTheTransaction()
    {
        var rollbackRequests = CountRollbackRequests(firstFailsWith: _serverFailure);
        var subject = await BegunTransactionAsync();
        var rollback = () => subject.RollbackAsync();
        await rollback.Should().ThrowAsync<ClientException>();
        var isOpen = subject.IsOpen;

        await subject.DisposeAsync();

        isOpen.Should().BeFalse();
        rollbackRequests().Should().Be(1);
    }

    [Fact]
    public async Task RollbackAsync_WithoutAServerCode_EndsTheTransaction()
    {
        var rollbackRequests = CountRollbackRequests(firstFailsWith: new HttpRequestException("connection reset"));
        var subject = await BegunTransactionAsync();
        var rollback = () => subject.RollbackAsync();
        await rollback.Should().ThrowAsync<HttpRequestException>();
        var isOpen = subject.IsOpen;

        await subject.DisposeAsync();

        isOpen.Should().BeFalse();
        rollbackRequests().Should().Be(1);
    }

    [Fact]
    public async Task CommitAsync_ConsumesTheCursorsOfItsRuns()
    {
        var (subject, first, second) = await TransactionWithTwoRunsAsync();

        await subject.CommitAsync();

        first.Verify(c => c.ConsumeAsync(), Times.Once);
        second.Verify(c => c.ConsumeAsync(), Times.Once);
    }

    [Fact]
    public async Task CommitAsync_WaitsForARunStillInFlight_ThenConsumesItsCursor()
    {
        var cursor = new Mock<IResultCursor>();
        var response = new TaskCompletionSource<IResultCursor>();
        _autoMocker.GetMock<ITransactionRunner>()
            .Setup(r => r.RunAsync(It.IsAny<Query>(), It.IsAny<CancellationToken>()))
            .Returns(response.Task);
        var subject = await BegunTransactionAsync();
        _ = subject.RunAsync(new Query("RETURN 1"));

        var commit = subject.CommitAsync();
        response.SetResult(cursor.Object);
        await commit;

        cursor.Verify(c => c.ConsumeAsync(), Times.Once);
    }

    [Fact]
    public async Task CommitAsync_WhenTheConnectionIsLost_ThrowsIncompleteCommit()
    {
        _autoMocker.GetMock<ITransactionCommitter>()
            .Setup(c => c.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(_connectionLost);
        var subject = await BegunTransactionAsync();

        var act = () => subject.CommitAsync();

        (await act.Should().ThrowAsync<IncompleteCommitException>())
            .Which.InnerException.Should().BeSameAs(_connectionLost);
    }

    [Fact]
    public async Task CommitAsync_AfterTheConnectionWasLostOnCommit_ThrowsANonRetriableError()
    {
        var subject = await TransactionWhoseCommitFailedAsync(_connectionLost);

        var act = () => subject.CommitAsync();

        (await act.Should().ThrowAsync<TransactionTerminatedException>())
            .Which.IsRetriable.Should().BeFalse();
    }

    [Fact]
    public async Task CommitAsync_WhenConsumingACursorLosesTheConnection_KeepsItsRetriableError()
    {
        var cursor = new Mock<IResultCursor>();
        cursor.Setup(c => c.ConsumeAsync()).ThrowsAsync(_connectionLost);
        _autoMocker.GetMock<ITransactionRunner>()
            .Setup(r => r.RunAsync(It.IsAny<Query>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(cursor.Object);
        var subject = await BegunTransactionAsync();
        await subject.RunAsync(new Query("RETURN 1"));

        var act = () => subject.CommitAsync();

        (await act.Should().ThrowAsync<ServiceUnavailableException>())
            .Which.Should().BeSameAs(_connectionLost);
    }

    [Fact]
    public async Task RollbackAsync_ConsumesTheCursorsOfItsRuns()
    {
        var (subject, first, second) = await TransactionWithTwoRunsAsync();

        await subject.RollbackAsync();

        first.Verify(c => c.ConsumeAsync(), Times.Once);
        second.Verify(c => c.ConsumeAsync(), Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_WhenOpen_ConsumesTheCursorsOfItsRuns()
    {
        var (subject, first, second) = await TransactionWithTwoRunsAsync();

        await subject.DisposeAsync();

        first.Verify(c => c.ConsumeAsync(), Times.Once);
        second.Verify(c => c.ConsumeAsync(), Times.Once);
    }

    [Fact]
    public async Task DisposeAsync_WhenTheRollbackFails_StillRaisesDisposed()
    {
        CountRollbackRequests(firstFailsWith: new HttpRequestException("connection reset"));
        var subject = await BegunTransactionAsync();
        var disposedRaised = false;
        subject.Disposed += (_, _) =>
        {
            disposedRaised = true;
            return Task.CompletedTask;
        };

        var dispose = () => subject.DisposeAsync().AsTask();

        await dispose.Should().ThrowAsync<HttpRequestException>();
        disposedRaised.Should().BeTrue();
    }

    private static Func<int> CountDisposedEvents(ScopedTransaction subject)
    {
        var raised = 0;
        subject.Disposed += (_, _) =>
        {
            raised++;
            return Task.CompletedTask;
        };

        return () => raised;
    }

    [Fact]
    public async Task CommitAsync_RaisesDisposedOnce_EvenWhenTheTransactionIsDisposedAfterwards()
    {
        var subject = await BegunTransactionAsync();
        var raised = CountDisposedEvents(subject);

        await subject.CommitAsync();
        await subject.DisposeAsync();

        raised().Should().Be(1);
    }

    [Fact]
    public async Task RollbackAsync_RaisesDisposed()
    {
        var subject = await BegunTransactionAsync();
        var raised = CountDisposedEvents(subject);

        await subject.RollbackAsync();

        raised().Should().Be(1);
    }

    [Fact]
    public async Task CommitAsync_RaisesDisposed_WhenTheCommitFails()
    {
        _autoMocker.GetMock<ITransactionCommitter>()
            .Setup(c => c.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(_connectionLost);
        var subject = await BegunTransactionAsync();
        var raised = CountDisposedEvents(subject);

        var commit = () => subject.CommitAsync();
        await commit.Should().ThrowAsync<Exception>();

        raised().Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_RaisesDisposed_WhenTheRunFailsOnTheServer()
    {
        _autoMocker.GetMock<ITransactionRunner>()
            .Setup(r => r.RunAsync(It.IsAny<Query>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(_serverFailure);
        var subject = await BegunTransactionAsync();
        var raised = CountDisposedEvents(subject);

        var run = () => subject.RunAsync(new Query("RETURN 1/0"));
        await run.Should().ThrowAsync<ClientException>();

        raised().Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_RaisesDisposed_WhenTheRunReturnsADeferredFailure()
    {
        var lifecycle = _autoMocker.Get<ITransactionLifecycle>();
        _autoMocker.GetMock<ITransactionRunner>()
            .Setup(r => r.RunAsync(It.IsAny<Query>(), It.IsAny<CancellationToken>()))
            .Callback(() => lifecycle.FailDeferred(new ResponsePipelineError(_serverFailure)))
            .ReturnsAsync(Mock.Of<IResultCursor>());
        var subject = await BegunTransactionAsync();
        var raised = CountDisposedEvents(subject);

        await subject.RunAsync(new Query("RETURN 1/0"));

        raised().Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_DoesNotRaiseDisposed_WhenTheRunSucceeds()
    {
        var subject = await BegunTransactionAsync();
        var raised = CountDisposedEvents(subject);

        await subject.RunAsync(new Query("RETURN 1"));

        raised().Should().Be(0);
    }
}
