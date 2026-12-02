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

using System.Collections.Generic;
using FluentAssertions;
using Neo4j.Driver.Internal.QueryApi;
using Xunit;

namespace Neo4j.Driver.Tests.Internal.QueryApi;

public class QueryApiTemporalFormatTests
{
    private readonly QueryApiTemporalFormat _subject = new();

    public static IEnumerable<object[]> DateRoundTripCases() =>
    [
        [new LocalDate(1970, 1, 1), "1970-01-01"],
        [new LocalDate(2024, 2, 29), "2024-02-29"],
        [new LocalDate(1, 1, 1), "0001-01-01"],
        [new LocalDate(9999, 12, 31), "9999-12-31"],
        [new LocalDate(0, 1, 1), "0000-01-01"],
        [new LocalDate(-1, 1, 1), "-0001-01-01"],
        [new LocalDate(-200, 1, 1), "-0200-01-01"],
        [new LocalDate(-10000, 1, 1), "-10000-01-01"],
        [new LocalDate(10000, 1, 1), "+10000-01-01"],
        [new LocalDate(999999, 12, 31), "+999999-12-31"],
        [new LocalDate(-40000, 2, 29), "-40000-02-29"]
    ];

    [Theory]
    [MemberData(nameof(DateRoundTripCases))]
    public void FormatDate_ProducesTheWireText(LocalDate value, string expected)
    {
        var text = _subject.FormatDate(value);

        text.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(DateRoundTripCases))]
    public void ParseDate_ReadsTheWireText(LocalDate expected, string text)
    {
        var value = _subject.ParseDate(text);

        value.Should().Be(expected);
    }

    [Fact]
    public void ParseDate_ReturnsNull_ForTextThatIsNotAValidDate()
    {
        var value = _subject.ParseDate("not a temporal value");

        value.Should().BeNull();
    }

    public static IEnumerable<object[]> LocalTimeRoundTripCases() =>
    [
        [new LocalTime(0, 0, 0, 0), "00:00:00"],
        [new LocalTime(1, 2, 3, 0), "01:02:03"],
        [new LocalTime(13, 45, 30, 123456789), "13:45:30.123456789"],
        [new LocalTime(12, 30, 0, 500000000), "12:30:00.500000000"],
        [new LocalTime(23, 59, 59, 999999999), "23:59:59.999999999"]
    ];

    public static IEnumerable<object[]> LocalTimeReadOnlyCases() =>
    [
        ["13:45", new LocalTime(13, 45, 0, 0)],
        ["13:45:30", new LocalTime(13, 45, 30, 0)],
        ["08:09:10.5", new LocalTime(8, 9, 10, 500000000)],
        ["08:09:10.000000001", new LocalTime(8, 9, 10, 1)]
    ];

    [Theory]
    [MemberData(nameof(LocalTimeRoundTripCases))]
    public void FormatLocalTime_ProducesTheWireText(LocalTime value, string expected)
    {
        var text = _subject.FormatLocalTime(value);

        text.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(LocalTimeRoundTripCases))]
    public void ParseLocalTime_ReadsTheWireText(LocalTime expected, string text)
    {
        var value = _subject.ParseLocalTime(text);

        value.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(LocalTimeReadOnlyCases))]
    public void ParseLocalTime_AcceptsLenientForms(string text, LocalTime expected)
    {
        var value = _subject.ParseLocalTime(text);

        value.Should().Be(expected);
    }

    [Fact]
    public void ParseLocalTime_ReturnsNull_ForTextThatIsNotAValidLocalTime()
    {
        var value = _subject.ParseLocalTime("not a temporal value");

        value.Should().BeNull();
    }

    public static IEnumerable<object[]> OffsetTimeRoundTripCases() =>
    [
        [new OffsetTime(13, 45, 30, 123456789, 0), "13:45:30.123456789Z"],
        [new OffsetTime(0, 0, 0, 0, 0), "00:00:00Z"],
        [new OffsetTime(0, 0, 0, 0, -64800), "00:00:00-18:00"],
        [new OffsetTime(23, 59, 59, 999999999, 64800), "23:59:59.999999999+18:00"],
        [new OffsetTime(13, 45, 30, 123456789, 3661), "13:45:30.123456789+01:01:01"],
        [new OffsetTime(13, 45, 30, 123456789, -3661), "13:45:30.123456789-01:01:01"],
        [new OffsetTime(0, 0, 0, 0, 60), "00:00:00+00:01"],
        [new OffsetTime(0, 0, 0, 0, -60), "00:00:00-00:01"]
    ];

    public static IEnumerable<object[]> OffsetTimeReadOnlyCases() =>
    [
        ["13:45+01:00", new OffsetTime(13, 45, 0, 0, 3600)],
        ["13:45:30+0100", new OffsetTime(13, 45, 30, 0, 3600)],
        ["00:00:00+00:00", new OffsetTime(0, 0, 0, 0, 0)],
        ["08:09:10.5Z", new OffsetTime(8, 9, 10, 500000000, 0)]
    ];

    [Theory]
    [MemberData(nameof(OffsetTimeRoundTripCases))]
    public void FormatOffsetTime_ProducesTheWireText(OffsetTime value, string expected)
    {
        var text = _subject.FormatOffsetTime(value);

        text.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(OffsetTimeRoundTripCases))]
    public void ParseOffsetTime_ReadsTheWireText(OffsetTime expected, string text)
    {
        var value = _subject.ParseOffsetTime(text);

        value.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(OffsetTimeReadOnlyCases))]
    public void ParseOffsetTime_AcceptsLenientForms(string text, OffsetTime expected)
    {
        var value = _subject.ParseOffsetTime(text);

        value.Should().Be(expected);
    }

    [Fact]
    public void ParseOffsetTime_ReturnsNull_ForTextThatIsNotAValidOffsetTime()
    {
        var value = _subject.ParseOffsetTime("not a temporal value");

        value.Should().BeNull();
    }

    public static IEnumerable<object[]> LocalDateTimeRoundTripCases() =>
    [
        [new LocalDateTime(1, 1, 1, 0, 0, 0, 0), "0001-01-01T00:00:00"],
        [new LocalDateTime(44, 2, 29, 23, 59, 59, 999999999), "0044-02-29T23:59:59.999999999"],
        [new LocalDateTime(2026, 1, 27, 9, 40, 48, 1000), "2026-01-27T09:40:48.000001000"],
        [new LocalDateTime(9999, 12, 31, 23, 59, 59, 999999999), "9999-12-31T23:59:59.999999999"],
        [new LocalDateTime(25618, 12, 31, 23, 59, 59, 0), "+25618-12-31T23:59:59"],
        [new LocalDateTime(0, 12, 24, 22, 21, 23, 0), "0000-12-24T22:21:23"],
        [new LocalDateTime(-1, 7, 11, 13, 17, 19, 23), "-0001-07-11T13:17:19.000000023"],
        [new LocalDateTime(-25618, 12, 31, 23, 59, 59, 0), "-25618-12-31T23:59:59"]
    ];

    public static IEnumerable<object[]> LocalDateTimeReadOnlyCases() =>
    [
        ["2024-02-29T13:45", new LocalDateTime(2024, 2, 29, 13, 45, 0, 0)],
        ["2024-02-29T13:45:30", new LocalDateTime(2024, 2, 29, 13, 45, 30, 0)],
        ["2024-02-29T13:45:30.5", new LocalDateTime(2024, 2, 29, 13, 45, 30, 500000000)],
        ["25618-12-31T23:59:59", new LocalDateTime(25618, 12, 31, 23, 59, 59, 0)]
    ];

    [Theory]
    [MemberData(nameof(LocalDateTimeRoundTripCases))]
    public void FormatLocalDateTime_ProducesTheWireText(LocalDateTime value, string expected)
    {
        var text = _subject.FormatLocalDateTime(value);

        text.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(LocalDateTimeRoundTripCases))]
    public void ParseLocalDateTime_ReadsTheWireText(LocalDateTime expected, string text)
    {
        var value = _subject.ParseLocalDateTime(text);

        value.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(LocalDateTimeReadOnlyCases))]
    public void ParseLocalDateTime_AcceptsLenientForms(string text, LocalDateTime expected)
    {
        var value = _subject.ParseLocalDateTime(text);

        value.Should().Be(expected);
    }

    [Fact]
    public void ParseLocalDateTime_ReturnsNull_ForTextThatIsNotAValidLocalDateTime()
    {
        var value = _subject.ParseLocalDateTime("not a temporal value");

        value.Should().BeNull();
    }

    public static IEnumerable<object[]> OffsetDateTimeRoundTripCases() =>
    [
        [new ZonedDateTime(2025, 1, 1, 13, 45, 30, 123456789, Zone.Of(3600)), "2025-01-01T13:45:30.123456789+01:00"],
        [new ZonedDateTime(2025, 1, 1, 0, 0, 0, 0, Zone.Of(0)), "2025-01-01T00:00:00Z"],
        [new ZonedDateTime(2025, 6, 15, 23, 59, 59, 999999999, Zone.Of(-39600)), "2025-06-15T23:59:59.999999999-11:00"],
        [new ZonedDateTime(2025, 1, 1, 12, 0, 0, 0, Zone.Of(50400)), "2025-01-01T12:00:00+14:00"],
        [new ZonedDateTime(2025, 1, 1, 13, 45, 30, 0, Zone.Of(3661)), "2025-01-01T13:45:30+01:01:01"]
    ];

    public static IEnumerable<object[]> OffsetDateTimeReadOnlyCases() =>
    [
        ["2025-01-01T13:45+01:00", new ZonedDateTime(2025, 1, 1, 13, 45, 0, 0, Zone.Of(3600))],
        ["2025-01-01T13:45:30+0100", new ZonedDateTime(2025, 1, 1, 13, 45, 30, 0, Zone.Of(3600))],
        ["2025-01-01T00:00:00+00:00", new ZonedDateTime(2025, 1, 1, 0, 0, 0, 0, Zone.Of(0))],
        ["2025-01-01T08:09:10.5Z", new ZonedDateTime(2025, 1, 1, 8, 9, 10, 500000000, Zone.Of(0))]
    ];

    [Theory]
    [MemberData(nameof(OffsetDateTimeRoundTripCases))]
    public void FormatOffsetDateTime_ProducesTheWireText(ZonedDateTime value, string expected)
    {
        var text = _subject.FormatOffsetDateTime(value);

        text.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(OffsetDateTimeRoundTripCases))]
    public void ParseOffsetDateTime_ReadsTheWireText(ZonedDateTime expected, string text)
    {
        var value = _subject.ParseOffsetDateTime(text);

        value.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(OffsetDateTimeReadOnlyCases))]
    public void ParseOffsetDateTime_AcceptsLenientForms(string text, ZonedDateTime expected)
    {
        var value = _subject.ParseOffsetDateTime(text);

        value.Should().Be(expected);
    }

    [Fact]
    public void ParseOffsetDateTime_ReturnsNull_ForTextThatIsNotAValidOffsetDateTime()
    {
        var value = _subject.ParseOffsetDateTime("not a temporal value");

        value.Should().BeNull();
    }

    public static IEnumerable<object[]> ZonedDateTimeRoundTripCases() =>
    [
        [
            new ZonedDateTime(2025, 1, 1, 13, 45, 30, 123456789, Zone.Of("Europe/Berlin")),
            "2025-01-01T13:45:30.123456789+01:00[Europe/Berlin]"
        ],
        [
            new ZonedDateTime(2025, 1, 1, 0, 0, 0, 0, Zone.Of("Africa/Abidjan")),
            "2025-01-01T00:00:00Z[Africa/Abidjan]"
        ],
        [
            new ZonedDateTime(2025, 1, 1, 13, 45, 30, 123456789, Zone.Of("Pacific/Niue")),
            "2025-01-01T13:45:30.123456789-11:00[Pacific/Niue]"
        ],
        [
            new ZonedDateTime(2025, 1, 1, 13, 45, 30, 123456789, Zone.Of("Pacific/Kiritimati")),
            "2025-01-01T13:45:30.123456789+14:00[Pacific/Kiritimati]"
        ]
    ];

    [Theory]
    [MemberData(nameof(ZonedDateTimeRoundTripCases))]
    public void FormatZonedDateTime_ProducesTheWireText(ZonedDateTime value, string expected)
    {
        var text = _subject.FormatZonedDateTime(value);

        text.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(ZonedDateTimeRoundTripCases))]
    public void ParseZonedDateTime_ReadsTheWireText(ZonedDateTime expected, string text)
    {
        var value = _subject.ParseZonedDateTime(text);

        value.Should().Be(expected);
    }

    [Fact]
    public void ParseZonedDateTime_ReturnsNull_ForTextThatIsNotAValidZonedDateTime()
    {
        var value = _subject.ParseZonedDateTime("not a temporal value");

        value.Should().BeNull();
    }

    public static IEnumerable<object[]> DurationRoundTripCases() =>
    [
        [new Duration(0, 0, 0, 0), "P0M0DT0S"],
        [new Duration(1, 2, 3, 4), "P1M2DT3.000000004S"],
        [new Duration(-1, -2, -3, 0), "P-1M-2DT-3S"],
        [new Duration(0, 0, -1, 1), "P0M0DT-0.999999999S"],
        [new Duration(0, 0, -4, 500000000), "P0M0DT-3.500000000S"],
        [new Duration(5, 0, 0, 123456000), "P5M0DT0.123456000S"],
        [new Duration(0, 0, long.MaxValue, 0), "P0M0DT9223372036854775807S"],
        [new Duration(0, 0, long.MinValue, 0), "P0M0DT-9223372036854775808S"]
    ];

    public static IEnumerable<object[]> DurationReadOnlyCases() =>
    [
        ["PT0S", new Duration(0, 0, 0, 0)],
        ["P1Y", new Duration(12, 0, 0, 0)],
        ["P1W", new Duration(0, 7, 0, 0)],
        ["P1M2DT3S", new Duration(1, 2, 3, 0)],
        ["PT1H1M1S", new Duration(0, 0, 3661, 0)],
        ["PT1.5S", new Duration(0, 0, 1, 500000000)],
        ["PT-3.5S", new Duration(0, 0, -4, 500000000)],
        ["PT0,123456789S", new Duration(0, 0, 0, 123456789)]
    ];

    [Theory]
    [MemberData(nameof(DurationRoundTripCases))]
    public void FormatDuration_ProducesTheWireText(Duration value, string expected)
    {
        var text = _subject.FormatDuration(value);

        text.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(DurationRoundTripCases))]
    public void ParseDuration_ReadsTheWireText(Duration expected, string text)
    {
        var value = _subject.ParseDuration(text);

        value.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(DurationReadOnlyCases))]
    public void ParseDuration_AcceptsLenientForms(string text, Duration expected)
    {
        var value = _subject.ParseDuration(text);

        value.Should().Be(expected);
    }

    [Fact]
    public void ParseDuration_ReturnsNull_ForTextThatIsNotAValidDuration()
    {
        var value = _subject.ParseDuration("not a temporal value");

        value.Should().BeNull();
    }

    [Fact]
    public void ParseZonedDateTime_RecomputesOffsetFromZone_WhenWireOffsetDisagrees()
    {
        var value = _subject.ParseZonedDateTime("2025-01-01T11:45:30.123456789-01:00[Europe/Berlin]");

        value.Should().Be(new ZonedDateTime(2025, 1, 1, 13, 45, 30, 123456789, Zone.Of("Europe/Berlin")));
    }
}
