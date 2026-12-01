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

namespace Neo4j.Driver.Internal.Auth;

internal class ServerCertificateValidator : IServerCertificateValidator
{
    private readonly INeo4jLogger _logger;
    private readonly TrustManager _trustManager;
    private readonly IInternalX509CertificateLoader _certificateLoader;

    public ServerCertificateValidator(
        INeo4jLogger logger,
        TrustManager trustManager,
        IInternalX509CertificateLoader certificateLoader)
    {
        _logger = logger;
        _trustManager = trustManager;
        _certificateLoader = certificateLoader;
    }

    public bool ValidateServerCertificate(
        Uri uri,
        X509Certificate certificate,
        X509Chain chain,
        SslPolicyErrors errors)
    {
        if (errors.HasFlag(SslPolicyErrors.RemoteCertificateNotAvailable))
        {
            _logger?.Error(null, $"{GetType().Name}: Certificate not available.");
            return false;
        }

        var certData = certificate.Export(X509ContentType.Cert);
        var trust = _trustManager.ValidateServerCertificate(
            uri,
            _certificateLoader.LoadCertificate(certData),
            chain,
            errors);

        if (trust)
        {
            _logger?.Debug("Trust is established, resuming connection.");
        }
        else
        {
            _logger?.Error(null, "Trust not established, aborting communication.");
        }

        return trust;
    }
}
