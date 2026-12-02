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
using System.Globalization;
using System.Text.RegularExpressions;
using Neo4j.Driver.Internal.Helpers;

namespace Neo4j.Driver.Internal.QueryApi;

internal class QueryApiTemporalFormat : IQueryApiTemporalFormat
{
    private const string DatePattern = @"(?<year>[+-]?\d+)-(?<month>\d{2})-(?<day>\d{2})";

    private const string TimePattern =
        @"(?<hour>\d{2}):(?<minute>\d{2})(?::(?<second>\d{2})(?:\.(?<fraction>\d{1,9}))?)?";

    private const string OffsetPattern = @"(?<offset>Z|[+-]\d{4}|[+-]\d{2}:\d{2}(?::\d{2})?)";
    private const string ZonePattern = @"\[(?<zone>[^\]]+)\]";

    private const long NanosPerSecond = 1_000_000_000;

    private static readonly Regex DateRegex = new("^" + DatePattern + "$", RegexOptions.Compiled);

    private static readonly Regex LocalTimeRegex = new("^" + TimePattern + "$", RegexOptions.Compiled);

    private static readonly Regex OffsetTimeRegex =
        new("^" + TimePattern + OffsetPattern + "$", RegexOptions.Compiled);

    private static readonly Regex LocalDateTimeRegex =
        new("^" + DatePattern + "T" + TimePattern + "$", RegexOptions.Compiled);

    private static readonly Regex OffsetDateTimeRegex =
        new("^" + DatePattern + "T" + TimePattern + OffsetPattern + "$", RegexOptions.Compiled);

    private static readonly Regex ZonedDateTimeRegex =
        new("^" + DatePattern + "T" + TimePattern + OffsetPattern + ZonePattern + "$", RegexOptions.Compiled);

    private static readonly Regex DurationRegex = new(
        "^P" +
        @"(?:(?<years>[+-]?\d+)Y)?" +
        @"(?:(?<months>[+-]?\d+)M)?" +
        @"(?:(?<weeks>[+-]?\d+)W)?" +
        @"(?:(?<days>[+-]?\d+)D)?" +
        "(?:T" +
        @"(?:(?<hours>[+-]?\d+)H)?" +
        @"(?:(?<minutes>[+-]?\d+)M)?" +
        @"(?:(?<seconds>[+-]?\d+)(?:[.,](?<fraction>\d{1,9}))?S)?" +
        ")?$",
        RegexOptions.Compiled);

    public LocalDate? ParseDate(string text)
    {
        var match = DateRegex.Match(text);
        if (!match.Success)
        {
            return null;
        }

        return new LocalDate(
            ParseInt(match.Groups["year"]),
            ParseInt(match.Groups["month"]),
            ParseInt(match.Groups["day"]));
    }

    public string FormatDate(LocalDate value)
    {
        return $"{FormatYear(value.Year)}-{value.Month:D2}-{value.Day:D2}";
    }

    public LocalTime? ParseLocalTime(string text)
    {
        var match = LocalTimeRegex.Match(text);
        if (!match.Success)
        {
            return null;
        }

        return new LocalTime(
            ParseInt(match.Groups["hour"]),
            ParseInt(match.Groups["minute"]),
            ParseOptionalInt(match.Groups["second"]),
            ParseFractionAsNanoseconds(match.Groups["fraction"]));
    }

    public string FormatLocalTime(LocalTime value)
    {
        return FormatTime(value.Hour, value.Minute, value.Second, value.Nanosecond);
    }

    public OffsetTime? ParseOffsetTime(string text)
    {
        var match = OffsetTimeRegex.Match(text);
        if (!match.Success)
        {
            return null;
        }

        return new OffsetTime(
            ParseInt(match.Groups["hour"]),
            ParseInt(match.Groups["minute"]),
            ParseOptionalInt(match.Groups["second"]),
            ParseFractionAsNanoseconds(match.Groups["fraction"]),
            ParseOffset(match.Groups["offset"]));
    }

    public string FormatOffsetTime(OffsetTime value)
    {
        return FormatTime(value.Hour, value.Minute, value.Second, value.Nanosecond) +
            FormatOffset(value.OffsetSeconds);
    }

    public LocalDateTime? ParseLocalDateTime(string text)
    {
        var match = LocalDateTimeRegex.Match(text);
        return match.Success ? ParseLocalDateTime(match) : null;
    }

    public string FormatLocalDateTime(LocalDateTime value)
    {
        var date = FormatDate(new LocalDate(value.Year, value.Month, value.Day));
        return $"{date}T{FormatTime(value.Hour, value.Minute, value.Second, value.Nanosecond)}";
    }

    public ZonedDateTime? ParseOffsetDateTime(string text)
    {
        var match = OffsetDateTimeRegex.Match(text);
        if (!match.Success)
        {
            return null;
        }

        var (utcSeconds, nanoseconds, offsetSeconds) = ParseUtcInstant(match);
        return new ZonedDateTime(utcSeconds, nanoseconds, Zone.Of(offsetSeconds));
    }

    public string FormatOffsetDateTime(ZonedDateTime value)
    {
        return FormatDateTimeWithOffset(value);
    }

    public ZonedDateTime? ParseZonedDateTime(string text)
    {
        var match = ZonedDateTimeRegex.Match(text);
        if (!match.Success)
        {
            return null;
        }

        var (utcSeconds, nanoseconds, _) = ParseUtcInstant(match);
        return new ZonedDateTime(utcSeconds, nanoseconds, Zone.Of(match.Groups["zone"].Value));
    }

