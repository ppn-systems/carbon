// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Desktop.Rendering.Hud.Crafting;
using Carbon.Desktop.Rendering.Hud.Inventory;
using Carbon.Desktop.Rendering.Hud.Minimap;
using Carbon.Desktop.Rendering.Hud.Repair;
using Carbon.Desktop.Rendering.Hud.Trade;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Centralizes active modal 3-pass rendering and modal hit-testing so <see cref="HudOverlayRenderer"/>
/// does not duplicate modal switch-statements across input and render paths.
/// </summary>
internal sealed class HudModalRenderDispatch(
    SettingsModalWidget settingsModal,
    InventoryModalWidget bagModal,
    CharacterSheetModalWidget characterModal,
    CraftingModalWidget craftModal,
    ClassSkillsModalWidget skillsModal,
    ForgeAnvilModalWidget forgeModal,
    RepairModalWidget repairWidget,
    WorldMapModalWidget worldMap)
{
    public bool TryHitTestCloseButton(HudUiState state, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.ShowForgeModal)
        {
            return forgeModal.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
        }

        if (state.Trader is not null)
        {
            return TradeModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
        }

        if (state.Repair.IsOpen)
        {
            (float ox, float oy) = RepairLayout.Origin(viewportWidth, viewportHeight);
            return RepairLayout.CloseRect(ox, oy).Contains(mousePos);
        }

        if (state.ShowWorldMapModal)
        {
            return WorldMapModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
        }

        return false;
    }

    public bool IsPointInActiveModal(HudUiState state, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.ShowWorldMapModal)
        {
            return WorldMapModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight);
        }

        if (state.ShowSettingsModal)
        {
            return settingsModal.ContainsPoint(mousePos, viewportWidth, viewportHeight);
        }

        if (state.ShowPlayerModal)
        {
            return state.ActivePlayerTab switch
            {
                PlayerModalTab.Inventory => bagModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                PlayerModalTab.Character => characterModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                PlayerModalTab.Crafting => craftModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                PlayerModalTab.Skills => skillsModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                _ => false,
            };
        }

        if (state.ShowForgeModal)
        {
            return forgeModal.ContainsPoint(mousePos, viewportWidth, viewportHeight);
        }

        if (state.Trader is not null)
        {
            return TradeModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight);
        }

        if (state.Repair.IsOpen)
        {
            return RepairModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight);
        }

        return false;
    }

    public void RenderActiveModal(
        HudUiState state,
        UiSettings settings,
        IWorldReadModel world,
        IVectorArtStore? art,
        ExploredMapArchive mapArchive,
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin uiSkin,
        GameFontSet hudFonts,
        in Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime)
    {
        BitmapFont hudFont = hudFonts.Ui;
        if (state.ShowSettingsModal)
        {
            DrawScrim(geometryBatch, in screenProj, viewportWidth, viewportHeight, alpha: 150);
            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            settingsModal.DrawSkin(spriteBatch, uiSkin, settings, viewportWidth, viewportHeight, mouseScreenPos);
            settingsModal.DrawText(spriteBatch, hudFont, settings, viewportWidth, viewportHeight);
            spriteBatch.End();
            return;
        }

        if (state.ShowPlayerModal)
        {
            DrawScrim(geometryBatch, in screenProj, viewportWidth, viewportHeight, alpha: 138);
            this.RenderPlayerModalTab(state.ActivePlayerTab, world, art, spriteBatch, geometryBatch, uiSkin, hudFonts, in screenProj, viewportWidth, viewportHeight, mouseScreenPos, animTime);
            return;
        }

        if (state.Trader is TraderView trader)
        {
            TradeModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, world, trader, state.TradeBasket, state.TradeDragSlot, viewportWidth, viewportHeight, mouseScreenPos, state.TradeStockScrollOffset);
            return;
        }

        if (state.Repair.IsOpen)
        {
            repairWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, world, state.Repair, viewportWidth, viewportHeight, mouseScreenPos);
            return;
        }

        if (state.ShowForgeModal)
        {
            DrawScrim(geometryBatch, in screenProj, viewportWidth, viewportHeight, alpha: 138);

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            forgeModal.DrawSkin(spriteBatch, uiSkin, world, world, viewportWidth, viewportHeight, mouseScreenPos);
            spriteBatch.End();

            geometryBatch.Begin(screenProj);
            forgeModal.DrawGeometry(geometryBatch, world, art, viewportWidth, viewportHeight);
            geometryBatch.End();

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            forgeModal.DrawText(spriteBatch, hudFont, world, world, viewportWidth, viewportHeight);
            spriteBatch.End();
            return;
        }

        if (state.ShowWorldMapModal)
        {
            Vector2 modalMouse = mouseScreenPos ?? new Vector2(-1f, -1f);
            worldMap.DrawSkin(spriteBatch, geometryBatch, screenProj, uiSkin, world, mapArchive, state.WorldMap, viewportWidth, viewportHeight, modalMouse);

            geometryBatch.Begin(screenProj);
            worldMap.DrawGeometry(geometryBatch, world, mapArchive, state.WorldMap, viewportWidth, viewportHeight, animTime);
            geometryBatch.End();

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            worldMap.DrawText(spriteBatch, hudFonts, mapArchive, state.WorldMap, art, viewportWidth, viewportHeight);
            spriteBatch.End();
        }
    }

    private void RenderPlayerModalTab(
        PlayerModalTab activeTab,
        IWorldReadModel world,
        IVectorArtStore? art,
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin uiSkin,
        GameFontSet hudFonts,
        in Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime)
    {
        BitmapFont hudFont = hudFonts.Ui;
        switch (activeTab)
        {
            case PlayerModalTab.Inventory:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                bagModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                int hoveredModalSlot = bagModal.DrawGeometry(geometryBatch, world, art, viewportWidth, viewportHeight, mouseScreenPos, animTime);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                bagModal.DrawText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                bagModal.DrawTopOverlayGeometry(geometryBatch, hudFonts, world, art, viewportWidth, viewportHeight, mouseScreenPos, hoveredModalSlot);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                bagModal.DrawTopOverlayText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight, mouseScreenPos, hoveredModalSlot);
                spriteBatch.End();
                break;

            case PlayerModalTab.Character:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                characterModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                characterModal.DrawGeometry(geometryBatch, world, viewportWidth, viewportHeight);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                characterModal.DrawText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight);
                spriteBatch.End();
                break;

            case PlayerModalTab.Crafting:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                craftModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                craftModal.DrawGeometry(geometryBatch, world, art, viewportWidth, viewportHeight);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                craftModal.DrawText(spriteBatch, hudFont, world, viewportWidth, viewportHeight);
                spriteBatch.End();
                break;

            case PlayerModalTab.Skills:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                skillsModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                skillsModal.DrawGeometry(geometryBatch, world, viewportWidth, viewportHeight);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                skillsModal.DrawText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                skillsModal.DrawTopOverlayGeometry(geometryBatch, hudFont, world, viewportWidth, viewportHeight, mouseScreenPos);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                skillsModal.DrawTopOverlayText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();
                break;

            default:
                break;
        }
    }

    private static void DrawScrim(GeometryBatch geometryBatch, in Matrix4x4 screenProj, int viewportWidth, int viewportHeight, byte alpha)
    {
        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), new ColorRgba(4, 6, 12, alpha));
        geometryBatch.End();
    }
}
