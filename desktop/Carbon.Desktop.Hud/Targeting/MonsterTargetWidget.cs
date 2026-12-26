// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Races;
using Carbon.Desktop.Hud.Villages;
using Carbon.Maps.Landmarks;
using Carbon.Progression.Actors;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Vitals;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Targeting;

/// <summary>
/// Top-center RPG Monster/NPC Target Frame skinned cleanly with <see cref="NineSliceUiSkin"/>, showing a live
/// vector portrait, threat rank, current vs. max HP readout, smooth ghost-damage trail, and attack telegraph glow (SRP).
/// </summary>
internal sealed class MonsterTargetWidget
{
    private const float CardW = 420f;
    private const float CardH = 74f;
    private const float BarW = CardW - 84f;

    /// <summary>Widest kind line shown whole beside the name.</summary>
    internal const float KindWidth = 104f;

    /// <summary>Text scale of the kind line.</summary>
    internal const float KindScale = 0.82f;

    /// <summary>Widest kind line when it also says the village, which the name makes room for.</summary>
    internal const float PlacedKindWidth = 190f;

    private readonly CachedText _placed = new();
    private readonly CachedText _title = new();
    private readonly BossHealthBarWidget _bossBar = new();
    private readonly TargetKindText _kinds = new();
    private readonly TargetPlateFade _fade = new();
    private RemoteEntityView _activeTarget;
    private RaceCatalog? _races;
    private CharacterPalette _palette = CharacterPalette.Default;
    private float _ghostRatio;
    private string? _village;
    private bool _hasTarget;
    private bool _isLocked;

    /// <summary>Gets the place of the card, or of the boss bar that replaces it, in the top stack.</summary>
    public TopCard Card => _fade.Opacity > 0f ? new TopCard(CardW, CardH) : _bossBar.Card;

    /// <summary>Gets or sets where the card or the boss bar starts this frame.</summary>
    public float Top
    {
        get => _bossBar.Top;
        set => _bossBar.Top = value;
    }

    public void UpdateTarget(
        IWorldReadModel world,
        CombatFeedbackTracker? feedback,
        Vector2? aimedWorldPos,
        float frameDt,
        bool reduceMotion,
        bool reduceFlashes,
        IVectorArtLibrary? art)
    {
        _hasTarget = false;
        if (feedback is not null && feedback.TryResolveTargetEntity(world, world, aimedWorldPos, out RemoteEntityView found, out float ghost))
        {
            // Kept after the target is lost, so the card fades out with what it showed.
            (_activeTarget, _ghostRatio, _hasTarget) = (found, ghost, true);
            _village = VillageOf(world, in found);
        }

        _isLocked = _hasTarget && _activeTarget.NetworkId != 0UL && _activeTarget.NetworkId == world.LockedTargetNetworkId;
        _races = world.Races.Current;

        // A boss in view (targeted or nearby) swaps the small card for the wide boss bar.
        RemoteEntityView? bossCandidate = _hasTarget ? _activeTarget : null;
        _bossBar.Update(world, in bossCandidate, frameDt, reduceMotion, reduceFlashes, art);
        if (_bossBar.IsVisible)
        {
            _hasTarget = false;
            _fade.Step(TargetPlateFade.Seconds, shown: false);
        }
        else
        {
            _fade.Step(frameDt, _hasTarget);
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth)
    {
        _bossBar.DrawSkin(spriteBatch, skin, viewportWidth);
        float opacity = _fade.Opacity;
        if (opacity <= 0f)
        {
            return;
        }

        float x = MathF.Floor((viewportWidth - CardW) * 0.5f);
        float y = this.Top;
        RectangleF card = new(x, y, CardW, CardH);
        ColorRgba edge = _activeTarget.AttackAnimRemaining > 0f ? UiPalette.HpFill : this.RankColor();
        HudPlate.Draw(spriteBatch, skin, in card, edge: edge, opacity: opacity);
        skin.DrawFill(spriteBatch, new RectangleF(x + 10f, y + 11f, 52f, 52f), HudCardColors.Well.WithAlphaFactor(opacity));
    }

    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int viewportWidth, float animTime)
    {
        _bossBar.DrawGeometry(batch, art, viewportWidth, animTime);
        float opacity = _fade.Opacity;
        if (opacity <= 0f)
        {
            return;
        }

        float x = MathF.Floor((viewportWidth - CardW) * 0.5f);
        float y = this.Top;

        RectangleF pBox = new(x + 10f, y + 11f, 52f, 52f);
        CompiledVectorRig? rig = ResolveRig(art, _races, in _activeTarget, out _palette);
        if (rig is not null && opacity >= 0.5f)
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

        batch.FillRectangle(new RectangleF(barX - 1f, barY - 1f, BarW + 2f, barH + 2f), UiPalette.BarRim.WithAlphaFactor(opacity));
        batch.FillRectangle(new RectangleF(barX, barY, BarW, barH), UiPalette.SlotFill.WithAlphaFactor(opacity));
        if (ghost > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(barX, barY, BarW * ghost, barH), UiPalette.BorderActive.WithAlphaFactor(opacity));
        }

        if (ratio > 0.004f)
        {
            ColorRgba fill = _activeTarget.Kind == EntityKind.Npc
                ? UiPalette.XpFill
                : UiPalette.HpFill;
            batch.FillRectangle(new RectangleF(barX, barY, BarW * ratio, barH), fill.WithAlphaFactor(opacity));
            batch.FillRectangle(new RectangleF(barX, barY, BarW * ratio, 3f), UiPalette.BarHighlight.WithAlphaFactor(opacity));
            batch.FillRectangle(new RectangleF(barX, barY + (barH * 0.58f), BarW * ratio, barH * 0.42f), new ColorRgba(20, 0, 4, 90).WithAlphaFactor(opacity));
        }

