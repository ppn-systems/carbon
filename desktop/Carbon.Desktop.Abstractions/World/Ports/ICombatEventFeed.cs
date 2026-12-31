// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>
/// Transient per-frame combat, prop-impact, item-break, and VFX event stream drained by presentation trackers (CQS / ISP).
/// </summary>
public interface ICombatEventFeed
{
    /// <summary>Drains newly buffered floating combat/loot events into <paramref name="destination"/>.</summary>
    void DrainCombatEvents(List<CombatFeedbackEvent> destination);

    /// <summary>Drains newly buffered prop impact/fracture events into <paramref name="destination"/>.</summary>
    void DrainPropImpactEvents(List<PropImpactEvent> destination);

    /// <summary>Drains confirmed damaging hits since the last call into <paramref name="destination"/>.</summary>
    void DrainStrikeImpactEvents(List<StrikeImpactEvent> destination)
    {
    }

    /// <summary>Drains the local player's items that broke since the last call into <paramref name="destination"/>.</summary>
    void DrainItemBreakEvents(List<ItemBreakEvent> destination)
    {
    }

    /// <summary>Drains queued spritesheet VFX spawn requests since the last frame.</summary>
    void DrainVfxEvents(List<WorldVfxEvent> destination)
    {
    }

    /// <summary>Drains recent loot, craft, or warning toast notifications for the HUD feed.</summary>
    void DrainHudNotifications(List<HudNotice> destination);
}
