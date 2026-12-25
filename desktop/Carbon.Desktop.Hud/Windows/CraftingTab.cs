// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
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
        _widget.DrawText(f.SpriteBatch, f.Skin, f.Font, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, pointerDown);
        f.SpriteBatch.End();

        _widget.DrawCard(in f);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => CraftingModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    internal override TextFieldBuffer? TextField => _surface.State.CraftingSearch;

    internal override bool HandleWheel(in HudPointer p, int notches)
    {
        _widget.Scroll(notches);
        return true;
    }

    internal override void HandleConfirm(in HudPointer p) => _surface.State.CraftingSearch.IsFocused = false;

    internal override bool HandlePointer(in HudPointer p)
    {
        if (p.Button != HudMouseButton.Left)
        {
            return false;
        }

        if (!this.Contains(p.Mouse, p.ViewportWidth, p.ViewportHeight) ||
            CraftingModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ShowPlayerModal = false;
        }
        else if (_widget.TryHandleClick(p.Mouse, p.World, p.ViewportWidth, p.ViewportHeight, out ushort recipe, out ushort quantity) &&
                 recipe != 0 && quantity != 0)
        {
            _ = p.Controller.TryCraftRecipe(recipe, quantity);
        }

        return true;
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
