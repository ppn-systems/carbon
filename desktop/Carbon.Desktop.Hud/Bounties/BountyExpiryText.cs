// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// The game time left in the day (h:mm, as the HUD clock counts), after which contracts and unclaimed rewards are gone
/// (ADR-077 D4). Built once per game minute.
/// </summary>
internal sealed class BountyExpiryText
{
    private int _minutes = -1;
    private int _langVersion = -1;
    private string _text = string.Empty;

    /// <summary>Gets the game minutes until the day changes at hour 0, rounded up.</summary>
    public static int MinutesLeft(float hour) => Math.Max(0, (int)MathF.Ceiling((24f - hour) * 60f));

    /// <summary>Gets the line for <paramref name="hour"/>.</summary>
    public string For(float hour)
    {
        int minutes = MinutesLeft(hour);
        int langVersion = GameText.Current.Version;
        if (minutes != _minutes || langVersion != _langVersion)
        {
            _minutes = minutes;
            _langVersion = langVersion;
            string time = string.Create(CultureInfo.InvariantCulture, $"{minutes / 60}:{minutes % 60:00}");
            _text = GameText.Format("bounty.expires", new TextArg("time", time));
        }

        return _text;
    }
}
