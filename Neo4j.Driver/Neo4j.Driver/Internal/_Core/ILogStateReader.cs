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

namespace Neo4j.Driver.Internal;

internal interface ILogStateReader
{
    bool TryBuildScopePrefix(object state, [NotNullWhen(true)] out string? prefix);

    bool ExtractFormatAndArguments(
        object? state,
        [NotNullWhen(true)] out string? format,
        [NotNullWhen(true)] out object?[]? args);
}
