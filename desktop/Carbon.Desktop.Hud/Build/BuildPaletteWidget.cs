// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Construction;

namespace Carbon.Desktop.Hud.Build;

/// <summary>The build palette docked at the bottom of the screen (<c>[B]</c>, ADR-046), put together from its parts.</summary>
internal sealed class BuildPaletteWidget
{
    private readonly BuildSnapshot _snapshot = new();
    private readonly BuildCategoryTabs _tabs = new();
    private readonly BuildControlsView _controls = new();
    private readonly BuildInspectorStrip _strip = new();
    private Vector2? _mouse;

    /// <summary>Gets the distance from the bottom of the canvas to the top edge of the docked palette.</summary>
    internal static float DockedTopFromBottom => BuildPaletteLayout.DockedTopFromBottom;

    internal static RectangleF ComputePanelBounds(int viewportWidth, int viewportHeight) =>
        BuildPaletteLayout.ComputePanelBounds(viewportWidth, viewportHeight);

    internal static bool HasAllMaterials(IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> bagSlots, IReadOnlyList<MaterialCost> costs) =>
        BuildStock.Covers(inventory, bagSlots, costs);

    public bool ContainsPoint(Vector2 mousePos, BuildPaletteState state, int viewportWidth, int viewportHeight) =>
        IsShown(state, viewportWidth, viewportHeight) && ComputePanelBounds(viewportWidth, viewportHeight).Contains(mousePos);

    public bool TryHandleClick(Vector2 mousePos, IWorldConstructionView world, BuildPaletteState state, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!this.ContainsPoint(mousePos, state, viewportWidth, viewportHeight))
        {
            return false;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        if (BuildPaletteLayout.GetCloseRect(in panel).Contains(mousePos))
        {
            state.Close();
        }
        else if (!BuildCategoryTabs.TryClick(mousePos, in panel, state))
        {
            BuildPieceList pieces = this.Collect(world, state, in panel);
            if (!BuildControlsView.TryClick(mousePos, in panel, state, pieces))
            {
                if (state.IsOrdersTabSelected)
                {
                    _ = BuildOrdersView.TryClick(mousePos, in panel, state);
                }
                else
                {
                    Choose(mousePos, in panel, state, pieces);
                }
            }
        }

        return true;
    }

    /// <summary>Turns the page of the category under the wheel: a notch down goes on, a notch up goes back.</summary>
    /// <returns><see langword="true"/> when the wheel was over the palette.</returns>
    public bool TryHandleWheel(Vector2 mousePos, int notches, IWorldConstructionView world, BuildPaletteState state, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!this.ContainsPoint(mousePos, state, viewportWidth, viewportHeight))
        {
            return false;
        }

        BuildPieceList pieces = this.Collect(world, state, ComputePanelBounds(viewportWidth, viewportHeight));
        state.CategoryPage = Math.Clamp(pieces.Page + Math.Sign(notches), 0, pieces.Pages - 1);
        return true;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldConstructionView construction,
        IWorldInventoryView inventory,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mousePos,
        float time = 0f,
        bool reduceMotion = true)
    {
        if (!IsShown(state, viewportWidth, viewportHeight))
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        _mouse = mousePos;
        _snapshot.Refresh(construction, inventory, state, in panel, mousePos);

        UiWindowFrame.DrawDialog(spriteBatch, skin, in panel);
        RectangleF close = BuildPaletteLayout.GetCloseRect(in panel);
        if (mousePos is { } at && close.Contains(at))
        {
            UiButton.Draw(spriteBatch, skin, in close, UiButtonKind.Secondary, UiButtonState.Hover);
        }

        _tabs.DrawSkin(spriteBatch, skin, in panel, state, time, reduceMotion);
        if (state.IsOrdersTabSelected)
        {
            BuildOrdersView.DrawSkin(spriteBatch, skin, state, in panel, mousePos);
        }
        else
        {
            BuildCardsView.DrawSkin(spriteBatch, skin, _snapshot, state, in panel, mousePos);
        }

        UiSurface.DrawCard(spriteBatch, skin, BuildPaletteLayout.GetInspectorRect(in panel));
        BuildControlsView.DrawSkin(spriteBatch, skin, state, _snapshot.Pieces, in panel, mousePos);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight)
    {
        if (!IsShown(state, viewportWidth, viewportHeight))
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        UiGlyphs.DrawClose(batch, BuildPaletteLayout.GetCloseRect(in panel), UiPalette.TextPrimary);
        if (state.IsOrdersTabSelected)
        {
            BuildOrdersView.DrawGeometry(batch, in panel);
        }
        else
        {
            BuildCardsView.DrawGeometry(batch, _snapshot, art, in panel);
        }

        BuildControlsView.DrawGeometry(batch, state, in panel);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView inventory,
        BuildPaletteState state,
        int viewportWidth,
        int viewportHeight)
    {
        if (!IsShown(state, viewportWidth, viewportHeight))
        {
            return;
        }

        RectangleF panel = ComputePanelBounds(viewportWidth, viewportHeight);
        BuildCategoryTabs.DrawText(spriteBatch, font, in panel, state);
        if (state.IsOrdersTabSelected)
        {
            BuildOrdersView.DrawText(spriteBatch, font, state, in panel);
            if (BuildOrdersView.Describe(state, in panel, _mouse) is { } order)
            {
                RectangleF strip = BuildPaletteLayout.GetInspectorRect(in panel);
                NineSliceUiSkin.DrawCenteredTruncatedText(
                    spriteBatch, font, order, in strip, strip.Width - UiMetrics.Space3, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
            }
        }
        else
        {
            BuildCardsView.DrawText(spriteBatch, font, _snapshot, state, in panel);
            _strip.DrawText(spriteBatch, font, _snapshot, inventory, in panel);
        }

        _controls.DrawText(spriteBatch, font, state, _snapshot.Pieces, in panel);
    }

    private static bool IsShown(BuildPaletteState state, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.IsOpen && viewportWidth > 0 && viewportHeight > 0;
    }

    private static void Choose(Vector2 mouse, in RectangleF panel, BuildPaletteState state, BuildPieceList pieces)
    {
        for (int i = 0; i < pieces.Shown.Count; i++)
        {
            if (BuildPaletteLayout.GetCardRect(in panel, i).Contains(mouse))
            {
                state.SelectStructure(pieces.Shown[i].Type, pieces.Shown[i].Category);
                return;
            }
        }
    }

    // A click or a notch may come before the palette was ever drawn, so the page is read from the catalog again.
    private BuildPieceList Collect(IWorldConstructionView world, BuildPaletteState state, in RectangleF panel)
    {
        if (state.IsOrdersTabSelected || world.StructureDefinitions is not { } catalog)
        {
            _snapshot.Pieces.Clear();
        }
        else
        {
            _snapshot.Pieces.Collect(catalog, state.ActiveCategory, state.CategoryPage, BuildPaletteLayout.CardsPerPage(in panel));
        }

        return _snapshot.Pieces;
    }
}
