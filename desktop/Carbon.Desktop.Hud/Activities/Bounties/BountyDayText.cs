// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>
/// What the board says about its day (ADR-077 D4): for open offers the game time left until they change (h:mm, as the HUD
/// clock counts), for a contract that it waits for its hunter. Built once per game minute.
/// </summary>
internal sealed class BountyDayText
{
    private int _minutes = -1;
    private int _langVersion = -1;
    private string _text = string.Empty;

    /// <summary>Gets the game minutes until the day changes at hour 0, rounded up.</summary>
    public static int MinutesLeft(float hour) => Math.Max(0, (int)MathF.Ceiling((24f - hour) * 60f));

    /// <summary>Gets the line, or <see langword="null"/> when the boards' <paramref name="hour"/> is needed and unknown.</summary>
    public string? For(bool holdsContract, float? hour)
    {
        if (holdsContract)
        {
            return GameText.Get("bounty.waits");
        }

        if (hour is not float known)
        {
            return null;
        }

        int minutes = MinutesLeft(known);
        int langVersion = GameText.Current.Version;
        if (minutes != _minutes || langVersion != _langVersion)
        {
            _minutes = minutes;
            _langVersion = langVersion;
            // Game minutes as h:mm, which the clock of as many seconds writes (m:ss).
            string time = DurationTextFormatter.FormatClock(minutes);
            _text = GameText.Format("bounty.board_changes", new TextArg("time", time));
        }

        return _text;
    }
}
