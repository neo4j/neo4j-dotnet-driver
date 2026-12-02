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
using System.Threading;
using System.Threading.Tasks;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiHttpTransport : IQueryApiHttpTransport
{
    private readonly HttpClient _client;
    private readonly ILogger _logger;
    private bool _disposed;

    public QueryApiHttpTransport(ILogger logger, HttpClient client)
    {
        _logger = logger;
        _client = client;
    }

    public async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(
                nameof(QueryApiHttpTransport),
                "Failed to acquire a new connection as the driver has already been disposed.");
        }

        _logger.LogDebug("Sending {method} request to {uri}", request.Method, request.RequestUri);
        HttpResponseMessage response;
        try
        {
            response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException e) when (!cancellationToken.IsCancellationRequested && IsTlsFailure(e))
        {
            throw new ServiceUnavailableException(
                $"Failed to establish encrypted connection with server {request.RequestUri}.",
                e);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested && IsConnectionFailure(e))
        {
            throw new ServiceUnavailableException(
                $"Connection with the server breaks due to {e.GetType().Name}: {e.Message}",
                e);
        }

        _logger.LogDebug(
            "{method} {uri} returned {statusCode}", request.Method, request.RequestUri, (int)response.StatusCode);

        return response;
    }

    private static bool IsTlsFailure(HttpRequestException exception)
    {
        return exception.InnerException is System.Security.Authentication.AuthenticationException;
    }

    private static bool IsConnectionFailure(Exception exception)
    {
        return exception.IsConnectionError() || exception is TaskCanceledException { InnerException: TimeoutException };
    }

    public ValueTask DisposeAsync()
    {
        _disposed = true;
        return ValueTask.CompletedTask;
    }
}
