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
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Threading.Tasks;
using Neo4j.Driver.Internal.Routing;
using Neo4j.Driver.Internal.Auth;
using Pure.DI;
using static Pure.DI.Lifetime;

namespace Neo4j.Driver.Internal.QueryApi;

internal interface IQueryApiSharedDriverServices
{
    [Export] ILoggerFactory LoggerFactory();
    [Export] IAuthTokenManager AuthTokenManager();
    [Export] IDriverUri DriverUri();
    [Export] Config DriverConfig();
    [Export] IQueryApiHttpTransport HttpTransport();
    [Export] IServerInfo ServerInfo();
    [Export] IServerDiscovery ServerDiscovery();
}

internal partial class QueryApiDriverComposition : IProtocolAdapter, IQueryApiSharedDriverServices
{
    public IInternalAsyncSession CreateSession(SessionConfig config, bool reactive, bool telemetryEnabled)
    {
        return ProtocolAdapter().CreateSession(config, reactive, telemetryEnabled);
    }

    public Task<bool> SupportsMultiDbAsync()
    {
        return ProtocolAdapter().SupportsMultiDbAsync();
    }

    public Task<bool> SupportsReAuthAsync()
    {
        return ProtocolAdapter().SupportsReAuthAsync();
    }

    public IRoutingTable GetRoutingTable(string database)
    {
        return ProtocolAdapter().GetRoutingTable(database);
    }

    public Task<IRoutingTable> ForceRoutingTableUpdateAsync(string database, Bookmarks bookmarks)
    {
        return ProtocolAdapter().ForceRoutingTableUpdateAsync(database, bookmarks);
    }

    public Task<IServerInfo> VerifyConnectivityAndGetInfoAsync()
    {
        return ProtocolAdapter().VerifyConnectivityAndGetInfoAsync();
    }

    public Task<bool> VerifyAuthenticationAsync(IAuthToken authToken)
    {
        return ProtocolAdapter().VerifyAuthenticationAsync(authToken);
    }

    [SuppressMessage("ReSharper", "UnusedMember.Local", Justification = "Used to setup DI")]
    private static void Setup()
    {
        DI.Setup(nameof(QueryApiDriverComposition))
            .Hint(Hint.Resolve, "Off")
            .DependsOn(SharedBindings.Name)
            .DependsOn(SharedDriverBindings.Name)
            .DependsOn(QueryApiCommonBindings.Name)
            .Arg<DriverContext>("driverContext")

            .Bind<IQueryApiSharedDriverServices>().To((QueryApiDriverComposition c) => c)

            .Bind<IServerInfo>().Bind<IServerAgentWriter>().As(Singleton).To<QueryApiServerInfo>()

            .Bind<IConnectivityVerifier>().To<QueryApiConnectivityVerifier>()
            .Bind<IServerDiscovery>().As(Singleton).To<ServerDiscovery>()
            .Bind<EncryptionManager>().To((DriverContext c) => c.EncryptionManager)
            .Bind<TrustManager>().To((DriverContext c) => c.EncryptionManager.TrustManager)
            .Bind<IInternalX509CertificateLoader>().To<InternalX509CertificateLoader>()
            .Bind<IServerCertificateValidator>().To<ServerCertificateValidator>()
            .Bind<IQueryApiPlainHttpSecurity>().To<QueryApiPlainHttpSecurity>()
            .Bind<IQueryApiTlsHttpSecurity>().To<QueryApiTlsHttpSecurity>()
            .Bind<IQueryApiHttpSecuritySelector>().To<QueryApiHttpSecuritySelector>()
            .Bind<IQueryApiHttpSecurity>().To((IQueryApiHttpSecuritySelector selector) => selector.Select())
            .Bind<IQueryApiHttpHandlerFactory>().To<QueryApiHttpHandlerFactory>()
            .Bind<IQueryApiHttpClientFactory>().To<QueryApiHttpClientFactory>()
            .Bind<HttpClient>().As(Singleton).To((IQueryApiHttpClientFactory f) => f.CreateClient())
            .Bind<IQueryApiHttpTransport>().As(Singleton).To<QueryApiHttpTransport>()
            .Bind<Func<SessionConfig, ILoggingContextTracker, ISessionScope>>()
            .To<Func<SessionConfig, ILoggingContextTracker, ISessionScope>>(
                ctx =>
                {
                    ctx.Inject<IQueryApiSharedDriverServices>(out var driver);
                    return (config, tracker) => new QueryApiSessionComposition(config, tracker, driver);
                })

            .Bind<IQueryApiProtocolAdapter>().As(Singleton).To<QueryApiProtocolAdapter>()
            .Root<IQueryApiProtocolAdapter>("ProtocolAdapter", kind: RootKinds.Private | RootKinds.Method)
            .Root<ILoggerFactory>("LoggerFactory", kind: RootKinds.Public | RootKinds.Method)
            .Root<IAuthTokenManager>("AuthTokenManager", kind: RootKinds.Public | RootKinds.Method)
            .Root<IDriverUri>("DriverUri", kind: RootKinds.Public | RootKinds.Method)
            .Root<Config>("DriverConfig", kind: RootKinds.Public | RootKinds.Method)
            .Root<IQueryApiHttpTransport>("HttpTransport", kind: RootKinds.Public | RootKinds.Method)
            .Root<IServerInfo>("ServerInfo", kind: RootKinds.Public | RootKinds.Method)
            .Root<IServerDiscovery>("ServerDiscovery", kind: RootKinds.Public | RootKinds.Method);
    }
}
