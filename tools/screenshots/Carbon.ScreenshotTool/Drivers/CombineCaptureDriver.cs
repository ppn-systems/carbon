// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// The combine tab (<c>CARBON_CAPTURE_COMBINE=&lt;kind&gt;[:all]</c>, ADR-226): picks the kind and presses the button, a real
/// request the server checks. The capture waits for the gems to arrive, so that <c>CARBON_CAPTURE_FRAMES</c> films them.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class CombineCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    private const int OpenFrame = 45;
    private const int PressFrame = 100;
    private const int GiveUpFrame = 900;

    private readonly string? _spec = setup.Words.Combine;
    private readonly IWorldSession _session = setup.Session;
    private readonly HudOverlay _hud = setup.Hud;
    private int _width;
    private int _height;
    private bool _pressed;

    public override bool OpensItsOwnWindow => _spec is not null;

    public override string? Failure => _spec is not null && !this.Played ? "the combined gem" : null;

    private bool Played => _hud.ForgeWindow.Widget.Combining.Moment.Made.IsValid;

    public override void Update(int frame)
    {
        if (_spec is null)
        {
            return;
        }

        if (frame == OpenFrame)
        {
            _hud.State.Windows.CloseAll();
            _hud.State.Windows.Open(_hud.ForgeWindow);
            _hud.ForgeWindow.Widget.Tab = ForgeTab.Combine;
        }

        if (frame >= PressFrame && !_pressed && _width > 0)
        {
            _pressed = true;
            this.Press();
        }
    }

    public override bool IsCaptureWaiting(in CaptureFrame view)
    {
        (_width, _height) = ((int)view.Window.X, (int)view.Window.Y);
        return _spec is not null && !this.Played && view.Frame < GiveUpFrame;
    }

    // The tab lists the carried kinds only, in the order of the kinds.
    private int PlaceOf(GemKind kind)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(slots);
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        int carried = CombineBag.CarriedKinds(_session.Items.Rules, slots, kinds);
        return Math.Max(0, kinds[..carried].IndexOf(kind));
    }

    private void Press()
    {
        string[] words = _spec!.Split(':');
        GemKind kind = Enum.Parse<GemKind>(words[0], ignoreCase: true);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(_width, _height);
        _ = _hud.ForgeWindow.Widget.Click(ForgeAnvilLayout.Center(CombineLayout.KindRect(ox, oy, this.PlaceOf(kind))), _width, _height);
        Vector2 at = ForgeAnvilLayout.Center(words.Length > 1 ? CombineLayout.AllRect(ox, oy) : CombineLayout.OneRect(ox, oy));
        if (_hud.ForgeWindow.Widget.Click(at, _width, _height) is { } request && request.TrySend(_session.Forge))
        {
            _hud.ForgeWindow.Widget.Sent();
        }
    }
}
