// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Fortune Teller's Lucky Wheel window (ADR-082).</summary>
public sealed class LuckyWheelWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly LuckyWheelModalWidget _widget = new();

    internal LuckyWheelWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.LuckyWheel;

    internal override int FocusPage => _widget.IsShowcaseOpen ? 1 : 0;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(UiPalette.Scrim.A);
        _widget.Render(in f, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => LuckyWheelLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => LuckyWheelLayout.For(width, height).Window.Contains(mouse);

    internal override bool HandlePointer(in HudPointer p)
    {
        LuckyWheelLayout layout = LuckyWheelLayout.For(p.ViewportWidth, p.ViewportHeight);
        if (layout.Close.Contains(p.Mouse))
        {
            _surface.State.ShowLuckyWheelModal = false;
            return true;
        }

        if (!layout.Window.Contains(p.Mouse))
        {
            if (!_widget.IsSpinning)
            {
                _surface.State.ShowLuckyWheelModal = false;
            }

            return true;
        }

        LuckyWheelModalWidget.ActionKind action = _widget.TryHandleClick(
            p.World,
            p.Mouse,
            p.ViewportWidth,
            p.ViewportHeight,
            out byte spinCount);
        if (action is LuckyWheelModalWidget.ActionKind.SpinSingle or LuckyWheelModalWidget.ActionKind.SpinMulti && spinCount > 0)
        {
            _ = p.Controller.TrySpinLuckyWheel(_surface.State.LuckyWheelNpcNetworkId, spinCount);
        }

        return true;
    }

    /// <summary>Opens the window at the Fortune Teller and primes its spin result serial (ADR-082).</summary>
    public void Open(IWorldReadModel world, ulong npcNetworkId)
    {
        ArgumentNullException.ThrowIfNull(world);
        _surface.State.OpenLuckyWheel(npcNetworkId);
        _widget.OnOpened(world);
    }

    /// <summary>Handles Escape while the Lucky Wheel modal is open (skips spin animation or dismisses reward card first).</summary>
    public bool HandleLuckyWheelEscape(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return _surface.State.ShowLuckyWheelModal && _widget.HandleEscape(world);
    }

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
