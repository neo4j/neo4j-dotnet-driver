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
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using FluentAssertions;
using Moq;
using Moq.AutoMock;
using Neo4j.Driver.Internal.Auth;
using Neo4j.Driver.Tests.Internal.Core;
using Neo4j.Driver.Tests.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Connector;

public class ServerCertificateValidatorTests
{
    private static readonly Uri ServerUri = new("bolt://localhost:7687");
    private readonly AutoMocker _autoMocker = AutoMocker.ForTesting<ServerCertificateValidator>();

    public ServerCertificateValidatorTests()
    {
        var realLoader = new InternalX509CertificateLoader();
        _autoMocker.GetMock<IInternalX509CertificateLoader>()
            .Setup(x => x.LoadCertificate(It.IsAny<byte[]>()))
            .Returns((byte[] rawData) => realLoader.LoadCertificate(rawData));
    }

    private bool Validate(X509Certificate certificate, SslPolicyErrors errors)
    {
        var validator = _autoMocker.CreateInstance<ServerCertificateValidator>();
        using var chain = new X509Chain();

        return validator.ValidateServerCertificate(ServerUri, certificate, chain, errors);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValidateServerCertificate_ReturnsWhatTheTrustManagerDecides(bool trusted)
    {
        using var certificate = LoopbackHttpServer.SelfSignedCertificate("CN=server");
        _autoMocker.GetMock<TrustManager>()
            .Setup(
                x => x.ValidateServerCertificate(
                    ServerUri,
                    It.Is<X509Certificate2>(c => c.Subject == "CN=server"),
                    It.IsAny<X509Chain>(),
                    SslPolicyErrors.None))
            .Returns(trusted);

        var result = Validate(certificate, SslPolicyErrors.None);

        result.Should().Be(trusted);
    }

    [Fact]
    public void ValidateServerCertificate_WhenNoCertificateIsAvailable_DoesNotTrustTheServer()
    {
        using var certificate = LoopbackHttpServer.SelfSignedCertificate("CN=server");
        _autoMocker.GetMock<TrustManager>()
            .Setup(
                x => x.ValidateServerCertificate(
                    It.IsAny<Uri>(),
                    It.IsAny<X509Certificate2>(),
                    It.IsAny<X509Chain>(),
                    It.IsAny<SslPolicyErrors>()))
            .Returns(true);

        var result = Validate(certificate, SslPolicyErrors.RemoteCertificateNotAvailable);

        result.Should().BeFalse();
    }

    [Fact]
    public void ValidateServerCertificate_ChecksTheCertificateTheLoaderProduces()
    {
        using var presented = LoopbackHttpServer.SelfSignedCertificate("CN=presented");
        using var loaded = LoopbackHttpServer.SelfSignedCertificate("CN=loaded");
        _autoMocker.GetMock<IInternalX509CertificateLoader>()
            .Setup(x => x.LoadCertificate(It.IsAny<byte[]>()))
            .Returns(loaded);
        _autoMocker.GetMock<TrustManager>()
            .Setup(
                x => x.ValidateServerCertificate(
                    ServerUri,
                    It.Is<X509Certificate2>(c => c.Subject == "CN=loaded"),
                    It.IsAny<X509Chain>(),
                    SslPolicyErrors.None))
            .Returns(true);

        var result = Validate(presented, SslPolicyErrors.None);

        result.Should().BeTrue();
    }
}
