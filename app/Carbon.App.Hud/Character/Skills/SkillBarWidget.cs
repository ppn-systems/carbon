// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Progression.Skills;

namespace Carbon.App.Hud.Character.Skills;

/// <summary>
/// Compact active skill bar (up to 9 slots) docked flush at the bottom-left edge of the HUD (ADR-048).
/// Renders ONLY slots that have an unlocked skill assigned (empty slots remain hidden).
/// </summary>
internal sealed class SkillBarWidget
{
    private const float SlotSize = BottomBarLayout.SkillBarSlotSize;
    private const byte TintAlpha = 56;

    private static readonly ColorRgba s_slotFill = new(255, 255, 255, 20);

    private readonly SkillTooltipBuilder _tooltip = new();
    private readonly SkillBarSlots _slots = new();
    private readonly SlotReactions _reactions;
    private bool _reduceMotion;
    private bool _reduceFlashes;
    private bool _rings = true;

    public SkillBarWidget(SlotReactions? reactions = null) => _reactions = reactions ?? new SlotReactions();

    public bool TryHitTestSkill(
        IWorldCombatView combat,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        out ushort skillId,
        bool hideBar = false)
    {
        skillId = 0;
        if (hideBar || _slots.Load(combat) == 0)
        {
            return false;
        }

        RectangleF frame = BottomBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, _slots.Count);
        for (int i = 0; frame.Contains(mousePos) && i < _slots.Count; i++)
        {
            if (BottomBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth).Contains(mousePos))
            {
                skillId = _slots.SkillId(i);
                return true;
            }
        }

        return false;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldCombatView combat,
        int viewportWidth,
        int viewportHeight,
        float animTime = 0f,
        bool reduceMotion = false,
        bool hideBar = false,
        bool reduceFlashes = false)
    {
        _reactions.Step(animTime);
        _reduceMotion = reduceMotion;
        _reduceFlashes = reduceFlashes;
        if (hideBar || _slots.Load(combat) == 0)
        {
            return;
        }

        RectangleF frame = BottomBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, _slots.Count);
        HudPlate.Draw(spriteBatch, skin, in frame);
        for (int i = 0; i < _slots.Count; i++)
        {
            int slot = _slots.Slot(i);
            _reactions.ObserveSkill(slot, _slots.SkillId(i), combat.Waits.Cooldown(_slots.SkillId(i)));
            RectangleF rect = this.PoppedRect(in frame, i, slot, viewportWidth);
            skin.DrawFill(spriteBatch, in rect, s_slotFill);
            if (SkillBarSlots.Catalog(combat).TryGet(_slots.SkillId(i), out SkillDefinition? skill))
            {
                // The skill's colour, so the slots are told apart and the veil has something to darken.
                skin.DrawFill(spriteBatch, in rect, SkillGlyphRenderer.ResolveAccentColor(skill) with { A = TintAlpha });
            }
        }
    }

    public ushort DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView combat,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool hideBar = false,
        bool rings = true)
    {
        _rings = rings;
        if (hideBar || _slots.Load(combat) == 0)
        {
            return 0;
        }

        RectangleF frame = BottomBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, _slots.Count);
        SkillDefinition? hovered = null;
        float hoveredX = frame.X;
        for (int i = 0; i < _slots.Count; i++)
        {
            RectangleF rect = BottomBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            if (!SkillBarSlots.Catalog(combat).TryGet(_slots.SkillId(i), out SkillDefinition? skill))
            {
                continue;
            }

            if (mouseScreenPos is { } mouse && rect.Contains(mouse))
            {
                hovered = skill;
                hoveredX = rect.X;
            }

            SkillSpec spec = skill.EvaluateRank(combat.Growth.GetSkillRank(skill.Id));
            int slot = _slots.Slot(i);
            // Pixel icons keep whole cells (docs/art/hud-ui.md), so a press sinks one by a unit instead of shrinking it.
            Vector2 sink = _reactions.IconScale(SlotReactions.Skill(slot), _reduceMotion) < 1f ? Vector2.UnitY : Vector2.Zero;
            SkillSlotReading reading = Read(combat, skill.Id, in spec);
            SkillSlotPainter.Draw(batch, in rect, skill, spec.VisualTier, in reading, sink, _reactions.ReadyWhite(slot, _reduceFlashes));
            if (_rings)
            {
                this.DrawRings(batch, in rect, slot, SkillGlyphRenderer.ResolveAccentColor(skill));
            }
        }

        if (hovered is null)
        {
            return 0;
        }

        this.UpdateTooltip(combat, hovered);
        RectangleF anchor = TooltipAnchor(in frame, hoveredX);
        _tooltip.DrawPanel(batch, in anchor, viewportWidth, viewportHeight, frame, frame.X);
        return hovered.Id;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldCombatView combat,
        int viewportWidth,
        int viewportHeight,
        ushort hoveredSkillId,
        bool hideBar = false)
    {
        if (hideBar || _slots.Load(combat) == 0)
        {
            return;
        }

        _tooltip.Fonts = fonts; // the panel is measured with them in the next geometry pass
        RectangleF frame = BottomBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, _slots.Count);
        SkillDefinition? hovered = null;
        float hoveredX = frame.X;

        // Pass 1 (Numeric): slot keys and waits; pass 2 (NumericCaption): mana costs.
        for (int i = 0; i < _slots.Count; i++)
        {
            RectangleF rect = BottomBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            if (!SkillBarSlots.Catalog(combat).TryGet(_slots.SkillId(i), out SkillDefinition? skill))
            {
                continue;
            }

            if (skill.Id == hoveredSkillId)
            {
                hovered = skill;
                hoveredX = rect.X;
            }

            SkillSlotText.DrawKeyOrWait(spriteBatch, fonts.Numeric, in rect, combat.Waits.Cooldown(skill.Id), _slots.Slot(i));
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            RectangleF rect = BottomBarLayout.GetSkillBarSlotRect(in frame, i, viewportWidth);
            // A waiting slot shows its number alone.
            if (SkillBarSlots.Catalog(combat).TryGet(_slots.SkillId(i), out SkillDefinition? skill) && !SkillSlotFace.IsWaiting(combat.Waits.Cooldown(skill.Id)))
            {
                SkillSlotText.DrawCost(spriteBatch, fonts.NumericCaption, in rect, Cost(combat, skill, out bool lacks), lacks);
            }
        }

        if (hovered is not null)
        {
            this.UpdateTooltip(combat, hovered);
            RectangleF anchor = TooltipAnchor(in frame, hoveredX);
            _tooltip.DrawLines(spriteBatch, fonts, in anchor, viewportWidth, viewportHeight, frame, frame.X);
        }
    }

    private static SkillSlotReading Read(IWorldCombatView combat, ushort skillId, in SkillSpec spec) => SkillSlotReading.Of(
        in spec,
        combat.Waits.Cooldown(skillId),
        combat.Waits.LockRemaining,
        combat.Waits.LockDuration,
        combat.LocalPlayerMana,
        combat.LocalPlayerMaxMana,
        combat.LocalPlayerStamina,
        combat.LocalPlayerMaxStamina);

    private static SkillSpec Cost(IWorldCombatView combat, SkillDefinition skill, out bool lacks)
    {
        SkillSpec spec = skill.EvaluateRank(combat.Growth.GetSkillRank(skill.Id));
        lacks = Read(combat, skill.Id, in spec).Lacks;
        return spec;
    }

    // A ready skill swells back to size, its slot with it.
    private RectangleF PoppedRect(in RectangleF frame, int index, int slot, int viewportWidth)
    {
        RectangleF rect = BottomBarLayout.GetSkillBarSlotRect(in frame, index, viewportWidth);
        float grow = rect.Width * (_reactions.ReadyPop(slot, _reduceMotion) - 1f) * 0.5f;
        return new RectangleF(rect.X - grow, rect.Y - grow, rect.Width + (grow * 2f), rect.Height + (grow * 2f));
    }

    private void DrawRings(GeometryBatch batch, in RectangleF rect, int slot, ColorRgba accent)
    {
        if (_reactions.TryReadyRing(slot, _reduceFlashes, out float ready))
        {
            batch.DrawRectangle(rect, accent with { A = (byte)(255f * ready) }, 2f);
        }

        PressRing.Draw(batch, _reactions, SlotReactions.Skill(slot), in rect, _reduceMotion);
    }

    // The hovered slot's column over the whole bar, so the tooltip goes above the bar and covers no other slot.
    private static RectangleF TooltipAnchor(in RectangleF frame, float slotX) => new(slotX, frame.Y, SlotSize, frame.Height);

    private void UpdateTooltip(IWorldCombatView combat, SkillDefinition skill)
    {
        byte rank = combat.Growth.GetSkillRank(skill.Id);
        _ = _tooltip.Update(skill, rank, combat.LocalPlayerMaxMana, combat.LocalPlayerMaxStamina, SkillNeed.Of(combat, skill, rank));
    }
}
