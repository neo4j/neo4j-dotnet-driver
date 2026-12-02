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
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.MessageHandling;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiAutoCommitRunnerTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiAutoCommitRunner>();
    private readonly SessionBookmarks _sessionBookmarks = new(SessionConfig.Builder.Build());

    public QueryApiAutoCommitRunnerTests()
    {
        _autoMocker.Use<ISessionBookmarks>(_sessionBookmarks);
    }

    private void SetupChain(QueryApiResultBody? body = null, Neo4jException? failure = null)
    {
        body ??= new QueryApiResultBody();
        var request = new QueryApiRequest(new HttpRequestMessage(), AuthTokens.None);

        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(
                It.IsAny<string>(),
                It.IsAny<IQueryApiRequestBody>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteQueryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QueryApiQueryResult(body, new HttpResponseMessage().Headers, failure));
    }

    [Fact]
    public async Task RunAsync_ReturnsCursor_BuiltFromTheResponseBody()
    {
        var responseBody = new QueryApiResultBody
        {
            Data = new QueryApiDataBody
            {
                Fields = ["name", "age"],
                Values = [[JsonDocument.Parse("\"Alice\"").RootElement, JsonDocument.Parse("30").RootElement]]
            },
            Bookmarks = ["neo4j:bookmark:v1:tx55"]
        };

        SetupChain(responseBody);

        var query = new Query("MATCH (n) RETURN n.name, n.age");
        var expectedCursor = new Mock<IResultCursor>().Object;
        _autoMocker.GetMock<IQueryApiResultCursorBuilder>()
            .Setup(x => x.Build(responseBody, null, query))
            .Returns(expectedCursor);

        var subject = _autoMocker.CreateInstance<QueryApiAutoCommitRunner>();
        var cursor = await subject.RunAsync(query, TransactionConfig.Default, TestContext.Current.CancellationToken);

        cursor.Should().BeSameAs(expectedCursor);
    }

    [Fact]
    public async Task RunAsync_UpdatesSessionBookmarks_WithServerBookmarks()
    {
        // Spec: auto-commit response bookmarks must be applied to the session's tracker for causal chaining
        SetupChain(new QueryApiResultBody { Bookmarks = ["neo4j:bookmark:v1:tx55"] });
        _autoMocker.GetMock<IQueryApiResultCursorBuilder>()
            .Setup(x => x.Build(It.IsAny<QueryApiResultBody>(), It.IsAny<IResponsePipelineError?>(), It.IsAny<Query>()))
            .Returns(new Mock<IResultCursor>().Object);

        var subject = _autoMocker.CreateInstance<QueryApiAutoCommitRunner>();
        await subject.RunAsync(new Query("RETURN 1"), TransactionConfig.Default, TestContext.Current.CancellationToken);

        _sessionBookmarks.GetCurrentBookmarks()!.Values.Should().Equal("neo4j:bookmark:v1:tx55");
    }

    [Fact]
    public async Task RunAsync_IncludesCurrentBookmarks_FromTracker_InRequest()
    {
        // Spec: current session bookmarks must be forwarded in the request for causal consistency
        await _sessionBookmarks.UpdateBookmarksAsync(["existing-bookmark"]);

        object? capturedBody = null;
        var request = new QueryApiRequest(new HttpRequestMessage(), AuthTokens.None);
        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(
                It.IsAny<string>(),
                It.IsAny<IQueryApiRequestBody>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, IQueryApiRequestBody, CancellationToken>((_, body, _) => capturedBody = body)
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteQueryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new QueryApiQueryResult(new QueryApiResultBody(), new HttpResponseMessage().Headers, null));

        _autoMocker.GetMock<IQueryApiResultCursorBuilder>()
            .Setup(x => x.Build(It.IsAny<QueryApiResultBody>(), It.IsAny<IResponsePipelineError?>(), It.IsAny<Query>()))
            .Returns(new Mock<IResultCursor>().Object);

        var subject = _autoMocker.CreateInstance<QueryApiAutoCommitRunner>();
        await subject.RunAsync(new Query("RETURN 1"), TransactionConfig.Default, TestContext.Current.CancellationToken);

        var body = capturedBody.Should().BeOfType<QueryApiAutoCommitRequest>().Subject;
        body.Bookmarks.Should().Equal("existing-bookmark");
    }

    [Fact]
    public async Task RunAsync_Throws_WhenExecuteAsyncThrows()
    {
        var request = new QueryApiRequest(new HttpRequestMessage(), AuthTokens.None);

        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(
                It.IsAny<string>(),
                It.IsAny<IQueryApiRequestBody>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteQueryAsync(request, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceUnavailableException("HTTP 503"));

        var subject = _autoMocker.CreateInstance<QueryApiAutoCommitRunner>();
        var act = () => subject.RunAsync(new Query("RETURN 1"), TransactionConfig.Default, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ServiceUnavailableException>();
    }

    [Fact]
    public async Task RunAsync_RequestBody_IncludesImpersonatedUserAndAccessMode_FromSessionContext()
    {
        _autoMocker.GetMock<ISessionContext>()
            .Setup(x => x.ImpersonatedUser)
            .Returns("banana_bob");

        _autoMocker.GetMock<ISessionContext>()
            .Setup(x => x.AccessMode)
            .Returns(AccessMode.Read);

        var request = new QueryApiRequest(new HttpRequestMessage(), AuthTokens.None);
        object? capturedBody = null;

        _autoMocker.GetMock<IQueryApiRequestBuilder>()
            .Setup(x => x.PostAsync(
                It.IsAny<string>(),
                It.IsAny<IQueryApiRequestBody>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, IQueryApiRequestBody, CancellationToken>((_, body, _) => capturedBody = body)
            .ReturnsAsync(request);

        _autoMocker.GetMock<IQueryApiClient>()
            .Setup(x => x.ExecuteQueryAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new QueryApiQueryResult(new QueryApiResultBody(), new HttpResponseMessage().Headers, null));

        _autoMocker.GetMock<IQueryApiResultCursorBuilder>()
            .Setup(x => x.Build(It.IsAny<QueryApiResultBody>(), It.IsAny<IResponsePipelineError?>(), It.IsAny<Query>()))
            .Returns(new Mock<IResultCursor>().Object);

        var subject = _autoMocker.CreateInstance<QueryApiAutoCommitRunner>();
        await subject.RunAsync(new Query("RETURN 1"), TransactionConfig.Default, TestContext.Current.CancellationToken);

        var body = capturedBody.Should().BeOfType<QueryApiAutoCommitRequest>().Subject;
        body.ImpersonatedUser.Should().Be("banana_bob");
        body.AccessMode.Should().Be("Read");
    }

    [Fact]
    public async Task RunAsync_PassesADeferredFailure_ToTheCursor()
    {
        var failure = new ClientException("Neo.ClientError.Statement.ArithmeticError", "/ by zero");
        SetupChain(new QueryApiResultBody { Data = new QueryApiDataBody { Fields = ["n"] } }, failure);

        var expectedCursor = new Mock<IResultCursor>().Object;
        _autoMocker.GetMock<IQueryApiResultCursorBuilder>()
            .Setup(x => x.Build(
                It.IsAny<QueryApiResultBody>(),
                It.Is<IResponsePipelineError>(e => e.Exception == failure),
                It.IsAny<Query>()))
            .Returns(expectedCursor);

        var subject = _autoMocker.CreateInstance<QueryApiAutoCommitRunner>();
        var cursor = await subject.RunAsync(new Query("RETURN 1/0 AS n"), TransactionConfig.Default, TestContext.Current.CancellationToken);

        cursor.Should().BeSameAs(expectedCursor);
    }

    [Fact]
    public async Task RunAsync_KeepsTheSessionsBookmarks_WhenTheRunFailed()
    {
        await _sessionBookmarks.UpdateBookmarksAsync(["neo4j:bookmark:v1:tx54"]);
        var failure = new ClientException("Neo.ClientError.Statement.SyntaxError", "Invalid input");
        SetupChain(
            new QueryApiResultBody
            {
                Errors = [new QueryApiErrorBody("Neo.ClientError.Statement.SyntaxError", "Invalid input")]
            },
            failure);
        _autoMocker.GetMock<IQueryApiResultCursorBuilder>()
            .Setup(x => x.Build(It.IsAny<QueryApiResultBody>(), It.IsAny<IResponsePipelineError?>(), It.IsAny<Query>()))
            .Returns(new Mock<IResultCursor>().Object);
        var subject = _autoMocker.CreateInstance<QueryApiAutoCommitRunner>();

        await subject.RunAsync(new Query("Invalid"), TransactionConfig.Default, TestContext.Current.CancellationToken);

        _sessionBookmarks.GetCurrentBookmarks()!.Values.Should().Equal("neo4j:bookmark:v1:tx54");
    }
}
