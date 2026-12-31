// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Application.Commands.Parsing;
using Carbon.Application.World.Admin.Selectors;
using Carbon.Contracts.Social.Commands;
using Carbon.Maps.Worlds;

namespace Carbon.Application.Commands.Binding;

/// <summary>The readers of the built-in commands.</summary>
internal static class ArgumentReaders
{
    internal static ArgumentReader Toggle { get; } = Words(
        static word => SwitchWords.TryRead(word, out bool value) ? value : null, string.Join('|', SwitchWords.Offered));

    internal static ArgumentReader Hour { get; } = Words(
        static word => TimeOfDayWords.TryRead(word, out float hour) ? hour : null, expected: string.Empty, asSyntax: true);

    internal static ArgumentReader Ticks { get; } = Words(
        static word => TryWhole(word, out long ticks) ? ticks : null, expected: string.Empty, asSyntax: true);

    internal static ArgumentReader Moon { get; } = Words(
        static word => MoonPhaseWords.TryRead(word, out MoonRequest request) ? request : null, CommandFeedbackTokens.Valid);

    internal static ArgumentReader Season { get; } = Words(
        static word => SeasonWords.TryRead(word, out SeasonSwitch season) ? season : null, CommandFeedbackTokens.Valid);

    internal static ArgumentReader Weather { get; } = Words(
        static word => WorldEnvironmentParser.TryParseWeather(word, out Contracts.Maps.Environment.WeatherKind kind) ? kind : null,
        string.Join('|', WorldEnvironmentParser.WeatherWords));

    internal static ArgumentReader NightEvent { get; } = Words(
        static word => WorldEnvironmentParser.TryParseNightEvent(word, out Contracts.Maps.Environment.NightEventKind kind) ? kind : null,
        CommandFeedbackTokens.Valid);

    internal static ArgumentReader GameMode { get; } = Words(
        static word => GameModeWords.TryRead(word, out bool creative) ? creative : null, string.Join('|', GameModeWords.Offered));

    internal static ArgumentReader Coordinate { get; } = Words(
        static word => RelativeCoordinate.TryParse(word, out RelativeCoordinate value) ? value : null,
        expected: string.Empty,
        asSyntax: true);

    /// <summary>Any whole number, negative ones too.</summary>
    internal static ArgumentReader WholeNumber { get; } = Words(
        static word => TryWhole(word, out long value) ? value : null, CommandFeedbackTokens.WholeNumber);

    /// <summary>A number above zero.</summary>
    internal static ArgumentReader PositiveNumber { get; } = Words(
        static word => float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value > 0f
            ? value
            : null,
        ">0");

    /// <summary>A whole number from <paramref name="min"/> to <paramref name="max"/>.</summary>
    internal static ArgumentReader Whole(long min, string expected, long max = long.MaxValue) => new(
        static word => TryWhole(word, out _),
        (word, _) => TryWhole(word, out long value) && value >= min && value <= max ? value : null,
        _ => expected);

    /// <summary>An enchantment rank: any number, but at least 1 when the line names whose item it is.</summary>
    internal static ArgumentReader Rank(string expected) => new(
        static word => TryWhole(word, out _),
        static (word, namesTarget) => TryWhole(word, out long value) && (value > 0L || !namesTarget) ? value : null,
        _ => expected);

    /// <summary>The delay of <c>/stop</c>, or the word that cancels it.</summary>
    internal static ArgumentReader StopDelay(string cancelWord) => new(
        word => TryWhole(word, out _) || string.Equals(word, cancelWord, StringComparison.OrdinalIgnoreCase),
        (word, _) => string.Equals(word, cancelWord, StringComparison.OrdinalIgnoreCase) ||
            (int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) &&
             seconds is >= StopCountdown.MinSeconds and <= StopCountdown.MaxSeconds)
                ? word
                : null,
        _ => string.Create(CultureInfo.InvariantCulture, $"{StopCountdown.MinSeconds}..{StopCountdown.MaxSeconds} | {cancelWord}"));

    private static ArgumentReader Words(Func<string, object?> read, string expected, bool asSyntax = false) =>
        new(word => read(word) is not null, (word, _) => read(word), _ => expected, asSyntax);

    private static bool TryWhole(string word, out long value) =>
        long.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
}
