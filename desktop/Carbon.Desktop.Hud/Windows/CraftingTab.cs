// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player window's Crafting tab.</summary>
public sealed class CraftingTab : HudPlayerTab
{
    private readonly HudSurface _surface;
    private readonly CraftingModalWidget _widget;

    internal CraftingTab(HudSurface surface, CraftingModalWidget widget)
    {
        _surface = surface;
        _widget = widget;
        _widget.SearchInput = surface.State.CraftingSearch;
        _widget.Marks = surface.State.Marks;
    }

    internal override void Render(in HudWindowFrame f)
    {
        bool pointerDown = _surface.State.PointerDown;
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(f.Geometry, f.World, f.Art, f.Font, f.ViewportWidth, f.ViewportHeight);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Font, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawTooltipPanel(f.Geometry, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawTooltipText(f.SpriteBatch, f.Fonts, f.ViewportWidth, f.ViewportHeight);
        f.SpriteBatch.End();
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CraftingModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    /// <summary>Scrolls the Crafting Workshop recipe list up or down.</summary>
    public void ScrollCrafting(int delta) => _widget.Scroll(delta);

    /// <summary>Hit-tests clicks inside the Crafting window.</summary>
    public bool TryHandleCraftingClick(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out ushort craftRecipeId,
        out ushort craftQuantity)
    {
        ArgumentNullException.ThrowIfNull(world);
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        craftRecipeId = 0;
        craftQuantity = 0;
        if (!_surface.State.IsVisible || !_surface.State.ShowPlayerModal || _surface.State.ActivePlayerTab != PlayerModalTab.Crafting || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        if (CraftingModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight))
        {
            _surface.State.ShowPlayerModal = false;
            return true;
        }

        return _widget.TryHandleClick(mousePos, world, viewportWidth, viewportHeight, out craftRecipeId, out craftQuantity);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(width, height);
        for (int i = 0; i < CraftingModalWidget.FilterTabCount; i++)
        {
            targets.Add(CraftingModalLayout.GetFilterTabRect(in layout, i));
        }

        targets.Add(CraftingModalLayout.GetCraftableFilterRect(in layout));
        targets.Add(CraftingModalLayout.GetSearchRect(in layout));
        for (int i = 0; i < CraftingModalWidget.MaxVisibleCards; i++)
        {
            targets.Add(CraftingModalLayout.GetRecipeRowRect(in layout, i));
        }

        targets.Add(CraftingModalLayout.GetPinRect(in layout));
        targets.Add(CraftingModalLayout.GetMinusRect(in layout));
        targets.Add(CraftingModalLayout.GetPlusRect(in layout));
        targets.Add(CraftingModalLayout.GetMaxRect(in layout));
        targets.Add(CraftingModalLayout.GetCraftButtonRect(in layout));
    }
}
