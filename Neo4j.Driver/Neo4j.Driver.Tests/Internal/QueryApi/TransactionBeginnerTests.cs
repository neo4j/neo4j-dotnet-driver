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
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

/// <summary>
/// Beginning a transaction reserves a server-side transaction and returns its ID, plus the optional
/// <c>neo4j-cluster-affinity</c> header that must be forwarded on all subsequent requests. Spec:
/// https://neo4j.com/docs/query-api/current/#query-api-begin-transaction
/// </summary>
public class TransactionBeginnerTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<TransactionBeginner>();
    private readonly SessionBookmarks _sessionBookmarks = new(SessionConfig.Builder.Build());
    private readonly TransactionOptions _writeOptions = new(AccessMode.Write, TransactionConfig.Default);
    private readonly IAuthToken _beginToken = AuthTokens.Bearer("begin-token");
    private IQueryApiRequestBody? _capturedBody;

    public TransactionBeginnerTests()
    {
        _autoMocker.Use<ISessionBookmarks>(_sessionBookmarks);
    }

    private void SetupChain(string txId = "tx-1", HttpResponseHeaders? headers = null)
    {
        headers ??= new HttpResponseMessage().Headers;
        var request = RequestUsing(_beginToken);

        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(It.IsAny<string>(), It.IsAny<IQueryApiRequestBody>(), It.IsAny<CancellationToken>()))
            .Callback<string, IQueryApiRequestBody, CancellationToken>((_, body, _) => _capturedBody = body)
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteAsync<TransactionBeginner.ResponseBody>(
                request,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryApiResult<TransactionBeginner.ResponseBody>(
                new TransactionBeginner.ResponseBody
                {
                    Transaction = new TransactionBeginner.TransactionInfo { Id = txId }
                },
                headers));
    }

    private static HttpRequestMessage RequestUsing(IAuthToken token)
    {
        var request = new HttpRequestMessage();
        request.Options.Set(QueryApiAuthEnricher.AuthTokenKey, token);
        return request;
    }

    private QueryApiTransactionContextTracker UseRealContextTracker()
    {
        var holder = new QueryApiTransactionContextTracker(new LoggingContextTracker());
        _autoMocker.Use<IQueryApiTransactionContextTracker>(holder);
        return holder;
    }

    [Fact]
    public async Task BeginAsync_StoresTransactionId_InContextHolder()
    {
        // Spec: response body contains transaction.id — the handle for subsequent requests
        SetupChain(txId: "tx-abc-123");

        var holder = UseRealContextTracker();
        var subject = _autoMocker.CreateInstance<TransactionBeginner>();
        await subject.BeginAsync(_writeOptions, TestContext.Current.CancellationToken);

        holder.Context.Should().NotBeNull();
        holder.Context!.TxId.Should().Be("tx-abc-123");
    }

    [Fact]
    public async Task BeginAsync_PinsTheTokenTheBeginRequestUsed_OnTheContext()
    {
        SetupChain();

        var holder = UseRealContextTracker();
        var subject = _autoMocker.CreateInstance<TransactionBeginner>();
        await subject.BeginAsync(_writeOptions, TestContext.Current.CancellationToken);

        holder.Context!.AuthToken.Should().BeSameAs(_beginToken);
    }

    [Fact]
    public async Task BeginAsync_StoresClusterAffinity_InContextHolder()
    {
        SetupChain();

        _autoMocker.GetMock<IClusterAffinityExtractor>()
            .Setup(x => x.Extract(It.IsAny<HttpResponseHeaders>())).Returns("shard-99");

        var holder = UseRealContextTracker();
        var subject = _autoMocker.CreateInstance<TransactionBeginner>();
        await subject.BeginAsync(_writeOptions, TestContext.Current.CancellationToken);

        holder.Context!.ClusterAffinity.Should().Be("shard-99");
    }

    [Fact]
    public async Task BeginAsync_StoresNullClusterAffinity_WhenResponseHasNoAffinityHeader()
    {
        SetupChain();

        _autoMocker.GetMock<IClusterAffinityExtractor>()
            .Setup(x => x.Extract(It.IsAny<HttpResponseHeaders>())).Returns((string?)null);

        var holder = UseRealContextTracker();
        var subject = _autoMocker.CreateInstance<TransactionBeginner>();
        await subject.BeginAsync(_writeOptions, TestContext.Current.CancellationToken);

        holder.Context!.ClusterAffinity.Should().BeNull();
    }

    [Fact]
    public async Task BeginAsync_Throws_WhenDeserializedBodyHasNoTransactionId()
    {
        var request = new HttpRequestMessage();

        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(It.IsAny<string>(), It.IsAny<IQueryApiRequestBody>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteAsync<TransactionBeginner.ResponseBody>(
                request,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryApiResult<TransactionBeginner.ResponseBody>(
                new TransactionBeginner.ResponseBody
                {
                    Transaction = new TransactionBeginner.TransactionInfo { Id = null }
                },
                new HttpResponseMessage().Headers));

        var subject = _autoMocker.CreateInstance<TransactionBeginner>();
        var act = () => subject.BeginAsync(_writeOptions, TestContext.Current.CancellationToken);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*transaction ID*");
    }

    [Fact]
    public async Task BeginAsync_IncludesCurrentBookmarks_FromTracker_InRequest()
    {
        // Spec: current session bookmarks must be forwarded in the request for causal consistency
        await _sessionBookmarks.UpdateBookmarksAsync(["session-bookmark"]);
        UseRealContextTracker();

        object? capturedBody = null;
        var request = RequestUsing(_beginToken);

        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(It.IsAny<string>(), It.IsAny<IQueryApiRequestBody>(), It.IsAny<CancellationToken>()))
            .Callback<string, IQueryApiRequestBody, CancellationToken>((_, body, _) => capturedBody = body)
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteAsync<TransactionBeginner.ResponseBody>(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryApiResult<TransactionBeginner.ResponseBody>(
                new TransactionBeginner.ResponseBody
                {
                    Transaction = new TransactionBeginner.TransactionInfo { Id = "tx-1" }
                },
                new HttpResponseMessage().Headers));

        var subject = _autoMocker.CreateInstance<TransactionBeginner>();
        await subject.BeginAsync(_writeOptions, TestContext.Current.CancellationToken);

        var body = capturedBody.Should().BeOfType<TransactionBeginner.RequestBody>().Subject;
        body.Bookmarks.Should().Equal("session-bookmark");
    }

    [Fact]
    public async Task BeginAsync_RequestBody_IncludesImpersonatedUser_FromSessionContext()
    {
        _autoMocker.GetMock<ISessionContext>()
            .Setup(x => x.ImpersonatedUser).Returns("banana_bob");

        var request = RequestUsing(_beginToken);
        object? capturedBody = null;

        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(It.IsAny<string>(), It.IsAny<IQueryApiRequestBody>(), It.IsAny<CancellationToken>()))
            .Callback<string, IQueryApiRequestBody, CancellationToken>((_, body, _) => capturedBody = body)
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteAsync<TransactionBeginner.ResponseBody>(
                request,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryApiResult<TransactionBeginner.ResponseBody>(
                new TransactionBeginner.ResponseBody
                {
                    Transaction = new TransactionBeginner.TransactionInfo { Id = "tx-1" }
                },
                new HttpResponseMessage().Headers));

        UseRealContextTracker();
        var subject = _autoMocker.CreateInstance<TransactionBeginner>();
        await subject.BeginAsync(_writeOptions, TestContext.Current.CancellationToken);

        var body = capturedBody.Should().BeOfType<TransactionBeginner.RequestBody>().Subject;
        body.ImpersonatedUser.Should().Be("banana_bob");
    }

    [Theory]
    [InlineData(AccessMode.Read, "Read")]
    [InlineData(AccessMode.Write, "Write")]
    public async Task BeginAsync_RequestBody_IncludesTheTransactionsAccessMode(AccessMode accessMode, string expected)
    {
        SetupChain();
        UseRealContextTracker();
        var subject = _autoMocker.CreateInstance<TransactionBeginner>();

        await subject.BeginAsync(new TransactionOptions(accessMode, TransactionConfig.Default), TestContext.Current.CancellationToken);

        var body = _capturedBody.Should().BeOfType<TransactionBeginner.RequestBody>().Subject;
        body.AccessMode.Should().Be(expected);
    }

    private async Task<TransactionBeginner.RequestBody> BeginWithAsync(TransactionConfig config)
    {
        SetupChain();
        UseRealContextTracker();
        var subject = _autoMocker.CreateInstance<TransactionBeginner>();

        await subject.BeginAsync(
            new TransactionOptions(AccessMode.Write, config),
            TestContext.Current.CancellationToken);

        return _capturedBody.Should().BeOfType<TransactionBeginner.RequestBody>().Subject;
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(50, 1)]
    [InlineData(1000, 1)]
    [InlineData(1001, 2)]
    [InlineData(5000, 5)]
    public async Task BeginAsync_RequestBody_IncludesTheTimeoutRoundedUpToWholeSeconds(
        int milliseconds,
        int expectedSeconds)
    {
        var config = new TransactionConfig(timeout: TimeSpan.FromMilliseconds(milliseconds));

        var body = await BeginWithAsync(config);

        body.MaxExecutionTime.Should().Be(expectedSeconds);
    }

    [Fact]
    public async Task BeginAsync_RequestBody_ClampsAnUnboundedTimeoutToTheLargestWholeSecondCount()
    {
        var config = new TransactionConfig(timeout: TimeSpan.MaxValue);

        var body = await BeginWithAsync(config);

        body.MaxExecutionTime.Should().Be(int.MaxValue);
    }

    [Fact]
    public async Task BeginAsync_RequestBody_IncludesTheTransactionMetadata()
    {
        var metadata = new Dictionary<string, object> { ["app"] = "tests", ["attempt"] = 3 };

        var body = await BeginWithAsync(new TransactionConfig(metadata));

        body.TxMetadata.Should().NotBeNull();
        body.TxMetadata!.ToDictionary(pair => pair.Key, pair => pair.Value).Should().BeEquivalentTo(metadata);
    }

    [Fact]
    public async Task BeginAsync_RequestBody_CountsTheMetadataValuesForTheMediaVersion()
    {
        var metadata = new Dictionary<string, object> { ["app"] = "tests", ["attempt"] = 3 };

        var body = await BeginWithAsync(new TransactionConfig(metadata));

        body.GetParameterValues().Should().BeEquivalentTo(new object[] { "tests", 3 });
    }

    [Fact]
    public async Task BeginAsync_RequestBody_OmitsTheTimeoutAndMetadata_WhenTheConfigSetsNeither()
    {
        var body = await BeginWithAsync(new TransactionConfig());

        body.MaxExecutionTime.Should().BeNull();
        body.TxMetadata.Should().BeNull();
    }
}
