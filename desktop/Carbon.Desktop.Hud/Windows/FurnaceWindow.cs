// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Smelting;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The furnace window (ADR-053).</summary>
public sealed class FurnaceWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly CachedText _timeLeftText = new();

    internal FurnaceWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Furnace;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (state.DisplayedFurnace is FurnaceView furnace)
        {
            FurnaceModalWidget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Fonts, _timeLeftText, f.Art, f.ScreenProj, f.World, furnace, state.FurnaceDragSlot, f.ViewportWidth, f.ViewportHeight, f.Mouse, DateTimeOffset.UtcNow, f.TransitionAlpha, state.PointerDown, f.AnimTime, f.Quality);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = FurnaceLayout.Origin(width, height);
        return FurnaceLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => FurnaceLayout.Contains(mouse, width, height);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = FurnaceLayout.Origin(width, height);
        targets.Add(FurnaceLayout.CloseRect(ox, oy));
    }
}
