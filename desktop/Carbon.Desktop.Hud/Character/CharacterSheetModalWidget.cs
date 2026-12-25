// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The character window (opened from the inventory, ADR-021), as large as the inventory so that nothing jumps between
/// them: its frame and header buttons around <see cref="CharacterNumbersCard"/> and <see cref="AttributeList"/>.
/// </summary>
internal sealed class CharacterSheetModalWidget
{
    private readonly CharacterStatsPreview _preview = new();
    private readonly CharacterNumbersCard _numbers = new();
    private readonly AttributeList _attributes = new();
    private readonly CachedLabel<(bool Creative, int Count, int Version)> _respecLabel = new();

    public static bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mouse);
    }

    /// <summary>Whether <paramref name="mouse"/> is on the frame's close cross.</summary>
    public static bool TryHitTestCloseButton(Vector2 mouse, int viewportWidth, int viewportHeight) =>
        CloseRect(viewportWidth, viewportHeight).Contains(mouse);

    public static bool TryHitTestBackToInventoryButton(Vector2 mouse, int viewportWidth, int viewportHeight) =>
        BackRect(viewportWidth, viewportHeight).Contains(mouse);

    public static bool TryHitTestRespecButton(Vector2 mouse, int viewportWidth, int viewportHeight) =>
        CharacterSheetLayout.For(viewportWidth, viewportHeight).RespecButton.Contains(mouse);

    public static bool TryHitTestStatPlusButton(Vector2 mouse, int viewportWidth, int viewportHeight, out PrimaryAttributeId attribute)
    {
        CharacterSheetLayout layout = CharacterSheetLayout.For(viewportWidth, viewportHeight);
        return AttributeList.TryHitPlus(in layout, mouse, out attribute);
    }

    /// <summary>Lists everything of the sheet that the keyboard reaches.</summary>
    public static void CollectFocus(HudFocusTargets targets, int viewportWidth, int viewportHeight)
    {
        CharacterSheetLayout layout = CharacterSheetLayout.For(viewportWidth, viewportHeight);
        for (int row = 0; row < CharacterStatsPreview.Attributes.Length; row++)
        {
            targets.Add(layout.Plus(row));
        }

        targets.Add(layout.RespecButton);
        targets.Add(BackRect(viewportWidth, viewportHeight));
        targets.Add(CloseRect(viewportWidth, viewportHeight));
    }

    /// <summary>Gets the level line of the sheet, formatted again only when it changes.</summary>
    internal string LevelText(int level) => _numbers.LevelText(level);

    public void Render(in HudWindowFrame f, bool pointerDown)
    {
        CharacterSheetLayout layout = CharacterSheetLayout.For(f.ViewportWidth, f.ViewportHeight);
        PlayerModalLayout window = layout.Window;
        RectangleF frame = PlayerModalTabs.WindowRect(in window);
        RectangleF close = UiWindowFrame.CloseRect(in frame, window.Scale);
        RectangleF respec = layout.RespecButton;
        bool canReset = AttributeRespec.HasAllocatedSteps(f.World);
        UiButtonState respecState = UiButton.Resolve(in respec, f.Mouse, pointerDown, canReset);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in frame, UiButton.Resolve(in close, f.Mouse, pointerDown), window.Scale);
        PlayerModalTabs.DrawBackToInventorySkin(f.SpriteBatch, f.Skin, in window, f.Mouse, pointerDown);
        UiButton.Draw(f.SpriteBatch, f.Skin, in respec, UiButtonKind.Secondary, respecState);
        CharacterNumbersCard.DrawSkin(f.SpriteBatch, f.Skin, in layout);
        PrimaryAttributeId? hovered = AttributeList.DrawSkin(f.SpriteBatch, f.Skin, f.World, in layout, f.Mouse, pointerDown);
        f.SpriteBatch.End();

        // Refreshed once a frame, before the text reads it.
        _ = _preview.Update(f.World, f.World, f.World.Progression?.Current, hovered);

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in frame, window.Scale);
        PlayerModalTabs.DrawBackToInventoryGeometry(f.Geometry, in window);
        CharacterNumbersCard.DrawGeometry(f.Geometry, in layout);
        AttributeList.DrawGeometry(f.Geometry, f.World, in layout);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Fonts.Ui, GameText.Get("character.title"), window.ContentX, window.Oy, respec.X - window.ContentX - UiMetrics.Space2, window.Scale);
        PlayerModalTabs.DrawBackToInventoryText(f.SpriteBatch, f.Fonts.Ui, in window);
        this.DrawRespecLabel(in f, respec, respecState);
        _numbers.DrawText(f.SpriteBatch, f.Fonts, f.World, _preview, in layout);
        _attributes.DrawText(f.SpriteBatch, f.Fonts, f.World, _preview, in layout);
        f.SpriteBatch.End();
    }

    private static RectangleF BackRect(int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.GetBackToInventoryButtonRect(in layout);
    }

    private static RectangleF CloseRect(int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale);
    }

    private void DrawRespecLabel(in HudWindowFrame f, RectangleF button, UiButtonState state)
    {
        string label = _respecLabel.Get(
            (f.World.IsLocalPlayerCreative, AttributeRespec.CountBackpackElixirs(f.World), GameText.Current.Version),
            static k => k.Creative
                ? GameText.Get("character.respec_button_free")
                : GameText.Format("character.respec_button", new TextArg("count", k.Count)));
        UiButton.DrawLabel(f.SpriteBatch, f.Fonts.Ui, label, in button, state, UiMetrics.BodyScale);
    }
}
