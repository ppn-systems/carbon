// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// What the network and the predicted player have to show: notices, floating numbers, effects and impacts, kept until
/// the frame drains them. The lists are shared by several writers and are read and written under the world lock.
/// Only drawing drains most of them, and a minimised window does not draw, so each has a limit and drops the oldest.
/// </summary>
/// <param name="gate">The world lock.</param>
internal sealed class SessionFeedback(Lock gate)
{
    /// <summary>The most combat numbers or world effects kept.</summary>
    public const int MaxCombat = 64;

    /// <summary>The most prop or strike impacts kept.</summary>
    public const int MaxImpacts = 32;

    /// <summary>The most HUD notices kept.</summary>
    public const int MaxNotices = 32;

    /// <summary>The most broken items kept.</summary>
    public const int MaxItemBreaks = 8;

    private readonly Lock _gate = gate ?? throw new ArgumentNullException(nameof(gate));

    /// <summary>Gets the lock the lists are written under: the world's.</summary>
    public Lock Gate => _gate;

    /// <summary>Gets the floating combat numbers and labels not yet drained.</summary>
    public List<CombatFeedbackEvent> Combat { get; } = new(MaxCombat);

    /// <summary>Gets the prop hits not yet drained.</summary>
    public List<PropImpactEvent> PropImpacts { get; } = new(MaxImpacts);

    /// <summary>Gets the strike impacts not yet drained.</summary>
    public List<StrikeImpactEvent> StrikeImpacts { get; } = new(MaxImpacts);

    /// <summary>Gets the broken items not yet drained.</summary>
    public List<ItemBreakEvent> ItemBreaks { get; } = new(MaxItemBreaks);

    /// <summary>Gets the world effects not yet drained.</summary>
    public List<WorldVfxEvent> Vfx { get; } = new(MaxCombat);

    /// <summary>Gets the HUD notices not yet drained.</summary>
    public List<HudNotice> Notices { get; } = new(MaxNotices);

    /// <summary>Queues a HUD notice from any thread.</summary>
    public void Notify(HudNotice notice)
    {
        lock (_gate)
        {
            this.Notices.Add(notice);
        }
    }

    /// <summary>Drops the oldest of each list past its limit; the session calls it every update, drawn or not.</summary>
    public void TrimLocked()
    {
        Trim(this.Combat, MaxCombat);
        Trim(this.PropImpacts, MaxImpacts);
        Trim(this.StrikeImpacts, MaxImpacts);
        Trim(this.ItemBreaks, MaxItemBreaks);
        Trim(this.Vfx, MaxCombat);
        Trim(this.Notices, MaxNotices);
    }

    /// <summary>Drops what still waits to be drawn over the world being left.</summary>
    public void ForgetDrawnLocked()
    {
        this.Combat.Clear();
        this.PropImpacts.Clear();
        this.StrikeImpacts.Clear();
        this.ItemBreaks.Clear();
        this.Vfx.Clear();
    }

    /// <summary>Drops the notices not yet read.</summary>
    public void ForgetNoticesLocked() => this.Notices.Clear();

    /// <summary>Moves the queued combat feedback into <paramref name="destination"/>.</summary>
    public void DrainCombat(List<CombatFeedbackEvent> destination) => this.Drain(this.Combat, destination);

    /// <summary>Moves the queued world effects into <paramref name="destination"/>.</summary>
    public void DrainVfx(List<WorldVfxEvent> destination) => this.Drain(this.Vfx, destination);

    /// <summary>Moves the queued item breaks into <paramref name="destination"/>.</summary>
    public void DrainItemBreaks(List<ItemBreakEvent> destination) => this.Drain(this.ItemBreaks, destination);

    /// <summary>Moves the queued strike impacts into <paramref name="destination"/>.</summary>
    public void DrainStrikeImpacts(List<StrikeImpactEvent> destination) => this.Drain(this.StrikeImpacts, destination);

    /// <summary>Moves the queued prop impacts into <paramref name="destination"/>.</summary>
    public void DrainPropImpacts(List<PropImpactEvent> destination) => this.Drain(this.PropImpacts, destination);

    /// <summary>Moves the queued HUD notices into <paramref name="destination"/>.</summary>
    public void DrainNotices(List<HudNotice> destination) => this.Drain(this.Notices, destination);

    private static void Trim<T>(List<T> list, int limit)
    {
        if (list.Count > limit)
        {
            list.RemoveRange(0, list.Count - limit);
        }
    }

    private void Drain<T>(List<T> source, List<T> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_gate)
        {
            for (int i = 0; i < source.Count; i++)
            {
                destination.Add(source[i]);
            }

            source.Clear();
        }
    }
}
