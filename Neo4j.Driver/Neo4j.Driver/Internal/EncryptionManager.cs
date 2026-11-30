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

using System;
using Neo4j.Driver.Internal.Connector.Trust;
using Neo4j.Driver.Internal.Util;

namespace Neo4j.Driver.Internal;

/// <summary>Manages how the driver will establish (encrypted) connections with the server.</summary>
internal class EncryptionManager
{
    public EncryptionManager(bool useTls, TrustManager trustManager)
    {
        UseTls = useTls;
        TrustManager = trustManager;
    }

    public bool UseTls { get; }
    public TrustManager TrustManager { get; }

    public static EncryptionManager Create(
        Uri uri,
        EncryptionLevel? level,
        TrustManager trustManager,
        INeo4jLogger neo4JLogger)
    {
        var configured = level.HasValue || trustManager != null;
        if (configured)
        {
            if (Neo4jUri.IsSimpleUriScheme(uri))
            {
                return CreateFromConfig(level, trustManager, neo4JLogger);
            }

            if (DiffersFromDefaultConfig(level, trustManager))
            {
                throw new ArgumentException(
                    "The uri scheme and driver configuration specify conflicting encryption and trust settings. " +
                    $"uri scheme = {uri.Scheme}, encryption = {level}, trust = {trustManager}");
            }
        }

        return CreateFromUriScheme(uri, neo4JLogger);
    }

    public static EncryptionManager CreateForHttp(Uri uri, Config config)
    {
        if (config.TlsNegotiator != null)
        {
            throw new NotSupportedException(
                "A TlsNegotiator is not supported by the Query API over http or https.");
        }

        if (uri.Scheme == "https")
        {
            return CreateFromConfig(EncryptionLevel.Encrypted, config.TrustManager, config.Neo4JLogger);
        }

        if (config.NullableEncryptionLevel == EncryptionLevel.Encrypted || config.TrustManager != null)
        {
            throw new ArgumentException(
                "The uri scheme and driver configuration specify conflicting encryption and trust settings. " +
                $"uri scheme = {uri.Scheme}, encryption = {config.NullableEncryptionLevel}, " +
                $"trust = {config.TrustManager}");
        }

        return new EncryptionManager(false, null);
    }

    private static EncryptionManager CreateFromUriScheme(Uri uri, INeo4jLogger neo4JLogger)
    {
        // let the uri scheme to decide
        return Neo4jUri.ParseUriSchemeToEncryptionManager(uri, neo4JLogger);
    }

    private static bool DiffersFromDefaultConfig(EncryptionLevel? level, TrustManager trustManager)
    {
        return ParseEncrypted(level) || !IsDefaultTrust(trustManager);
    }

    private static bool IsDefaultTrust(TrustManager trustManager)
    {
        return trustManager is null || (trustManager is ChainTrustManager chainTrust && chainTrust.IsDefaultConfiguration);
    }

    public static EncryptionManager CreateFromConfig(
        EncryptionLevel? nullableLevel,
        TrustManager trustManager,
        INeo4jLogger neo4JLogger)
    {
        var encrypted = ParseEncrypted(nullableLevel);
        if (encrypted && trustManager == null)
        {
            return new EncryptionManager(true, CreateSecureTrustManager(neo4JLogger));
        }

        if (trustManager != null && trustManager.Neo4JLogger == null)
        {
            // likely to be true, as this is passed in by a user and logger is internal so we should set it.
            trustManager.Neo4JLogger = neo4JLogger;
        }

        return new EncryptionManager(encrypted, trustManager);
    }

    private static bool ParseEncrypted(EncryptionLevel? nullableLevel)
    {
        var level = nullableLevel.GetValueOrDefault(EncryptionLevel.None);
        switch (level)
        {
            case EncryptionLevel.Encrypted:
                return true;

            case EncryptionLevel.None:
                return false;

            default:
                throw new NotSupportedException($"Unknown encryption level: {level}");
        }
    }

    public static TrustManager CreateSecureTrustManager(INeo4jLogger neo4JLogger)
    {
        var trustManager = TrustManager.CreateChainTrust();
        trustManager.Neo4JLogger = neo4JLogger;
        return trustManager;
    }

    public static TrustManager CreateInsecureTrustManager(INeo4jLogger neo4JLogger)
    {
        var trustManager = TrustManager.CreateInsecure();
        trustManager.Neo4JLogger = neo4JLogger;
        return trustManager;
    }
}
