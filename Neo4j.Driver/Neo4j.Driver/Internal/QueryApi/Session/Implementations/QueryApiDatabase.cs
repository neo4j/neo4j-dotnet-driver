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

using System.Linq;
using System.Text.RegularExpressions;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiDatabase : IQueryApiDatabase
{
    private static readonly Regex AcceptedDatabaseName = new(@"\A[a-zA-Z0-9.-]{3,}\z");

    private readonly ISessionContext _sessionContext;

    public QueryApiDatabase(ISessionContext sessionContext)
    {
        _sessionContext = sessionContext;
    }

    public string GetName()
    {
        var database = _sessionContext.Database;
        if (database is null)
        {
            throw new ClientException(
                "Query API: a database name is required, because the Query API has no home database to default to.");
        }

        if (!AcceptedDatabaseName.IsMatch(database))
        {
            var shownName = database.Any(char.IsControl) ? string.Empty : $" '{database}'";
            throw new ClientException(
                $"Query API: invalid database name{shownName}. " +
                "A database name must be at least 3 characters long and contain only letters, digits, '.' and '-'.");
        }

        return database;
    }
}