        for (int seg = 1; seg <= 3; seg++)
        {
            float tx = MathF.Floor(barX + (BarW * (seg * 0.25f)));
            batch.FillRectangle(new RectangleF(tx, barY, 1f, barH), new ColorRgba(8, 10, 14, 145).WithAlphaFactor(opacity));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IVectorArtLibrary? art, int viewportWidth)
    {
        _bossBar.DrawText(spriteBatch, fonts, viewportWidth);
        float opacity = _fade.Opacity;
        if (opacity <= 0f)
        {
            return;
        }

        BitmapFont uiFont = fonts.Ui;
        BitmapFont titleFont = _activeTarget.Kind == EntityKind.Monster && _activeTarget.Rank == MonsterRank.Boss
            ? fonts.Display
            : uiFont;
        BitmapFont numericFont = fonts.Numeric;

        float x = MathF.Floor((viewportWidth - CardW) * 0.5f);
        float y = this.Top;
        ColorRgba black = UiPalette.TextOutline.WithAlphaFactor(opacity);

        CompiledVectorRig? rig = ResolveRig(art, _races, in _activeTarget, out _palette);
        ushort displayLv = _activeTarget.Level > 0 ? _activeTarget.Level : (rig is not null ? rig.Level : (ushort)1);
        (ColorRgba rankAccent, string rankKey) = _activeTarget.Kind == EntityKind.Monster
            ? UiPalette.ResolveMonsterRankAppearance(_activeTarget.Rank)
            : (UiPalette.TextWarm, string.Empty);

        string subtitle = _isLocked
            ? GameText.Get("hud.target.locked")
            : (!string.IsNullOrEmpty(rankKey) && GameText.Current.TryGet(rankKey, out string rankLabel)
                ? rankLabel
                : _kinds.Resolve(_activeTarget.Kind, _activeTarget.ArchetypeId, rig?.Id));
        float kindWidth = KindWidth;
        if (_village is { } place && !_isLocked)
        {
            subtitle = _placed.Format("village_place.kind_at", new TextArg("kind", subtitle), new TextArg("village", place));
            kindWidth = PlacedKindWidth;
        }

        ColorRgba nameColor = _activeTarget.Kind == EntityKind.Npc
            ? UiPalette.TextWarm
            : (_activeTarget.Rank != MonsterRank.Normal ? rankAccent : UiPalette.TextPrimary);

        const float titleScale = 0.92f;
        Span<char> subScratch = stackalloc char[128];
        ReadOnlySpan<char> safeSub = UiText.TruncateToWidth(uiFont, subtitle, kindWidth, subScratch, out TextMeasureOutcome subSize, KindScale);
        float maxNameWidth = MathF.Max(90f, CardW - 72f - subSize.Width - 20f);
        string titleRaw = displayLv > 0
            ? _title.Format("hud.target.title_level", new TextArg("level", displayLv), new TextArg("name", _activeTarget.Name))
            : _activeTarget.Name;

        UiText.DrawTruncatedOutlinedString(spriteBatch, titleFont, titleRaw, new Vector2(x + 70f, y + 13f), maxNameWidth, nameColor.WithAlphaFactor(opacity), black, titleScale);
        spriteBatch.DrawOutlinedString(uiFont, safeSub, new Vector2(x + CardW - subSize.Width - 14f, y + 15f), UiPalette.TextMuted.WithAlphaFactor(opacity), black, 1, KindScale);

        int curHp = (int)MathF.Ceiling(_activeTarget.CurrentHealth);
        int maxHp = (int)MathF.Ceiling(MathF.Max(1f, _activeTarget.MaxHealth));
        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hpText = VitalsClusterWidget.FormatCompactRatio(hpBuffer, curHp, maxHp);
        UiText.DrawCenteredText(spriteBatch, numericFont, hpText, new RectangleF(x + 70f, y + 40f, BarW, 20f), UiPalette.TextPrimary.WithAlphaFactor(opacity), black, 1f);
    }

    // The village a guard or a trader stands in; a monster or anyone else is not said to be of one.
    private static string? VillageOf(IWorldReadModel world, in RemoteEntityView target)
    {
        if (target.Kind != EntityKind.Npc || !NpcCatalog.Embedded.TryGetSpec(target.ArchetypeId, out NpcArchetypeSpec spec) ||
            (spec.Capabilities & (NpcCapabilities.TownGuard | NpcCapabilities.Trader)) == 0)
        {
            return null;
        }

        float size = world.ChunkWorld.TileSize;
        return VillageLookup.TryGetAt(world, (int)MathF.Floor(target.Position.X / size), (int)MathF.Floor(target.Position.Y / size), out PointOfInterest village)
            ? VillageNames.Of(world.WorldSeed, village.Type, village.TileX, village.TileY)
            : null;
    }

    private ColorRgba RankColor() => _activeTarget.Kind == EntityKind.Monster
        ? UiPalette.ResolveMonsterRankAppearance(_activeTarget.Rank).Accent
        : (_activeTarget.Kind == EntityKind.Npc ? HudCardColors.Brass : UiPalette.TextMuted);

    private static CompiledVectorRig? ResolveRig(IVectorArtLibrary? art, RaceCatalog? races, in RemoteEntityView target, out CharacterPalette palette)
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
