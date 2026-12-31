// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Crafting.Gems;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Drilling;

/// <summary>
/// What the gem tab does for a socket not drilled (ADR-197 D9): the chips of how many attempts, the press that drills and
/// what the keyboard walks. <see cref="DrillPress"/> lives the press, <see cref="DrillPaneView"/> draws it.
/// </summary>
internal sealed class DrillPane
{
    private readonly AttemptChoice _attempts = new();
    private readonly DrillPress _press = new();
    private (int Slot, GemPlan Plan, uint Serial) _asked;

    private readonly IWorldEconomyView _economy;

    public DrillPane(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _economy = economy;
        this.View = new DrillPaneView(_attempts, _press, inventory, economy);
    }

    public DrillPaneView View { get; }

    /// <summary>Raised on each sound beat of the drill.</summary>
    public event Action<ForgeSfxCue>? Cue
    {
        add => _press.Cue += value;
        remove => _press.Cue -= value;
    }

    /// <summary>Gets whether a press plays, so no action is taken.</summary>
    public bool IsActive => _press.IsActive;

    /// <summary>Gets the picked count of attempts.</summary>
    internal AttemptChoice Attempts => _attempts;

    /// <summary>Gives the plan the piece keeps while the bit bores into it.</summary>
    public bool TryHeld(in ForgeContext context, out GemPlan held)
    {
        held = _press.Held;
        return _press.IsBoring && _press.IsAbout(context.Slot);
    }

    public void Step(float dt, in ForgeContext context)
    {
        _attempts.Follow(context.Slot, context.Item.ItemId);
        if (!_press.IsAbout(context.Slot))
        {
            _press.Forget();
        }

        _press.Step(dt, _economy.Forge.DrillResultSerial, _economy.Forge.LastDrill);
    }

    /// <summary>Takes a press on a chip or on the drill button of an offered socket.</summary>
    /// <param name="mouse">Where it was pressed.</param>
    /// <param name="context">The window's picture.</param>
    /// <param name="plan">What the socket offers.</param>
    /// <param name="request">What to ask the server, when the button took the press.</param>
    /// <returns>Whether the press was one of the pane's.</returns>
    public bool Click(Vector2 mouse, in ForgeContext context, in GemPlan plan, out IForgeRequest? request)
    {
        request = null;
        for (int i = 0; i < AttemptChoice.Counts.Length; i++)
        {
            if (GetAttemptRect(context.Ox, context.Oy, i).Contains(mouse))
            {
                _attempts.Pick(i);
                return true;
            }
        }

        if (!GetSeriesButtonRect(context.Ox, context.Oy).Contains(mouse))
        {
            return false;
        }

        if (plan.Enabled && !_press.IsActive && context.Slot >= 0)
        {
            _asked = (context.Slot, plan, _economy.Forge.DrillResultSerial);
            request = new DrillRequest((ushort)context.Slot, _attempts.Count);
        }

        return true;
    }

    /// <summary>Takes that the request went out: the bit starts to turn.</summary>
    public void Sent()
    {
        GemPlan plan = _asked.Plan;
        _press.Begin(_asked.Slot, in plan, _attempts.Count, _asked.Serial);
    }

    public void CollectFocus(HudFocusTargets targets, in ForgeContext context, in GemPlan plan)
    {
        ArgumentNullException.ThrowIfNull(targets);
        for (int i = 0; i < AttemptChoice.Counts.Length; i++)
        {
            targets.Add(GetAttemptRect(context.Ox, context.Oy, i));
        }

        if (plan.Enabled && !_press.IsActive)
        {
            targets.Add(GetSeriesButtonRect(context.Ox, context.Oy));
        }
    }

    /// <summary>Takes a change of the piece, the tab or the window: the last press is no longer told.</summary>
    public void Forget() => _press.Forget();

    /// <summary>Takes that the window closed: the next one starts with a single attempt.</summary>
    public void Close()
    {
        _attempts.Reset();
        _press.Forget();
    }
}
