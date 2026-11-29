// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Races;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Top-center RPG Monster/NPC Target Frame skinned cleanly with <see cref="CarbonUiSkin"/>, showing a live
/// vector portrait, threat rank, current vs. max HP readout, smooth ghost-damage trail, and attack telegraph glow (SRP).
/// </summary>
internal sealed class MonsterTargetWidget
{
    private const float CardW = 376f;
    private const float CardH = 74f;
    private const float BarW = CardW - 84f;

    private readonly CachedText _title = new();
    private RemoteEntityView _activeTarget;
    private RaceCatalog? _races;
    private CharacterPalette _palette = CharacterPalette.Default;
    private float _ghostRatio;
    private bool _hasTarget;
    private bool _isLocked;

    public void UpdateTarget(IWorldReadModel world, CombatFeedbackTracker? feedback, Vector2? aimedWorldPos)
    {
        if (feedback is not null)
        {
            _hasTarget = feedback.TryResolveTargetEntity(world, world, aimedWorldPos, out _activeTarget, out _ghostRatio);
        }
        else
        {
            _hasTarget = false;
        }

        _isLocked = _hasTarget && _activeTarget.NetworkId != 0UL && _activeTarget.NetworkId == world.LockedTargetNetworkId;
        _races = world.Races.Current;
    }

