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
using System.Linq;
using System.Net.Http;
using System.Text;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiAuthHeaderWriterTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiAuthHeaderWriter>();

    [Fact]
    public void Apply_SetsBasicAuthorizationHeader_UsingEncoder()
    {
        var request = new HttpRequestMessage();
        _autoMocker.GetMock<IBase64Codec>()
            .Setup(c => c.Encode(It.Is<byte[]>(b => b.SequenceEqual(Encoding.UTF8.GetBytes("alice:s3cret")))))
            .Returns("encoded");
        var subject = _autoMocker.CreateInstance<QueryApiAuthHeaderWriter>();

        subject.Apply(request, AuthTokens.Basic("alice", "s3cret"));

        request.Headers.Authorization!.Scheme.Should().Be("Basic");
        request.Headers.Authorization.Parameter.Should().Be("encoded");
    }

    [Fact]
    public void Apply_SetsBearerAuthorizationHeader_WithTheTokenUnchanged()
    {
        var request = new HttpRequestMessage();
        var subject = _autoMocker.CreateInstance<QueryApiAuthHeaderWriter>();

        subject.Apply(request, AuthTokens.Bearer("my-jwt-token"));

        request.Headers.Authorization!.Scheme.Should().Be("Bearer");
        request.Headers.Authorization.Parameter.Should().Be("my-jwt-token");
    }

    [Fact]
    public void Apply_SetsNoAuthorizationHeader_WhenSchemeIsNone()
    {
        var request = new HttpRequestMessage();
        var subject = _autoMocker.CreateInstance<QueryApiAuthHeaderWriter>();

        subject.Apply(request, AuthTokens.None);

        request.Headers.Authorization.Should().BeNull();
    }

    [Fact]
    public void Apply_Throws_WhenSchemeIsNotSupportedByQueryApi()
    {
        var subject = _autoMocker.CreateInstance<QueryApiAuthHeaderWriter>();

        var act = () => subject.Apply(new HttpRequestMessage(), AuthTokens.Kerberos("ticket"));

        act.Should().Throw<NotSupportedException>();
    }
}
