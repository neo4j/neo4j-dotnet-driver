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
using FluentAssertions;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiHttpSecuritySelectorTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiHttpSecuritySelector>();

    private IQueryApiHttpSecurity SelectFor(string uri)
    {
        _autoMocker.Use(TestDriverContext.With(new Uri(uri)).EncryptionManager);
        var selector = _autoMocker.CreateInstance<QueryApiHttpSecuritySelector>();

        return selector.Select();
    }

    [Fact]
    public void Select_ForPlainHttp_ReturnsThePlainStrategy()
    {
        var security = SelectFor("http://localhost:7474");

        security.Should().BeSameAs(_autoMocker.Get<IQueryApiPlainHttpSecurity>());
    }

    [Fact]
    public void Select_ForHttps_ReturnsTheTlsStrategy()
    {
        var security = SelectFor("https://localhost:7473");

        security.Should().BeSameAs(_autoMocker.Get<IQueryApiTlsHttpSecurity>());
    }
}
