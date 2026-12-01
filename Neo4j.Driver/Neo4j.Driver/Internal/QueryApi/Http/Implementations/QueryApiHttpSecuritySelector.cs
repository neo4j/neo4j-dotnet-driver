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

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiHttpSecuritySelector : IQueryApiHttpSecuritySelector
{
    private readonly EncryptionManager _encryptionManager;
    private readonly IQueryApiPlainHttpSecurity _plain;
    private readonly IQueryApiTlsHttpSecurity _tls;

    public QueryApiHttpSecuritySelector(
        EncryptionManager encryptionManager,
        IQueryApiPlainHttpSecurity plain,
        IQueryApiTlsHttpSecurity tls)
    {
        _encryptionManager = encryptionManager;
        _plain = plain;
        _tls = tls;
    }

    public IQueryApiHttpSecurity Select()
    {
        return _encryptionManager.UseTls ? _tls : _plain;
    }
}
