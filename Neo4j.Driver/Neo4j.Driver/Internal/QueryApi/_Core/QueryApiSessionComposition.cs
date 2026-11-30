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

namespace Neo4j.Driver.Internal.QueryApi;


internal partial class QueryApiSessionComposition : ISessionScope, ITransactionScope
{
    [SuppressMessage("ReSharper", "UnusedMember.Local", Justification = "Used to setup DI")]
    private static void Setup()
    {
        DI.Setup(nameof(QueryApiSessionComposition))
            .Hint(Hint.Resolve, "Off")
            .DependsOn(SharedBindings.Name)
            .DependsOn(SharedSessionBindings.Name)
            .DependsOn(QueryApiCommonBindings.Name)
            .Arg<SessionConfig>("sessionConfig")
            .Arg<ILoggingContextTracker>("sessionTracker")
            .Arg<IQueryApiSharedDriverServices>("driver")

            .Bind<IQueryApiDatabase>().To<QueryApiDatabase>()
            .Bind<IQueryApiAuthTokenSource>().To<QueryApiAuthTokenSource>()
            .Bind<IQueryApiAuthHeaderWriter>().To<QueryApiAuthHeaderWriter>()
            .Bind<IQueryApiClient>().To<QueryApiClient>()
            .Bind<IQueryApiRequestBuilder>().To<QueryApiRequestBuilder>()
            .Bind<IQueryApiRequestHeaderWriter>().To<QueryApiRequestHeaderWriter>()
            .Bind<IQueryApiResultCursorBuilder>().To<QueryApiResultCursorBuilder>()
            .Bind<IQueryApiResultSummaryFactory>().To<QueryApiResultSummaryFactory>()

            .Bind<IAutoCommitRunner>().To<QueryApiAutoCommitRunner>()
            .Bind<ITransactionScope>().To((QueryApiSessionComposition c) => new QueryApiSessionComposition(c))

            .Root<IInternalAsyncSession>("Session", kind: RootKinds.Public | RootKinds.Method)

            .Bind<IQueryApiTransactionContextTracker>().As(Scoped).To<QueryApiTransactionContextTracker>()
            .Bind<IQueryApiClusterAffinity>().To<QueryApiClusterAffinity>()
            .Bind<ITransactionBeginner>().To<QueryApiTransactionBeginner>()
            .Bind<ITransactionCommitter>().To<QueryApiTransactionCommitter>()
            .Bind<ITransactionRollbacker>().To<QueryApiTransactionRollbacker>()
            .Bind<ITransactionRunner>().To<QueryApiTransactionRunner>()

            .Root<IScopedTransaction>("Transaction", kind: RootKinds.Public | RootKinds.Method);
    }
}
