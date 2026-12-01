// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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

    /// <summary>
    /// Draws the modal being shown: the open one, or the last one while its close animation plays. Returns whether a
    /// modal was drawn, so the caller fades the backdrop only over a drawn modal.
    /// </summary>
    /// <param name="state">The HUD state; supplies the displayed modal kind and its data.</param>
    /// <param name="settings">The client UI settings shown by the settings window.</param>
    /// <param name="world">The world read model the modals draw from.</param>
    /// <param name="art">The vector art store, or null when art is unavailable.</param>
    /// <param name="mapArchive">The explored-map archive for the world map.</param>
    /// <param name="spriteBatch">The sprite batch used for modal text and icons.</param>
    /// <param name="geometryBatch">The geometry batch used for scrims and panel geometry.</param>
    /// <param name="uiSkin">The nine-slice UI skin.</param>
    /// <param name="hudFonts">The HUD font set.</param>
    /// <param name="backdropProj">Unscaled projection for the full-screen scrim, which must cover the viewport at every scale.</param>
    /// <param name="screenProj">Panel projection; the open/close transition scales it about the viewport centre.</param>
    /// <param name="viewportWidth">The window width in pixels.</param>
    /// <param name="viewportHeight">The window height in pixels.</param>
    /// <param name="mouseScreenPos">The mouse position in canvas coordinates, or null when the modal should not react to it.</param>
    /// <param name="animTime">Accumulated animation time in seconds.</param>
    /// <returns>Whether a modal was drawn.</returns>
    public bool RenderActiveModal(
        HudUiState state,
        UiSettings settings,
        IWorldReadModel world,
        IVectorArtStore? art,
        ExploredMapArchive mapArchive,
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin uiSkin,
        GameFontSet hudFonts,
        in Matrix4x4 backdropProj,
        in Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime)
    {
        if (!state.HasActiveModal && !state.ModalTransition.IsVisible)
        {
            return false;
        }

        BitmapFont hudFont = hudFonts.Ui;
        HudModalKind kind = state.DisplayedModalKind;
        if (kind == HudModalKind.Settings)
        {
            DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, alpha: 150);
            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            settingsModal.DrawSkin(spriteBatch, uiSkin, settings, viewportWidth, viewportHeight, mouseScreenPos);
            settingsModal.DrawText(spriteBatch, hudFont, settings, viewportWidth, viewportHeight);
            spriteBatch.End();
            return true;
        }

        if (kind == HudModalKind.Player)
        {
            DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, alpha: 138);
            this.RenderPlayerModalTab(state.ActivePlayerTab, world, art, spriteBatch, geometryBatch, uiSkin, hudFonts, in screenProj, viewportWidth, viewportHeight, mouseScreenPos, animTime);
            return true;
        }

        if (kind == HudModalKind.Trade && state.DisplayedTrader is TraderView trader)
        {
            TradeModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, world, trader, state.TradeBasket, state.TradeDragSlot, viewportWidth, viewportHeight, mouseScreenPos, state.TradeStockScrollOffset);
            return true;
        }

        // The repair window's data is cleared on close, so it is not kept through the close animation.
        if (kind == HudModalKind.Repair && state.Repair.IsOpen)
        {
            repairWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, world, state.Repair, viewportWidth, viewportHeight, mouseScreenPos);
            return true;
        }

        if (kind == HudModalKind.Forge)
        {
            DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, alpha: 138);

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            forgeModal.DrawSkin(spriteBatch, uiSkin, world, world, viewportWidth, viewportHeight, mouseScreenPos);
            spriteBatch.End();

            geometryBatch.Begin(screenProj);
            forgeModal.DrawGeometry(geometryBatch, world, art, viewportWidth, viewportHeight);
            geometryBatch.End();

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            forgeModal.DrawText(spriteBatch, hudFont, world, world, viewportWidth, viewportHeight);
            spriteBatch.End();
            return true;
        }

        if (kind == HudModalKind.WorldMap)
        {
            Vector2 modalMouse = mouseScreenPos ?? new Vector2(-1f, -1f);
            worldMap.DrawSkin(spriteBatch, geometryBatch, screenProj, uiSkin, world, mapArchive, state.WorldMap, viewportWidth, viewportHeight, modalMouse);

            geometryBatch.Begin(screenProj);
            worldMap.DrawGeometry(geometryBatch, world, mapArchive, state.WorldMap, viewportWidth, viewportHeight, animTime);
            geometryBatch.End();

            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            worldMap.DrawText(spriteBatch, hudFonts, mapArchive, state.WorldMap, art, viewportWidth, viewportHeight);
            spriteBatch.End();
            return true;
        }

        return false;
    }

    /// <summary>Fades the whole viewport towards the scrim colour: <paramref name="progressAlpha"/> 0 is the open state.</summary>
    /// <param name="geometryBatch">The geometry batch the veil is drawn with.</param>
    /// <param name="backdropProj">Unscaled full-screen projection.</param>
    /// <param name="viewportWidth">The window width in pixels.</param>
    /// <param name="viewportHeight">The window height in pixels.</param>
    /// <param name="progressAlpha">The transition's eased alpha; 1 draws nothing, 0 covers the viewport.</param>
    public static void DrawFadeVeil(GeometryBatch geometryBatch, in Matrix4x4 backdropProj, int viewportWidth, int viewportHeight, float progressAlpha)
    {
        if (progressAlpha >= 1f)
        {
            return;
        }

        byte veil = (byte)Math.Clamp(MathF.Round((1f - progressAlpha) * 255f), 0f, 255f);
        DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, veil);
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
