// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Economy.LuckyWheel;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The Fortune Teller's Lucky Wheel window (ADR-082).</summary>
public sealed class LuckyWheelWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly LuckyWheelModalWidget _widget = new();

    private readonly ILuckyWheelSession _luckyWheel;
    private readonly IWorldCombatView _combat;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldTerrainView _terrain;

    internal LuckyWheelWindow(HudSurface surface,
        ILuckyWheelSession luckyWheel, IWorldCombatView combat, IWorldInventoryView inventory, IWorldTerrainView terrain)
    {
        _surface = surface;
        _luckyWheel = luckyWheel;
        _combat = combat;
        _inventory = inventory;
        _terrain = terrain;
    }

    internal override bool TakesPointerOnly => true;

    /// <summary>Gets the network id of the Fortune Teller the window was opened at.</summary>
    public ulong NpcNetworkId { get; private set; }

    internal override int FocusPage => _widget.IsShowcaseOpen ? 1 : 0;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(UiPalette.Scrim.A);
        _widget.Render(in f, _surface.State.PointerDown);
    }

    internal override bool StaysOpen(IWorldSession session) => StationNpcReach.IsWithin(_terrain, this.NpcNetworkId);

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => LuckyWheelLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => LuckyWheelLayout.For(width, height).Window.Contains(mouse);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        LuckyWheelLayout layout = LuckyWheelLayout.For(p.ViewportWidth, p.ViewportHeight);
        if (layout.Close.Contains(p.Mouse))
        {
            this.Registry.Close(this);
            return true;
        }

        if (!layout.Window.Contains(p.Mouse))
        {
            if (!_widget.IsSpinning)
            {
                this.Registry.Close(this);
            }

            return true;
        }

        LuckyWheelModalWidget.ActionKind action = _widget.TryHandleClick(
            _combat, _inventory, _luckyWheel,
            p.Mouse,
            p.ViewportWidth,
            p.ViewportHeight,
            out byte spinCount);
        if (action is LuckyWheelModalWidget.ActionKind.SpinSingle or LuckyWheelModalWidget.ActionKind.SpinMulti && spinCount > 0)
        {
            _ = _luckyWheel.TrySpin(this.NpcNetworkId, spinCount);
        }

        return true;
    }

    /// <summary>Opens the window at the Fortune Teller and primes its spin result serial (ADR-082).</summary>
    public void Open(ILuckyWheelSession luckyWheel, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(luckyWheel);
        this.Show(npcNetworkId);
        _widget.OnOpened(luckyWheel);
    }

    /// <summary>Closes every window and shows the wheel of <paramref name="npcNetworkId"/> as it is.</summary>
    public void Show(ulong npcNetworkId)
    {
        this.Registry.CloseAll();
        this.NpcNetworkId = npcNetworkId;
        this.Registry.Open(this);
    }

    // A running spin is skipped, or the reward put away, before the window closes (ADR-082).
    internal override bool HandleEscape(IWorldSession session) => _widget.HandleEscape(_inventory);

    /// <summary>Drains one-shot audio cues produced by the Lucky Wheel animation this frame (ADR-082).</summary>
    public void ConsumeLuckyWheelAudio(
        out bool pegTick,
        out bool spinStarted,
        out bool spinLanded,
        out bool jackpotLanded,
        out bool spinRefused) =>
        _widget.ConsumeAudioFlags(
            out pegTick,
            out spinStarted,
            out spinLanded,
            out jackpotLanded,
            out spinRefused);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        LuckyWheelLayout layout = LuckyWheelLayout.For(width, height);
        if (_widget.IsShowcaseOpen)
        {
            targets.Add(layout.Dismiss);
            return;
        }

        targets.Add(layout.SpinOne);
        targets.Add(layout.SpinMany);
        targets.Add(layout.Close);
    }
}
