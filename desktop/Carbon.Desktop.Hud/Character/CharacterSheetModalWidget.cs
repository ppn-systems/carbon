// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Activities;
using System.Numerics;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The character window (opened from the inventory, ADR-021), as large as the inventory so that nothing jumps between
/// them: its frame and header buttons around the hero, their values and their attributes, and the tip of what is under the
/// pointer.
/// </summary>
internal sealed class CharacterSheetModalWidget
{
    private readonly CharacterStatsPreview _preview = new();
    private readonly CharacterNumbersCard _numbers = new();
    private readonly SheetHeroCard _hero = new();
    private readonly AttributeList _attributes = new();
    private readonly PotentialHeader _potential = new();
    private readonly KillGainsLine _gains = new();
    private readonly SheetTips _tips;
    private readonly ICharacterProfile _profile;
    private readonly IWorldCombatView _combat;
    private readonly IWorldInventoryView _inventory;
    private readonly IAchievementSession _achievements;
    private readonly CachedLabel<(bool Creative, int Count, int Version)> _respecLabel = new();

    public CharacterSheetModalWidget(ICharacterProfile profile, IWorldCombatView combat, IWorldInventoryView inventory, IAchievementSession achievements)
    {
        _profile = profile;
        _combat = combat;
        _inventory = inventory;
        _achievements = achievements;
        _tips = new SheetTips(_potential);
    }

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
    internal string LevelText(int level) => _hero.LevelText(level);

    public void Render(in HudWindowFrame f, bool pointerDown)
    {
        CharacterSheetLayout layout = CharacterSheetLayout.For(f.ViewportWidth, f.ViewportHeight);
        PlayerModalLayout window = layout.Window;
        RectangleF frame = PlayerModalTabs.WindowRect(in window);
        RectangleF close = UiWindowFrame.CloseRect(in frame, window.Scale);
        RectangleF respec = layout.RespecButton;
        bool canReset = AttributeRespec.HasAllocatedSteps(_combat);
        UiButtonState respecState = UiButton.Resolve(in respec, f.Mouse, pointerDown, canReset);

        BitmapFont font = f.Fonts.Ui;

        // Refreshed once a frame, before anything reads it.
        _ = _preview.Update(_profile, _combat, _inventory, _combat.Progression?.Current, AttributeList.Considered(_combat, in layout, f.Mouse));

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in frame, UiButton.Resolve(in close, f.Mouse, pointerDown), window.Scale);
        PlayerModalTabs.DrawBackToInventorySkin(f.SpriteBatch, f.Skin, in window, f.Mouse, pointerDown);
        UiButton.Draw(f.SpriteBatch, f.Skin, in respec, UiButtonKind.Secondary, respecState);
        RectangleF left = layout.LeftCard;
        RectangleF right = layout.RightCard;
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in left);
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in right);
        SheetHeroCard.DrawSkin(f.SpriteBatch, f.Skin, _combat, in layout);
        _numbers.DrawSkin(f.SpriteBatch, f.Skin, font, _preview, in layout);
        _attributes.DrawSkin(f.SpriteBatch, f.Skin, font, _combat, in layout, f.Mouse, pointerDown);
        _potential.DrawSkin(f.SpriteBatch, f.Skin, font, _combat, in layout);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in frame, window.Scale);
        PlayerModalTabs.DrawBackToInventoryGeometry(f.Geometry, in window);
        CharacterNumbersCard.DrawGeometry(f.Geometry, in layout);
        _attributes.DrawGeometry(f.Geometry, font, _combat, in layout);
        _hero.DrawGeometry(f.Geometry, _profile, _combat, f.Art, f.ReduceMotion ? 0f : f.AnimTime, in layout);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, font, GameText.Get("character.title"), window.ContentX, window.Oy, respec.X - window.ContentX - UiMetrics.Space2, window.Scale);
        PlayerModalTabs.DrawBackToInventoryText(f.SpriteBatch, font, in window);
        this.DrawRespecLabel(in f, respec, respecState);
        _hero.DrawText(f.SpriteBatch, f.Fonts, _profile, _combat, _achievements, _preview.Level, in layout);
        _numbers.DrawText(f.SpriteBatch, font, _preview, in layout);
        bool told = _gains.Draw(f.SpriteBatch, font, _preview.Gains, layout.Hint);
        _potential.DrawText(f.SpriteBatch, font, _combat, in layout, showHint: !told);
        _attributes.DrawText(f.SpriteBatch, font, _combat, _preview, in layout);
        SheetTipTarget target = _tips.At(font, _combat, in layout, f.Mouse);
        if (target.Kind != SheetTipKind.None)
        {
            RectangleF anchor = target.Anchor;
            TextTip.Draw(f.SpriteBatch, f.Skin, font, _tips.Text(_combat, _preview, in target), in anchor, f.ViewportWidth, f.ViewportHeight);
        }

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
            (_combat.IsLocalPlayerCreative, AttributeRespec.CountBackpackElixirs(_inventory), GameText.Current.Version),
            static k => k.Creative
                ? GameText.Get("character.respec_button_free")
                : GameText.Format("character.respec_button", new TextArg("count", k.Count)));
        UiButton.DrawLabel(f.SpriteBatch, f.Fonts.Ui, label, in button, state, UiMetrics.BodyScale);
    }
}
