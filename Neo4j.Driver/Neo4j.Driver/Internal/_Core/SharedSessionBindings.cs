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

using System.Diagnostics.CodeAnalysis;
using Pure.DI;
using static Pure.DI.Lifetime;

namespace Neo4j.Driver.Internal;

internal static class SharedSessionBindings
{
    internal const string Name = "Neo4j.Driver.Internal.SharedSessionBindings";

    [SuppressMessage("ReSharper", "UnusedMember.Local", Justification = "Used to setup DI")]
    private static void Setup()
    {
        DI.Setup(Name, CompositionKind.Internal)
            .Bind<IAsyncRetryLogic>().To((Config config, ILogger logger) => new AsyncRetryLogic(config.MaxTransactionRetryTime, logger))
            .Bind<ISessionContext>().As(Singleton).To<SessionContext>()
            .Bind<ISecurityExceptionNotifier>().To<SecurityExceptionNotifier>()
            .Bind<ISessionBookmarks>().As(Singleton).To<SessionBookmarks>()
            .Bind<TransactionConfigBuilder>()
            .To((Config c) => new TransactionConfigBuilder(c.Neo4JLogger, new TransactionConfig()))
            .Bind<ITransactionFactory>().To<TransactionFactory>()
            .Bind<IInternalAsyncSession>().To<ScopedSession>()
            .Bind<ITransactionLifecycle>().As(Scoped).To<TransactionLifecycle>()
            .Bind<IScopedTransaction>().To<ScopedTransaction>();
    }
}
