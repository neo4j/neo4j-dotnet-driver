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

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiBeginRequestTests
{
    private static QueryApiBeginRequest BeginWith(
        TransactionConfig? config = null,
        string[]? bookmarks = null,
        string? impersonatedUser = null,
        AccessMode accessMode = AccessMode.Write)
    {
        return new QueryApiBeginRequest(
            bookmarks ?? [],
            impersonatedUser,
            accessMode,
            config ?? TransactionConfig.Default);
    }

    [Theory]
    [InlineData(AccessMode.Read, "Read")]
    [InlineData(AccessMode.Write, "Write")]
    public void MapsTheAccessMode(AccessMode accessMode, string expected)
    {
        var request = BeginWith(accessMode: accessMode);

        request.AccessMode.Should().Be(expected);
    }

    [Fact]
    public void CarriesTheBookmarksAndTheImpersonatedUser()
    {
        var request = BeginWith(bookmarks: ["bm-1", "bm-2"], impersonatedUser: "banana_bob");

        request.Bookmarks.Should().Equal("bm-1", "bm-2");
        request.ImpersonatedUser.Should().Be("banana_bob");
    }

    [Fact]
    public void OmitsTheBookmarks_WhenThereAreNone()
    {
        var request = BeginWith(bookmarks: []);

        request.Bookmarks.Should().BeNull();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(50, 1)]
    [InlineData(1000, 1)]
    [InlineData(1001, 2)]
    [InlineData(5000, 5)]
    public void RoundsTheTimeoutUpToWholeSeconds(int milliseconds, int expectedSeconds)
    {
        var request = BeginWith(new TransactionConfig(timeout: TimeSpan.FromMilliseconds(milliseconds)));

        request.MaxExecutionTime.Should().Be(expectedSeconds);
    }

    [Fact]
    public void ClampsAnUnboundedTimeoutToTheLargestWholeSecondCount()
    {
        var request = BeginWith(new TransactionConfig(timeout: TimeSpan.MaxValue));

        request.MaxExecutionTime.Should().Be(int.MaxValue);
    }

    [Fact]
    public void CarriesTheTransactionMetadata()
    {
        var metadata = new Dictionary<string, object> { ["app"] = "tests", ["attempt"] = 3 };

        var request = BeginWith(new TransactionConfig(metadata));

        request.TxMetadata.Should().NotBeNull();
        request.TxMetadata!.ToDictionary(pair => pair.Key, pair => pair.Value).Should().BeEquivalentTo(metadata);
    }

    [Fact]
    public void CountsTheMetadataValuesForTheMediaVersion()
    {
        var metadata = new Dictionary<string, object> { ["app"] = "tests", ["attempt"] = 3 };

        var request = BeginWith(new TransactionConfig(metadata));

        request.GetParameterValues().Should().BeEquivalentTo(new object[] { "tests", 3 });
    }

    [Fact]
    public void OmitsTheTimeoutAndMetadata_WhenTheConfigSetsNeither()
    {
        var request = BeginWith(new TransactionConfig());

        request.MaxExecutionTime.Should().BeNull();
        request.TxMetadata.Should().BeNull();
    }
}
