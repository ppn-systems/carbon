// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.LuckyWheel;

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
        f.DrawScrim(146);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Fonts, f.Art, f.ScreenProj, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime, _surface.State.PointerDown, f.Quality);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => LuckyWheelModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => LuckyWheelModalWidget.ContainsPoint(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        if (LuckyWheelModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ShowLuckyWheelModal = false;
            return true;
        }

        if (!LuckyWheelModalWidget.ContainsPoint(p.Mouse, p.ViewportWidth, p.ViewportHeight))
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
        (float ox, float oy) = LuckyWheelModalWidget.Origin(width, height);
        if (_widget.IsShowcaseOpen)
        {
            targets.Add(LuckyWheelModalWidget.GetShowcaseDismissRect(ox, oy));
            return;
        }

        targets.Add(LuckyWheelModalWidget.GetSingleSpinButtonRect(ox, oy));
        targets.Add(LuckyWheelModalWidget.GetMultiSpinButtonRect(ox, oy));
        targets.Add(LuckyWheelModalWidget.CloseRect(ox, oy));
    }
}