    public string FormatZonedDateTime(ZonedDateTime value)
    {
        var zoneId = ((ZoneId)value.Zone).Id;
        return $"{FormatDateTimeWithOffset(value)}[{zoneId}]";
    }

    public Duration? ParseDuration(string text)
    {
        var match = DurationRegex.Match(text);
        if (!match.Success)
        {
            return null;
        }

        var months = ParseOptionalLong(match.Groups["years"]) * 12 + ParseOptionalLong(match.Groups["months"]);
        var days = ParseOptionalLong(match.Groups["weeks"]) * 7 + ParseOptionalLong(match.Groups["days"]);
        var seconds =
            ParseOptionalLong(match.Groups["hours"]) * 3600 +
            ParseOptionalLong(match.Groups["minutes"]) * 60 +
            ParseOptionalLong(match.Groups["seconds"]);

        var nanos = ParseFractionAsNanoseconds(match.Groups["fraction"]);
        if (match.Groups["seconds"].Value.StartsWith('-'))
        {
            nanos = -nanos;
        }

        if (nanos < 0)
        {
            seconds -= 1;
            nanos += (int)NanosPerSecond;
        }

        return new Duration(months, days, seconds, nanos);
    }

    public string FormatDuration(Duration value)
    {
        var months = value.Months.ToString(CultureInfo.InvariantCulture);
        var days = value.Days.ToString(CultureInfo.InvariantCulture);
        return $"P{months}M{days}DT{FormatSeconds(value.Seconds, value.Nanos)}S";
    }

    private static LocalDateTime ParseLocalDateTime(Match match)
    {
        return new LocalDateTime(
            ParseInt(match.Groups["year"]),
            ParseInt(match.Groups["month"]),
            ParseInt(match.Groups["day"]),
            ParseInt(match.Groups["hour"]),
            ParseInt(match.Groups["minute"]),
            ParseOptionalInt(match.Groups["second"]),
            ParseFractionAsNanoseconds(match.Groups["fraction"]));
    }

    private static (long UtcSeconds, int Nanoseconds, int OffsetSeconds) ParseUtcInstant(Match match)
    {
        var local = ParseLocalDateTime(match);
        var offset = ParseOffset(match.Groups["offset"]);
        return (local.ToEpochSeconds() - offset, local.Nanosecond, offset);
    }

    private string FormatDateTimeWithOffset(ZonedDateTime value)
    {
        var date = FormatDate(new LocalDate(value.Year, value.Month, value.Day));
        var time = FormatTime(value.Hour, value.Minute, value.Second, value.Nanosecond);
        return $"{date}T{time}{FormatOffset(value.OffsetSeconds)}";
    }

    private static string FormatTime(int hour, int minute, int second, int nanosecond)
    {
        var fraction = nanosecond > 0 ? $".{nanosecond:D9}" : string.Empty;
        return $"{hour:D2}:{minute:D2}:{second:D2}{fraction}";
    }

    private static string FormatOffset(int offsetSeconds)
    {
        if (offsetSeconds == 0)
        {
            return "Z";
        }

        var sign = offsetSeconds >= 0 ? "+" : "-";
        var total = Math.Abs(offsetSeconds);
        var seconds = total % 60;
        var minutes = total / 60 % 60;
        var hours = total / 3600;

        var text = $"{sign}{hours:D2}:{minutes:D2}";
        return seconds > 0 ? $"{text}:{seconds:D2}" : text;
    }

    private static string FormatSeconds(long seconds, int nanos)
    {
        if (nanos == 0)
        {
            return seconds.ToString(CultureInfo.InvariantCulture);
        }

        var negative = seconds < 0;
        var wholeSeconds = negative ? -(seconds + 1) : seconds;
        var fraction = negative ? (int)NanosPerSecond - nanos : nanos;
        var sign = negative ? "-" : string.Empty;

        return
            $"{sign}{wholeSeconds.ToString(CultureInfo.InvariantCulture)}." +
            $"{fraction.ToString("D9", CultureInfo.InvariantCulture)}";
    }

    private static string FormatYear(int year)
    {
        var prefix = year > 9999 ? "+" : string.Empty;
        var formattedYear = year.ToString("D4", CultureInfo.InvariantCulture);
        return prefix + formattedYear;
    }

    private static int ParseOffset(Group group)
    {
        var text = group.Value;
        if (text == "Z")
        {
            return 0;
        }

        var sign = text[0] == '-' ? -1 : 1;
        var body = text.Substring(1).Replace(":", string.Empty);

        var hours = int.Parse(body.Substring(0, 2), CultureInfo.InvariantCulture);
        var minutes = int.Parse(body.Substring(2, 2), CultureInfo.InvariantCulture);
        var seconds = body.Length > 4
            ? int.Parse(body.Substring(4, 2), CultureInfo.InvariantCulture)
            : 0;

        return sign * (hours * 3600 + minutes * 60 + seconds);
    }

    private static int ParseInt(Group group)
    {
        return int.Parse(group.Value, CultureInfo.InvariantCulture);
    }

    private static int ParseOptionalInt(Group group)
    {
        return group.Success ? ParseInt(group) : 0;
    }

    private static long ParseOptionalLong(Group group)
    {
        return group.Success ? long.Parse(group.Value, CultureInfo.InvariantCulture) : 0;
    }

    private static int ParseFractionAsNanoseconds(Group group)
    {
        return group.Success
            ? int.Parse(group.Value.PadRight(9, '0'), CultureInfo.InvariantCulture)
            : 0;
    }
}
