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
using System.Threading.Tasks;

namespace Neo4j.Driver.Internal;

internal class SessionFactory : ISessionFactory
{
    private readonly ILoggingContextTracker _driverTracker;
    private readonly ILogger _logger;
    private readonly Func<SessionConfig, ILoggingContextTracker, ISessionScope> _scopeFactory;
    private readonly ISessionIdGenerator _sessionIdGenerator;

    public SessionFactory(
        ISessionIdGenerator sessionIdGenerator,
        ILoggingContextTracker driverTracker,
        Func<SessionConfig, ILoggingContextTracker, ISessionScope> scopeFactory,
        ILogger logger)
    {
        _sessionIdGenerator = sessionIdGenerator;
        _driverTracker = driverTracker;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public IInternalAsyncSession CreateSession(SessionConfig config, bool telemetryEnabled)
    {
        var sessionId = _sessionIdGenerator.Generate();
        _logger.LogDebug("Building session scope {sessionId}", sessionId);

        var sessionTracker = _driverTracker.CreateChild();
        sessionTracker.Add("session", sessionId);

        var scope = _scopeFactory(config, sessionTracker);

        var session = scope.Session();
        session.Disposed += GetSessionDisposedHandler(scope);
        return session;
    }

    private static AsyncEventHandler GetSessionDisposedHandler(IDisposable scope)
    {
        return SessionDisposed;

        Task SessionDisposed(object? o, EventArgs eventArgs)
        {
            scope.Dispose();
            return Task.CompletedTask;
        }
    }
}
