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

using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;


namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiConnectivityVerifier : IConnectivityVerifier
{
    private readonly IQueryApiFailureReader _failureReader;
    private readonly IQueryApiHttpTransport _httpTransport;
    private readonly IJsonDeserializer _jsonDeserializer;
    private readonly ILogger _logger;
    private readonly IServerAgentWriter _agentWriter;
    private readonly IServerInfo _serverInfo;
    private readonly IQueryApiUrlBuilder _urlBuilder;

    public QueryApiConnectivityVerifier(
        IQueryApiUrlBuilder urlBuilder,
        IQueryApiHttpTransport httpTransport,
        IQueryApiFailureReader failureReader,
        IJsonDeserializer jsonDeserializer,
        IServerInfo serverInfo,
        IServerAgentWriter agentWriter,
        ILogger logger)
    {
        _urlBuilder = urlBuilder;
        _httpTransport = httpTransport;
        _failureReader = failureReader;
        _jsonDeserializer = jsonDeserializer;
        _serverInfo = serverInfo;
        _agentWriter = agentWriter;
        _logger = logger;
    }

    public async Task<IServerInfo> VerifyAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Verifying connectivity via discovery endpoint at {address}", _serverInfo.Address);
        using var request = new HttpRequestMessage(HttpMethod.Get, _urlBuilder.Build(string.Empty));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await _httpTransport.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var failure = _failureReader.Read(response, responseText, null);
        if (failure is not null)
        {
            throw failure;
        }

        var responseContent = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        DiscoveryResponse? body;
        try
        {
            body = await _jsonDeserializer
                .DeserializeAsync<DiscoveryResponse>(responseContent, JsonNamingPolicy.SnakeCaseLower, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException)
        {
            throw _failureReader.UnexpectedResponse(response, responseText);
        }

        if (body?.Query is null)
        {
            throw new ServiceUnavailableException(
                "The discovery endpoint did not advertise a Query API endpoint. " +
                "Ensure the server supports the Query API (Neo4j 5.x+).");
        }

        if (body.Neo4jVersion is null)
        {
            throw new ServiceUnavailableException("The discovery endpoint did not include a server version.");
        }

        _agentWriter.UpdateAgent($"Neo4j/{body.Neo4jVersion}");
        _logger.LogDebug("Connectivity verified; server version {version}", body.Neo4jVersion);
        return _serverInfo;
    }

    internal class DiscoveryResponse
    {
        public string? Query { get; init; }
        public string? Neo4jVersion { get; init; }
    }
}
