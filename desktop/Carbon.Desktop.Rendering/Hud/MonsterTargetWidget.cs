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
/// Top-center RPG Monster/NPC Target Frame skinned cleanly with <see cref="NineSliceUiSkin"/>, showing a live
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
    private bool _showAddFriend;
    private bool _showInvite;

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

    /// <summary>Gets the targeted player's name, or empty when the target is not another player (ADR-060).</summary>
    public string TargetPlayerName => _hasTarget && _activeTarget.Kind == EntityKind.Player ? _activeTarget.Name ?? string.Empty : string.Empty;

    /// <summary>Chooses which social buttons sit under a player target (ADR-060): Add friend, Invite to guild.</summary>
    /// <param name="showAddFriend">Whether the target is not a friend yet.</param>
    /// <param name="showInvite">Whether the local player may invite and the target is not in their guild.</param>
    public void SetSocialActions(bool showAddFriend, bool showInvite)
    {
        _showAddFriend = showAddFriend;
        _showInvite = showInvite;
    }

    /// <summary>Gets the social button under the mouse (ADR-060): 1 = Add friend, 2 = Invite to guild, 0 = none.</summary>
    /// <param name="mouse">Mouse on the canvas.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <returns>The button.</returns>
    public int HitSocialAction(Vector2 mouse, int viewportWidth)
    {
        if (this.TargetPlayerName.Length == 0)
        {
            return 0;
        }

        if (_showAddFriend && GetSocialButtonRect(viewportWidth, 0).Contains(mouse))
        {
            return 1;
        }

        return _showInvite && GetSocialButtonRect(viewportWidth, _showAddFriend ? 1 : 0).Contains(mouse) ? 2 : 0;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth)
    {
        if (!_hasTarget)
        {
            return;
        }

        if (this.TargetPlayerName.Length > 0)
        {
            int slot = 0;
            if (_showAddFriend)
            {
                skin.DrawButton(spriteBatch, GetSocialButtonRect(viewportWidth, slot++), UiPalette.SlotFill, UiPalette.BorderSubtle);
            }

            if (_showInvite)
            {
                skin.DrawButton(spriteBatch, GetSocialButtonRect(viewportWidth, slot), UiPalette.SlotFill, UiPalette.BorderSubtle);
            }
        }

        float x = MathF.Floor((viewportWidth - CardW) * 0.5f);
        const float y = 14f;
        ColorRgba frameBorder = _activeTarget.AttackAnimRemaining > 0f
            ? UiPalette.HpFill
            : UiPalette.BorderOuter;
        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, new RectangleF(x, y, CardW, CardH), UiPalette.WindowFill, frameBorder);
        skin.DrawSlot(spriteBatch, new RectangleF(x + 10f, y + 11f, 52f, 52f), UiPalette.SlotFill, frameBorder);
    }

    public void DrawGeometry(GeometryBatch batch, IVectorArtStore? art, int viewportWidth, float animTime)
    {
        if (!_hasTarget)
        {
            return;
        }

        if (this.TargetPlayerName.Length > 0)
        {
            int slot = 0;
            if (_showAddFriend)
            {
                DrawAddFriendIcon(batch, GetSocialButtonRect(viewportWidth, slot++));
            }

            if (_showInvite)
            {
                DrawGuildIcon(batch, GetSocialButtonRect(viewportWidth, slot));
            }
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
        batch.FillRectangle(new RectangleF(barX, barY, BarW, barH), UiPalette.SlotFill);
        if (ghost > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(barX, barY, BarW * ghost, barH), UiPalette.BorderActive);
        }

        if (ratio > 0.004f)
        {
            ColorRgba fill = _activeTarget.Kind == EntityKind.Npc
                ? UiPalette.XpFill
                : UiPalette.HpFill;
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
        ColorRgba black = UiPalette.TextOutline;

        CompiledVectorRig? rig = ResolveRig(art, _races, in _activeTarget, out _palette);
        ushort displayLv = _activeTarget.Level > 0 ? _activeTarget.Level : (rig is not null ? rig.Level : (ushort)1);
        (ColorRgba rankAccent, string rankKey) = _activeTarget.Kind == EntityKind.Monster
            ? UiPalette.ResolveMonsterRankAppearance(_activeTarget.Rank)
            : (UiPalette.TextWarm, string.Empty);

        string subtitle = _isLocked
            ? GameText.Get("hud.target.locked")
            : (!string.IsNullOrEmpty(rankKey) && GameText.Current.TryGet(rankKey, out string rankLabel)
                ? rankLabel
                : (rig is not null && !string.IsNullOrWhiteSpace(rig.Subtitle)
                    ? rig.Subtitle
                    : GameText.Get(_activeTarget.Kind == EntityKind.Npc ? "hud.target.npc" : "hud.target.hostile")));

        ColorRgba nameColor = _activeTarget.Kind == EntityKind.Npc
            ? UiPalette.TextWarm
            : (_activeTarget.Rank != MonsterRank.Normal ? rankAccent : UiPalette.TextPrimary);

        const float subScale = 0.82f;
        const float titleScale = 0.92f;
        string safeSub = NineSliceUiSkin.TruncateToWidth(uiFont, subtitle, 104f, subScale);
        TextMeasureOutcome subSize = uiFont.MeasureString(safeSub, TextLayoutOptions.Default, subScale);
        float maxNameWidth = MathF.Max(90f, CardW - 72f - subSize.Width - 20f);
        string fullTitle = NineSliceUiSkin.TruncateToWidth(
            titleFont,
            displayLv > 0 ? _title.Format("hud.target.title_level", new TextArg("level", displayLv), new TextArg("name", _activeTarget.Name)) : _activeTarget.Name,
            maxNameWidth,
            titleScale);

        spriteBatch.DrawOutlinedString(titleFont, fullTitle, new Vector2(x + 70f, y + 13f), nameColor, black, 1, titleScale);
        spriteBatch.DrawOutlinedString(uiFont, safeSub, new Vector2(x + CardW - subSize.Width - 14f, y + 15f), UiPalette.TextMuted, black, 1, subScale);

        int curHp = (int)MathF.Ceiling(_activeTarget.CurrentHealth);
        int maxHp = (int)MathF.Ceiling(MathF.Max(1f, _activeTarget.MaxHealth));
        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hpText = Inventory.VitalsClusterWidget.FormatCompactRatio(hpBuffer, curHp, maxHp);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, numericFont, hpText, new RectangleF(x + 70f, y + 40f, BarW, 20f), UiPalette.TextPrimary, black, 1f);
    }

    /// <summary>The social buttons sit in a row under the card's right end (ADR-060).</summary>
    private static RectangleF GetSocialButtonRect(int viewportWidth, int slot)
    {
        const float size = 24f;
        float right = MathF.Floor((viewportWidth - CardW) * 0.5f) + CardW;
        return new RectangleF(right - ((slot + 1) * (size + 4f)) + 4f, 14f + CardH + 4f, size, size);
    }

    /// <summary>A person with a plus: Add friend.</summary>
    private static void DrawAddFriendIcon(GeometryBatch batch, RectangleF r)
    {
        Vector2 c = new(r.X + (r.Width * 0.5f) - 2f, r.Y + (r.Height * 0.5f));
        ColorRgba body = new(186, 230, 253, 255);
        batch.FillCircle(new Vector2(c.X, c.Y - 4f), 3.5f, body, 12);
        batch.FillTriangle(new Vector2(c.X - 6f, c.Y + 7f), new Vector2(c.X, c.Y), new Vector2(c.X + 6f, c.Y + 7f), body);
        ColorRgba plus = new(74, 222, 128, 255);
        batch.FillRectangle(new RectangleF(c.X + 5f, c.Y - 6f, 6f, 2f), plus);
        batch.FillRectangle(new RectangleF(c.X + 7f, c.Y - 8f, 2f, 6f), plus);
    }

    /// <summary>A banner: Invite to guild.</summary>
    private static void DrawGuildIcon(GeometryBatch batch, RectangleF r)
    {
        Vector2 c = new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));
        ColorRgba pole = new(203, 213, 225, 255);
        ColorRgba cloth = new(124, 216, 146, 255);
        batch.FillRectangle(new RectangleF(c.X - 6f, c.Y - 8f, 2f, 16f), pole);
        Span<Vector2> banner =
        [
            new(c.X - 4f, c.Y - 7f),
            new(c.X + 7f, c.Y - 7f),
            new(c.X + 7f, c.Y + 3f),
            new(c.X + 1.5f, c.Y),
            new(c.X - 4f, c.Y + 3f),
        ];
        batch.FillTriangle(banner[0], banner[1], banner[3], cloth);
        batch.FillTriangle(banner[1], banner[2], banner[3], cloth);
        batch.FillTriangle(banner[0], banner[3], banner[4], cloth);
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
