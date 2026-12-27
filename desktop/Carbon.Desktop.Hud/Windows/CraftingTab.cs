// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player window's Crafting tab.</summary>
public sealed class CraftingTab : HudPlayerTab
{
    // A frame further from the last one than this is the window opening again.
    private const float ReopenedAfter = 0.25f;

    private readonly HudSurface _surface;
    private readonly CraftingModalWidget _widget;
    private float _lastDrawn = float.NegativeInfinity;

    internal CraftingTab(HudSurface surface)
    {
        _surface = surface;
        _widget = new CraftingModalWidget(this.Search, surface.State.Marks);
    }

    /// <summary>Raised with the recipe the tab has asked the server to craft; no answer says when it is done.</summary>
    public event Action<ushort>? Asked;

    /// <summary>Gets the recipe search box.</summary>
    public TextFieldBuffer Search { get; } = new(maxLength: 32);

    internal override PlayerModalTab Tab => PlayerModalTab.Crafting;

    internal override bool IsCapturingText => this.IsShowing && this.Search.IsFocused;

    internal override void Render(in HudWindowFrame f)
    {
        if (f.AnimTime - _lastDrawn > ReopenedAfter)
        {
            _widget.Open();
        }

        _lastDrawn = f.AnimTime;
        bool pointerDown = _surface.State.PointerDown;
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown, f.AnimTime, f.ReduceMotion);
        f.SpriteBatch.End();

        DisplaySettings display = _surface.Settings.Display;
        ThingStageStyle style = ThingStageStyle.Of(in f, display, _surface.QualityInUse);
        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(f.Geometry, f.World, f.Art, f.ViewportWidth, f.ViewportHeight, f.AnimTime, style);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Skin, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
        f.SpriteBatch.End();

        _widget.DrawCard(in f);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CraftingModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    internal override TextFieldBuffer? TextField => this.Search;

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        _widget.Scroll(notches);
        return true;
    }

    internal override void HandleDrag(IWorldSession session, in HudWindowInput p) => _widget.Drag(p.Mouse, p.ViewportWidth, p.ViewportHeight);

    internal override void HandleConfirm(IWorldSession session, in HudWindowInput p) => this.Search.IsFocused = false;

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        if (p.Button != HudMouseButton.Left)
        {
            return false;
        }

        if (!this.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight) ||
            CraftingModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Window!.Registry.Close(this.Window);
        }
        else if (_widget.TryHandleClick(p.Mouse, session, p.ViewportWidth, p.ViewportHeight, out ushort recipe, out ushort quantity, p.Shift) &&
                 recipe != 0 && quantity != 0 && session.Bag.TryCraftRecipe(recipe, quantity))
        {
            this.Asked?.Invoke(recipe);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        _widget.CollectFocus(targets, world, width, height);
}
