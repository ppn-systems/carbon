// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The character's skill window: the wall of skills, the page of the chosen one and the strip of the bar (ADR-048).
/// </summary>
internal sealed class ClassSkillsModalWidget
{
    private readonly IWorldCombatView _combat;
    private readonly IWorldEconomyView _economy;

    public ClassSkillsModalWidget(IWorldCombatView combat, IWorldEconomyView economy)
    {
        _combat = combat;
        _economy = economy;
        _wall = new SkillWallView(combat);
        _page = new SkillPageView(combat);
        _strip = new SkillStripView(combat);
    }

    private readonly SkillBook _book = new();
    private readonly SkillWallView _wall;
    private readonly SkillPageView _page;
    private readonly SkillStripView _strip;
    private readonly RankMoments _moments = new();
    private readonly ushort[] _equipped = new ushort[HudBarLayout.SkillBarSlotCount];

    /// <summary>Forgets what the window showed, for when it opens again.</summary>
    public void Open()
    {
        _book.Forget();
        _moments.Forget();
    }

    public bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mouse);
    }

    /// <summary>Whether <paramref name="mouse"/> is on the frame's close cross.</summary>
    public static bool TryHitTestCloseButton(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale).Contains(mouse);
    }

    public bool TryHitTestBackToInventoryButton(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.GetBackToInventoryButtonRect(in layout).Contains(mouse);
    }

    /// <summary>
    /// Takes a click on a skill, which opens its page, or on a slot of the strip: the left button puts the chosen skill
    /// there or takes it off, the right button empties it.
    /// </summary>
    /// <returns>Whether <paramref name="slot"/> is to hold <paramref name="skillId"/>.</returns>
    public bool TryHandleClick(
        IWorldCombatView combat, Vector2 mouse, int viewportWidth, int viewportHeight, bool isRightClick, out byte slot, out ushort skillId)
    {
        slot = 0;
        skillId = 0;
        _book.Populate(combat);
        combat.Growth.CopyEquippedSkillSlots(_equipped);
        SkillWindowLayout layout = SkillWindowLayout.For(viewportWidth, viewportHeight, strip: true);
        if (!isRightClick && SkillWallView.TryFind(in layout, _book, mouse, out SkillDefinition? clicked))
        {
            _book.Choose(clicked!);
            return false;
        }

        for (int i = 0; i < HudBarLayout.SkillBarSlotCount; i++)
        {
            if (!layout.BarSlot(i).Contains(mouse))
            {
                continue;
            }

            slot = (byte)i;
            if (isRightClick)
            {
                return _equipped[i] != 0;
            }

            if (!this.CanAssign(combat.Growth))
            {
                return false;
            }

            ushort chosen = _book.Chosen!.Id;
            skillId = _equipped[i] == chosen ? (ushort)0 : chosen;
            return true;
        }

        return false;
    }

    /// <summary>Lists everything of the window that the keyboard reaches and can press, in reading order.</summary>
    public void CollectFocus(HudFocusTargets targets, IWorldCombatView combat, int viewportWidth, int viewportHeight)
    {
        _book.Populate(combat);
        SkillWindowLayout layout = SkillWindowLayout.For(viewportWidth, viewportHeight, strip: true);
        PlayerModalLayout window = layout.Window;
        targets.AddFixed(PlayerModalTabs.GetBackToInventoryButtonRect(in window));
        SkillWallView.CollectFocus(targets, in layout, _book);
        for (int slot = 0; this.CanAssign(combat.Growth) && slot < HudBarLayout.SkillBarSlotCount; slot++)
        {
            targets.AddFixed(layout.BarSlot(slot));
        }

        targets.AddFixed(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in window), window.Scale));
    }

    public void Render(in HudWindowFrame f, bool pointerDown, in SkillMomentStyle style)
    {
        SkillWindowLayout layout = SkillWindowLayout.For(f.ViewportWidth, f.ViewportHeight, strip: true);
        PlayerModalLayout window = layout.Window;
        _book.Populate(_combat);
        _combat.Growth.CopyEquippedSkillSlots(_equipped);
        _moments.Observe(_combat.Growth, _book.All, f.AnimTime);
        SkillDrill drill = SkillDrill.Of(_combat, _economy);
        bool open = this.CanAssign(_combat.Growth);
        RectangleF frame = PlayerModalTabs.WindowRect(in window);
        RectangleF close = UiWindowFrame.CloseRect(in frame, window.Scale);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in frame, UiButton.Resolve(in close, f.Mouse, pointerDown), window.Scale);
        PlayerModalTabs.DrawBackToInventorySkin(f.SpriteBatch, f.Skin, in window, f.Mouse, pointerDown);
        _wall.DrawSkin(in f, in layout, _book, in drill);
        if (_book.Chosen is { } shown)
        {
            _page.DrawSkin(in f, in layout, shown, in drill);
        }

        _strip.DrawSkin(in f, in layout, _book, _equipped, open);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in frame, window.Scale);
        PlayerModalTabs.DrawBackToInventoryGeometry(f.Geometry, in window);
        _wall.DrawGeometry(in f, in layout, _book, _moments, in style);
        if (_book.Chosen is { } pictured)
        {
            _page.DrawGeometry(in f, in layout, pictured, _moments, in style);
        }

        _strip.DrawGeometry(in f, in layout, _book, _equipped, open);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, GameText.Get("hud.skills.title"), window.ContentX, window.Oy, layout.Units(200f), window.Scale);
        PlayerModalTabs.DrawBackToInventoryText(f.SpriteBatch, f.Font, in window);
        _wall.DrawText(in f, in layout);
        if (_book.Chosen is { } written)
        {
            _page.DrawText(in f, in layout, written, in drill, style.IsOwnWorld);
        }

        _strip.DrawText(in f, in layout, _equipped);
        f.SpriteBatch.End();
        _wall.DrawTip(in f, in layout, _book);
    }

    private bool CanAssign(IHeroGrowth growth) =>
        _book.Chosen is { IsPassive: false } chosen && growth.GetSkillRank(chosen.Id) > 0;
}
