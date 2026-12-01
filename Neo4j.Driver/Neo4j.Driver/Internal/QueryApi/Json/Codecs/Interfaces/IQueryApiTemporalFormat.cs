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

internal interface IQueryApiTemporalFormat
{
    LocalDate? ParseDate(string text);
    string FormatDate(LocalDate value);

    LocalTime? ParseLocalTime(string text);
    string FormatLocalTime(LocalTime value);

    OffsetTime? ParseOffsetTime(string text);
    string FormatOffsetTime(OffsetTime value);

    LocalDateTime? ParseLocalDateTime(string text);
    string FormatLocalDateTime(LocalDateTime value);

    ZonedDateTime? ParseOffsetDateTime(string text);
    string FormatOffsetDateTime(ZonedDateTime value);

    ZonedDateTime? ParseZonedDateTime(string text);
    string FormatZonedDateTime(ZonedDateTime value);

    Duration? ParseDuration(string text);
    string FormatDuration(Duration value);
}
