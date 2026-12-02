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
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.Core;

public class TransactionFactoryTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<ScopedTransaction>();
    private readonly Mock<ITransactionScope> _transactionScope = new();
    private readonly ScopedTransaction _transaction;
    private readonly TransactionOptions _options = new(AccessMode.Read, TransactionConfig.Default);

    public TransactionFactoryTests()
    {
        _autoMocker.Use<ITransactionLifecycle>(new TransactionLifecycle());
        _autoMocker.GetMock<ITransactionRollbacker>()
            .Setup(x => x.RollbackAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _transaction = _autoMocker.CreateInstance<ScopedTransaction>();

        _transactionScope.Setup(s => s.Transaction()).Returns(_transaction);
    }

    private Mock<ITransactionBeginner> Beginner => _autoMocker.GetMock<ITransactionBeginner>();

    private TransactionFactory CreateFactory()
    {
        return new TransactionFactory(() => _transactionScope.Object, new TestLogger(typeof(TransactionFactory)));
    }

    [Fact]
    public async Task BeginTransactionAsync_ReturnsTransactionFromTheTransactionScope()
    {
        var result = await CreateFactory().BeginTransactionAsync(_options);

        result.Should().BeSameAs(_transaction);
    }

    [Fact]
    public async Task BeginTransactionAsync_BeginsTheTransactionWithTheGivenOptions()
    {
        await CreateFactory().BeginTransactionAsync(_options);

        Beginner.Verify(b => b.BeginAsync(_options, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DisposingTheTransaction_DisposesTheTransactionScope()
    {
        var transaction = await CreateFactory().BeginTransactionAsync(_options);

        await transaction.DisposeAsync();

        _transactionScope.Verify(s => s.Dispose(), Times.Once);
    }

    [Fact]
    public async Task CommittingTheTransaction_DisposesTheTransactionScope()
    {
        var transaction = await CreateFactory().BeginTransactionAsync(_options);

        await transaction.CommitAsync();

        _transactionScope.Verify(s => s.Dispose(), Times.Once);
    }

    [Fact]
    public async Task BeginTransactionAsync_DoesNotDisposeTheTransactionScope_WhileTheTransactionIsOpen()
    {
        await CreateFactory().BeginTransactionAsync(_options);

        _transactionScope.Verify(s => s.Dispose(), Times.Never);
    }

    [Fact]
    public async Task BeginTransactionAsync_DisposesTheTransactionScope_WhenBeginFails()
    {
        Beginner
            .Setup(b => b.BeginAsync(It.IsAny<TransactionOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ClientException("Neo.ClientError.Statement.SyntaxError", "nope"));

        var act = () => CreateFactory().BeginTransactionAsync(_options);

        await act.Should().ThrowAsync<ClientException>();
        _transactionScope.Verify(s => s.Dispose(), Times.Once);
    }
}
