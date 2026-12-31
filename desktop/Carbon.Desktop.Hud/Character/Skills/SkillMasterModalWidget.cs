// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>
/// The Skill Master's window (ADR-080): the wall of skills and the page of the chosen one, at whose foot the next rank is
/// trained with Potential and time, or the training under way is finished with Diamonds or stopped.
/// </summary>
internal sealed class SkillMasterModalWidget
{
    private readonly IWorldCombatView _combat;
    private readonly IWorldEconomyView _economy;

    public SkillMasterModalWidget(IWorldCombatView combat, IWorldEconomyView economy)
    {
        _combat = combat;
        _economy = economy;
        _wall = new SkillWallView(combat);
        _page = new SkillPageView(combat);
    }

    public enum ActionKind : byte
    {
        None = 0,
        StartTraining = 1,
        SkipWithDiamonds = 2,
        CancelTraining = 3,
        OpenTomeShop = 4,
    }

    private readonly SkillBook _book = new();
    private readonly SkillWallView _wall;
    private readonly SkillPageView _page;
    private readonly TrainingFootView _foot = new();
    private readonly RankMoments _moments = new();
    private readonly CachedLabel<(long Diamonds, int Language)> _diamonds = new();

    /// <summary>Gets the skill whose page is open.</summary>
    internal SkillDefinition? Chosen => _book.Chosen;

    /// <summary>Forgets what the window showed, for when it opens again.</summary>
    public void Open()
    {
        _book.Forget();
        _moments.Forget();
    }

    public static bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mouse);
    }

    public static bool TryHitTestCloseButton(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return GetCloseRect(in layout).Contains(mouse);
    }

    public ActionKind TryHandleClick(IWorldCombatView combat, IWorldEconomyView economy, Vector2 mouse, int viewportWidth, int viewportHeight,
        out ushort skillId)
    {
        skillId = 0;
        _book.Populate(combat);
        SkillWindowLayout layout = SkillWindowLayout.For(viewportWidth, viewportHeight, strip: false);
        PlayerModalLayout window = layout.Window;
        if (GetShopButtonRect(in window).Contains(mouse))
        {
            return ActionKind.OpenTomeShop;
        }

        if (SkillWallView.TryFind(in layout, _book, mouse, out SkillDefinition? clicked))
        {
            _book.Choose(clicked!);
            return ActionKind.None;
        }

        if (_book.Chosen is not { } chosen)
        {
            return ActionKind.None;
        }

        TrainingOffer offer = TrainingOffer.Of(combat, economy, chosen);
        skillId = chosen.Id;
        if (offer.Drilling && layout.SkipButton.Contains(mouse) && offer.Drill.CanPay)
        {
            return ActionKind.SkipWithDiamonds;
        }

        if (offer.Drilling && layout.CancelButton.Contains(mouse))
        {
            return ActionKind.CancelTraining;
        }

        if (!offer.Drilling && offer.CanTrain && layout.TrainButton.Contains(mouse))
        {
            return ActionKind.StartTraining;
        }

        skillId = 0;
        return ActionKind.None;
    }

    /// <summary>Lists everything of the window that the keyboard reaches and can press, in reading order.</summary>
    public void CollectFocus(HudFocusTargets targets, IWorldCombatView combat, IWorldEconomyView economy, int viewportWidth, int viewportHeight)
    {
        _book.Populate(combat);
        SkillWindowLayout layout = SkillWindowLayout.For(viewportWidth, viewportHeight, strip: false);
        PlayerModalLayout window = layout.Window;
        targets.AddFixed(GetShopButtonRect(in window));
        SkillWallView.CollectFocus(targets, in layout, _book);
        if (_book.Chosen is { } chosen)
        {
            TrainingOffer offer = TrainingOffer.Of(combat, economy, chosen);
            if (offer.Drilling && offer.Drill.CanPay)
            {
                targets.AddFixed(layout.SkipButton);
            }

            if (offer.Drilling)
            {
                targets.AddFixed(layout.CancelButton);
            }
            else if (offer.CanTrain)
            {
                targets.AddFixed(layout.TrainButton);
            }
        }

        targets.AddFixed(GetCloseRect(in window));
    }

    public void Render(in HudWindowFrame f, bool pointerDown, in SkillMomentStyle style)
    {
        SkillWindowLayout layout = SkillWindowLayout.For(f.ViewportWidth, f.ViewportHeight, strip: false);
        PlayerModalLayout window = layout.Window;
        _book.Populate(_combat);
        _moments.Observe(_combat.Growth, _book.All, f.AnimTime);
        SkillDrill drill = SkillDrill.Of(_combat, _economy);
        TrainingOffer offer = _book.Chosen is { } chosen ? TrainingOffer.Of(_combat, _economy, chosen) : default;
        RectangleF frame = PlayerModalTabs.WindowRect(in window);
        RectangleF close = GetCloseRect(in window);
        RectangleF shop = GetShopButtonRect(in window);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in frame, UiButton.Resolve(in close, f.Mouse, pointerDown), window.Scale);
        UiButton.Draw(f.SpriteBatch, f.Skin, in shop, UiButtonKind.Secondary, UiButton.Resolve(in shop, f.Mouse, pointerDown));
        _wall.DrawSkin(in f, in layout, _book, in drill);
        if (_book.Chosen is { } shown)
        {
            _page.DrawSkin(in f, in layout, shown, in drill);
            _foot.DrawSkin(in f, in layout, offer, pointerDown);
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in frame, window.Scale);
        _wall.DrawGeometry(in f, in layout, _book, _moments, in style);
        if (_book.Chosen is { } pictured)
        {
            _page.DrawGeometry(in f, in layout, pictured, _moments, in style);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawTitleBar(in f, in window, shop);
        _wall.DrawText(in f, in layout);
        if (_book.Chosen is { } written)
        {
            _page.DrawText(in f, in layout, written, in drill, style.IsOwnWorld);
            _foot.DrawText(in f, in layout, offer, _book);
        }

        f.SpriteBatch.End();
        _wall.DrawTip(in f, in layout, _book);
    }

    internal static RectangleF GetCloseRect(in PlayerModalLayout layout) =>
        UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale);

    internal static RectangleF GetShopButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF close = GetCloseRect(in layout);
        float width = MathF.Round(188f * s);
        return new RectangleF(close.X - width - MathF.Round(8f * s), layout.Oy + MathF.Round(7f * s), width, MathF.Round(24f * s));
    }

    private void DrawTitleBar(in HudWindowFrame f, in PlayerModalLayout window, RectangleF shop)
    {
        float s = window.Scale;
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, GameText.Get("skill_master.title"), window.ContentX, window.Oy, MathF.Round(200f * s), s);
        string diamonds = _diamonds.Get(
            (_economy.LocalPlayerDiamonds, GameText.Current.Version),
            static k => GameText.Format("skill_master.diamonds", TextArg.Compact("diamonds", (ulong)Math.Max(0L, k.Diamonds))));
        float width = f.Font.MeasureString(diamonds, scale: UiMetrics.BodyScale).Width;
        f.SpriteBatch.DrawOutlinedString(
            f.Font, diamonds, new Vector2(shop.X - width - MathF.Round(12f * s), window.Oy + MathF.Round(12f * s)), UiPalette.DiamondText, UiPalette.TextOutline,
            UiMetrics.BodyScale);
        UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("skill_master.shop_btn"), in shop, UiButtonState.Normal);
    }
}
