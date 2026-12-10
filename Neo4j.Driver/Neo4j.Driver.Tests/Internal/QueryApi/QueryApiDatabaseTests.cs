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

using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiDatabaseTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiDatabase>();

    private QueryApiDatabase DatabaseNamed(string? database)
    {
        _autoMocker.GetMock<ISessionContext>()
            .SetupGet(x => x.Database)
            .Returns(database);

        return _autoMocker.CreateInstance<QueryApiDatabase>();
    }

    [Theory]
    [InlineData("aaa")]
    [InlineData("aaaaa")]
    [InlineData("-----")]
    [InlineData(".....")]
    [InlineData("a-.AzZ")]
    [InlineData("AabcdefghijklmnopqrstuvwxyzZ")]
    [InlineData("aABCDEFGHIJKLMNOPQRSTUVWXYZz")]
    public void GetName_ReturnsTheConfiguredName_WhenTheQueryApiAcceptsIt(string database)
    {
        var subject = DatabaseNamed(database);

        var result = subject.GetName();

        result.Should().Be(database);
    }

    [Theory]
    [InlineData("aa_aa")]
    [InlineData("aa/aa")]
    [InlineData("aa~aa")]
    [InlineData("aa,aa")]
    [InlineData("aa;aa")]
    [InlineData("aa=aa")]
    [InlineData("aa+aa")]
    [InlineData("aa?aa")]
    [InlineData("aa!aa")]
    [InlineData("aa'aa")]
    [InlineData("aa\"aa")]
    [InlineData("aa`aa")]
    [InlineData("aa%61aa")]
    [InlineData("aa\\aa")]
    [InlineData("aa aa")]
    [InlineData("aa🔥aa")]
    [InlineData("aaäaa")]
    [InlineData("aa")]
    [InlineData("a")]
    public void GetName_Throws_AnErrorNamingTheDatabase_WhenTheQueryApiDoesNotAcceptIt(string database)
    {
        var subject = DatabaseNamed(database);

        var act = () => subject.GetName();

        var thrown = act.Should().Throw<ClientException>().Which;
        thrown.Message.Should().Contain("Query API");
        thrown.Message.Should().Contain("database name");
        thrown.Message.Should().Contain(database);
    }

    [Theory]
    [InlineData("aa\naa")]
    [InlineData("aa\taa")]
    [InlineData("aa\0aa")]
    [InlineData("aaa\n")]
    public void GetName_Throws_WhenTheNameContainsAControlCharacter(string database)
    {
        var subject = DatabaseNamed(database);

        var act = () => subject.GetName();

        var thrown = act.Should().Throw<ClientException>().Which;
        thrown.Message.Should().Contain("Query API");
        thrown.Message.Should().Contain("database name");
    }

    [Fact]
    public void GetName_Throws_WhenNoDatabaseIsConfigured()
    {
        var subject = DatabaseNamed(null);

        var act = () => subject.GetName();

        var thrown = act.Should().Throw<ClientException>().Which;
        thrown.Message.Should().Contain("Query API");
        thrown.Message.Should().Contain("database name");
    }
}