    public void DrawSkin(SpriteBatch spriteBatch, CarbonUiSkin skin, int viewportWidth)
    {
        if (!_hasTarget)
        {
            return;
        }

        float x = MathF.Floor((viewportWidth - CardW) * 0.5f);
        const float y = 14f;
        ColorRgba frameBorder = _activeTarget.AttackAnimRemaining > 0f
            ? CarbonUiPalette.HpFill
            : CarbonUiPalette.BorderOuter;
        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, new RectangleF(x, y, CardW, CardH), CarbonUiPalette.WindowFill, frameBorder);
        skin.DrawSlot(spriteBatch, new RectangleF(x + 10f, y + 11f, 52f, 52f), CarbonUiPalette.SlotFill, frameBorder);
    }

    public void DrawGeometry(GeometryBatch batch, IVectorArtStore? art, int viewportWidth, float animTime)
    {
        if (!_hasTarget)
        {
            return;
        }

        float x = MathF.Floor((viewportWidth - CardW) * 0.5f);
        const float y = 14f;

        RectangleF pBox = new(x + 10f, y + 11f, 52f, 52f);
        CompiledVectorRig? rig = ResolveRig(art, _races, in _activeTarget, out _palette);
        if (rig is not null)
        {
            VectorRigRenderer.DrawPortraitRig(
                batch,
                rig,
                new Vector2(pBox.X + 26f, pBox.Y + 26f),
                boxSize: 44f,
                Direction8.South,
                _activeTarget.AttackAnimRemaining > 0f ? "attack" : "idle",
                animTime,
                palette: _palette,
                art: art);
        }

        float barX = x + 70f;
        float barY = y + 40f;
        const float barH = 20f;
        float maxHp = MathF.Max(1f, _activeTarget.MaxHealth);
        float ratio = Math.Clamp(_activeTarget.CurrentHealth / maxHp, 0f, 1f);
        float ghost = Math.Clamp(_ghostRatio, ratio, 1f);

        batch.FillRectangle(new RectangleF(barX - 1f, barY - 1f, BarW + 2f, barH + 2f), new ColorRgba(8, 10, 14, 245));
        batch.FillRectangle(new RectangleF(barX, barY, BarW, barH), CarbonUiPalette.SlotFill);
        if (ghost > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(barX, barY, BarW * ghost, barH), CarbonUiPalette.BorderActive);
        }

        if (ratio > 0.004f)
        {
            ColorRgba fill = _activeTarget.Kind == EntityKind.Npc
                ? CarbonUiPalette.XpFill
                : CarbonUiPalette.HpFill;
            batch.FillRectangle(new RectangleF(barX, barY, BarW * ratio, barH), fill);
            batch.FillRectangle(new RectangleF(barX, barY, BarW * ratio, 3f), new ColorRgba(255, 255, 255, 55));
        }

        for (int seg = 1; seg <= 3; seg++)
        {
            float tx = MathF.Floor(barX + (BarW * (seg * 0.25f)));
            batch.FillRectangle(new RectangleF(tx, barY, 1f, barH), new ColorRgba(8, 10, 14, 145));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IVectorArtStore? art, int viewportWidth)
    {
        if (!_hasTarget)
        {
            return;
        }

        BitmapFont uiFont = fonts.Ui;
        BitmapFont titleFont = _activeTarget.Kind == EntityKind.Monster && _activeTarget.Rank == MonsterRank.Boss
            ? fonts.Display
            : uiFont;
        BitmapFont numericFont = fonts.Numeric;

        float x = MathF.Floor((viewportWidth - CardW) * 0.5f);
        const float y = 14f;
        ColorRgba black = CarbonUiPalette.TextOutline;

        CompiledVectorRig? rig = ResolveRig(art, _races, in _activeTarget, out _palette);
        ushort displayLv = _activeTarget.Level > 0 ? _activeTarget.Level : (rig is not null ? rig.Level : (ushort)1);
        (ColorRgba rankAccent, string rankKey) = _activeTarget.Kind == EntityKind.Monster
            ? CarbonUiPalette.ResolveMonsterRankAppearance(_activeTarget.Rank)
            : (CarbonUiPalette.TextWarm, string.Empty);

        string subtitle = _isLocked
            ? GameText.Get("hud.target.locked")
            : (!string.IsNullOrEmpty(rankKey) && GameText.Current.TryGet(rankKey, out string rankLabel)
                ? rankLabel
                : (rig is not null && !string.IsNullOrWhiteSpace(rig.Subtitle)
                    ? rig.Subtitle
                    : GameText.Get(_activeTarget.Kind == EntityKind.Npc ? "hud.target.npc" : "hud.target.hostile")));

        ColorRgba nameColor = _activeTarget.Kind == EntityKind.Npc
            ? CarbonUiPalette.TextWarm
            : (_activeTarget.Rank != MonsterRank.Normal ? rankAccent : CarbonUiPalette.TextPrimary);

        const float subScale = 0.82f;
        const float titleScale = 0.92f;
        string safeSub = CarbonUiSkin.TruncateToWidth(uiFont, subtitle, 104f, subScale);
        TextMeasureOutcome subSize = uiFont.MeasureString(safeSub, TextLayoutOptions.Default, subScale);
        float maxNameWidth = MathF.Max(90f, CardW - 72f - subSize.Width - 20f);
        string fullTitle = CarbonUiSkin.TruncateToWidth(
            titleFont,
            displayLv > 0 ? _title.Format("hud.target.title_level", new TextArg("level", displayLv), new TextArg("name", _activeTarget.Name)) : _activeTarget.Name,
            maxNameWidth,
            titleScale);

        spriteBatch.DrawOutlinedString(titleFont, fullTitle, new Vector2(x + 70f, y + 13f), nameColor, black, 1, titleScale);
        spriteBatch.DrawOutlinedString(uiFont, safeSub, new Vector2(x + CardW - subSize.Width - 14f, y + 15f), CarbonUiPalette.TextMuted, black, 1, subScale);

        int curHp = (int)MathF.Ceiling(_activeTarget.CurrentHealth);
        int maxHp = (int)MathF.Ceiling(MathF.Max(1f, _activeTarget.MaxHealth));
        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hpText = Inventory.VitalsClusterWidget.FormatCompactRatio(hpBuffer, curHp, maxHp);
        CarbonUiSkin.DrawCenteredText(spriteBatch, numericFont, hpText, new RectangleF(x + 70f, y + 40f, BarW, 20f), CarbonUiPalette.TextPrimary, black, 1f);
    }

    private static CompiledVectorRig? ResolveRig(IVectorArtStore? art, RaceCatalog? races, in RemoteEntityView target, out CharacterPalette palette)
    {
        palette = CharacterPalette.Default;
        if (art is null)
        {
            return null;
        }

        if (target.Kind == EntityKind.Monster && art.TryGetMonster(target.ArchetypeId, out CompiledVectorRig? mr))
        {
            return mr;
        }

        if (target.Kind == EntityKind.Npc && art.TryGetNpc(target.ArchetypeId, out CompiledVectorRig? nr))
        {
            return nr;
        }

        if (target.Kind == EntityKind.Player && CharacterLookResolver.TryResolve(art, races, target.Look, out CompiledVectorRig? cr, out palette))
        {
            return cr;
        }

        return null;
    }
}
