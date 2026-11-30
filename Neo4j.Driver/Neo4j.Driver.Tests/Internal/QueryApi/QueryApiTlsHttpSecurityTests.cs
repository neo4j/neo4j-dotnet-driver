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
using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal;
using Neo4j.Driver.Internal.Auth;
using Neo4j.Driver.Internal.QueryApi;
using Neo4j.Driver.Tests.Internal.Core;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiTlsHttpSecurityTests
{
    private static readonly Uri DriverUri = new("https://localhost:7473");
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<QueryApiTlsHttpSecurity>();

    private SslClientAuthenticationOptions Apply(Action<ConfigBuilder>? config = null)
    {
        var builder = new ConfigBuilder(new Config());
        config?.Invoke(builder);
        _autoMocker.Use(builder.Build());
        _autoMocker.GetMock<IDriverUri>().Setup(x => x.InitialUri).Returns(DriverUri);
        var security = _autoMocker.CreateInstance<QueryApiTlsHttpSecurity>();
        using var handler = new SocketsHttpHandler();

        security.Apply(handler);

        return handler.SslOptions;
    }

    [Fact]
    public void Apply_EnablesTheConfiguredTlsVersion()
    {
        var options = Apply(builder => builder.WithTls13());

        options.EnabledSslProtocols.Should().Be(SslProtocols.Tls13);
    }

    [Fact]
    public void Apply_TrustsTheServer_AsTheValidatorDecidesForTheDriverUri()
    {
        using var certificate = LoopbackHttpServer.SelfSignedCertificate("CN=server");
        using var chain = new X509Chain();
        _autoMocker.GetMock<IServerCertificateValidator>()
            .Setup(x => x.ValidateServerCertificate(DriverUri, certificate, chain, SslPolicyErrors.None))
            .Returns(true);
        var options = Apply();

        var trusted = options.RemoteCertificateValidationCallback!(this, certificate, chain, SslPolicyErrors.None);

        trusted.Should().BeTrue();
    }

    [Fact]
    public void Apply_PresentsTheCertificateFromTheClientCertificateProvider()
    {
        using var certificate = LoopbackHttpServer.SelfSignedCertificate("CN=client");
        var provider = new Mock<IClientCertificateProvider>();
        provider.Setup(x => x.GetCertificateAsync()).Returns(new ValueTask<X509Certificate>(certificate));
        var options = Apply(builder => builder.WithClientCertificateProvider(provider.Object));

        var presented = options.LocalCertificateSelectionCallback!(
            this, "localhost", new X509CertificateCollection(), null, []);

        presented.Should().BeSameAs(certificate);
    }

    [Fact]
    public void Apply_PresentsNoClientCertificate_WithoutAClientCertificateProvider()
    {
        var options = Apply();

        options.LocalCertificateSelectionCallback.Should().BeNull();
    }
}
