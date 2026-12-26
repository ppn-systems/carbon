// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Networking.World;

/// <summary>Says why a journey was refused or broken, and how to go on (ADR-187 D3, D4).</summary>
internal static class JourneyNotices
{
    /// <summary>Gets the line for the reason; a refusal reads as something to act on, a broken journey as news.</summary>
    public static HudNotice Of(JourneyPhase phase, JourneyStop stop, uint milliseconds)
    {
        if (stop == JourneyStop.Weary)
        {
            long left = (milliseconds + 999U) / 1000U;
            return HudNotice.Warning(GameText.Format(
                "journey.stop.weary", new TextArg("minutes", left / 60), new TextArg("seconds", (left % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture))));
        }

        string text = GameText.Get(stop switch
        {
            JourneyStop.InCombat => "journey.stop.in_combat",
            JourneyStop.Moved => "journey.stop.moved",
            JourneyStop.Struck => "journey.stop.struck",
            JourneyStop.Acted => "journey.stop.acted",
            JourneyStop.Mounted => "journey.stop.mounted",
            JourneyStop.Duel => "journey.stop.duel",
            JourneyStop.Died => "journey.stop.died",
            JourneyStop.GoalGone => "journey.stop.goal_gone",
            JourneyStop.Busy => "journey.stop.busy",
            JourneyStop.None or JourneyStop.Weary or JourneyStop.Unavailable or _ => "journey.stop.unavailable",
        });
        return phase == JourneyPhase.Refused ? HudNotice.Warning(text) : HudNotice.Info(text);
    }
}
