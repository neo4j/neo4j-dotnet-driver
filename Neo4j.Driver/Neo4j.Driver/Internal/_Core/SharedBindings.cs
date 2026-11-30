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
using Neo4j.Driver.Internal.ExceptionHandling;
using Neo4j.Driver.Internal.GqlCompliance;
using Pure.DI;

namespace Neo4j.Driver.Internal;

internal static class SharedBindings
{
    internal const string Name = "Neo4j.Driver.Internal.SharedBindings";

    [SuppressMessage("ReSharper", "UnusedMember.Local", Justification = "Used to setup DI")]
    private static void Setup()
    {
        DI.Setup(Name, CompositionKind.Internal)
            .Bind<IDriverUri>().To((DriverContext c) => c)
            .Bind<ILogger>()
            .To(
                ctx =>
                {
                    ctx.Inject<ILoggerFactory>(out var loggerFactory);
                    ctx.Inject<ILoggingContextTracker>(out var tracker);
                    return loggerFactory.GetLoggerForType(ctx.ConsumerType, tracker);
                })
            .Bind<INeo4jExceptionFactory>().To<Neo4jExceptionFactory>()
            .Bind<IGqlErrorDefaults>().To<GqlErrorDefaults>();
    }
}
