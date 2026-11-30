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
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.Core;

public class SessionFactoryTests
{
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<SessionFactory>();
    private readonly SessionConfig _config = new();
    private readonly Mock<IInternalAsyncSession> _session = new();
    private readonly Mock<ISessionScope> _sessionScope = new();
    private readonly LoggingContextTracker _sessionTracker = new();
    private ILoggingContextTracker? _trackerGivenToScope;

    public SessionFactoryTests()
    {
        _autoMocker.GetMock<ILoggingContextTracker>()
            .Setup(t => t.CreateChild())
            .Returns(_sessionTracker);

        _autoMocker.GetMock<ISessionIdGenerator>()
            .Setup(g => g.Generate())
            .Returns("session-1");

        _sessionScope.Setup(s => s.Session()).Returns(_session.Object);

        _autoMocker.Use<Func<SessionConfig, ILoggingContextTracker, ISessionScope>>(CreateScope);
    }

    private ISessionScope CreateScope(SessionConfig config, ILoggingContextTracker tracker)
    {
        _trackerGivenToScope = tracker;
        return _sessionScope.Object;
    }

    [Fact]
    public void CreateSession_ReturnsTheSessionFromTheSessionScope()
    {
        var subject = _autoMocker.CreateInstance<SessionFactory>();

        var session = subject.CreateSession(_config, false);

        session.Should().BeSameAs(_session.Object);
    }

    [Fact]
    public void CreateSession_GivesTheScopeATrackerCarryingTheSessionId()
    {
        var subject = _autoMocker.CreateInstance<SessionFactory>();

        subject.CreateSession(_config, false);

        _trackerGivenToScope.Should().BeSameAs(_sessionTracker);
        _sessionTracker.Contexts.Should().ContainSingle(c => c.Key == "session" && Equals(c.Value, "session-1"));
    }

    [Fact]
    public void DisposingTheSession_DisposesTheSessionScope()
    {
        var subject = _autoMocker.CreateInstance<SessionFactory>();
        subject.CreateSession(_config, false);

        _session.Raise(s => s.Disposed += null, _session.Object, EventArgs.Empty);

        _sessionScope.Verify(s => s.Dispose(), Times.Once);
    }
}
