// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// The time left in the game day, after which contracts and unclaimed rewards are gone (ADR-077 D4). Built once per second.
/// </summary>
internal sealed class BountyExpiryText
{
    private int _seconds = -1;
    private int _langVersion = -1;
    private string _text = string.Empty;

    /// <summary>Gets the real seconds until the day changes at hour 0.</summary>
    public static int SecondsLeft(float hour) =>
        Math.Max(0, (int)MathF.Ceiling((24f - hour) / 24f * WorldProgression.DefaultDayLengthSeconds));

    /// <summary>Gets the line for <paramref name="hour"/>.</summary>
    public string For(float hour)
    {
        int seconds = SecondsLeft(hour);
        int langVersion = GameText.Current.Version;
        if (seconds != _seconds || langVersion != _langVersion)
        {
            _seconds = seconds;
            _langVersion = langVersion;
            string time = string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
            _text = GameText.Format("bounty.expires", new TextArg("time", time));
        }

        return _text;
    }
}
