// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The low-health warning of one frame, read once: whether it is on (<see cref="LowHealthWarning"/>) and how high it beats
/// (<see cref="LowHealthBeat"/>). The screen's edge and the hero's health bar both show this reading.
/// </summary>
internal sealed class LowHealthWatch
{
    private bool _active;

    /// <summary>Gets the warning's alpha this frame; 0 while there is none.</summary>
    public float Alpha { get; private set; }

    /// <summary>Takes this frame's health. It holds still for players who turned motion or flashes down.</summary>
    public void Step(IWorldCombatView combat, float time, bool inMenu, DisplaySettings display)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(display);
        _active = LowHealthWarning.IsActive(
            _active, combat.LocalPlayerHealth, combat.LocalPlayerMaxHealth, combat.Death.View is not null, inMenu);
        this.Alpha = _active ? LowHealthBeat.Alpha(time, display.ReduceMotion || display.ReduceFlashes) : 0f;
    }
}
