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

#pragma warning disable CS0618

using System;
using System.Collections.Generic;
using Neo4j.Driver.Internal.Types;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiRelationship : Relationship
{
    private readonly IQueryApiLegacyIdReader _legacyIdReader;

    public QueryApiRelationship(
        string elementId,
        string startNodeElementId,
        string endNodeElementId,
        string type,
        IReadOnlyDictionary<string, object> properties,
        IQueryApiLegacyIdReader legacyIdReader)
        : base(0, elementId, 0, 0, startNodeElementId, endNodeElementId, type, properties)
    {
        _legacyIdReader = legacyIdReader;
    }

    [Obsolete("Replaced by ElementId")]
    public override long Id
    {
        get
        {
            return _legacyIdReader.ReadLegacyId(ElementId);
        }
    }

    [Obsolete("Replaced by StartNodeElementId")]
    public override long StartNodeId
    {
        get
        {
            return _legacyIdReader.ReadLegacyId(StartNodeElementId);
        }
    }

    [Obsolete("Replaced by EndNodeElementId")]
    public override long EndNodeId
    {
        get
        {
            return _legacyIdReader.ReadLegacyId(EndNodeElementId);
        }
    }
}
