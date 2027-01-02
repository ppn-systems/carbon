// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Character;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Interface;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.App.Hud.Status;

/// <summary>
/// The local player's frame at the top left: a portrait of their own look framed in the realm's colour, their name and
/// realm, and the way from this realm's power to the next on a notched gauge. A hit washes the portrait red for a moment.
/// </summary>
internal sealed class PlayerFrameWidget
{
    /// <summary>Top of the frame, the head of the left column.</summary>
    public const float Top = 8f;

    public const float Width = RightColumnLayout.ColumnWidth;
    public const float Height = 52f;

    /// <summary>How long a hit washes the portrait.</summary>
    public const float HurtSeconds = 0.18f;

    private const float WellSize = 44f;
    private const float WellInset = 4f;
    private const float PortraitSide = 50f;
    private const float NameGap = 6f;
    private const int NameLetters = 8;
    private const float TextX = WellInset + WellSize + 8f;
    private const float RightPadding = 8f;
    private const float GaugeHeight = 6f;
    private const int Notches = 10;
    private const byte HurtAlpha = 110;
    private const byte HurtAlphaReduced = 40;

    /// <summary>The dread from which the portrait looks aside now and then.</summary>
    public const float UneasyDread = 0.7f;

    /// <summary>Seconds without a blow or a locked target after which there is no fight.</summary>
    public const float QuietSeconds = 8f;

    // A few times in an hour.
    private const float GlanceEvery = 900f;
    private const float GlanceSeconds = 1.3f;

    private static readonly ColorRgba s_gauge = new(198, 168, 104, 255);
    private static readonly ColorRgba s_notch = new(8, 11, 18, 190);
    private static readonly ColorRgba s_hurt = new(200, 24, 24, HurtAlpha);

    private readonly PortraitBust _bust = new();
    private readonly FittedAmount _power = new("hud.power_short", "power");
    private readonly PowerWayTip _tip = new();
    private (ulong Power, int Version, ProgressionConfig? Progression) _textKey;
    private string _realmText = string.Empty;
    private ulong _amount;
    private float _lastHealth = float.MaxValue;
    private float _hurtLeft;
    private float _quiet;

    /// <summary>Gets the frame.</summary>
    public static RectangleF Rect => new(RightColumnLayout.EdgeMargin, Top, Width, Height);

    /// <summary>Gets the share of the way to the next realm, 0 to 1.</summary>
    internal float Progress { get; private set; }

    /// <summary>Gets the realm's tier, which picks the frame's colour.</summary>
    internal byte Tier { get; private set; } = 1;

    /// <summary>Gets how red the portrait is washed now; 0 when the player was not just hit.</summary>
    internal byte WashAlpha(bool reduceFlashes) => _hurtLeft > 0f ? (reduceFlashes ? HurtAlphaReduced : HurtAlpha) : (byte)0;

    /// <summary>Takes this frame's health and power.</summary>
    public void Step(IWorldCombatView combat, float frameDt)
    {
        ArgumentNullException.ThrowIfNull(combat);
        _hurtLeft = MathF.Max(0f, _hurtLeft - frameDt);
        float health = combat.LocalPlayerHealth;
        _quiet = combat.LockedTargetNetworkId != 0UL ? 0f : _quiet + frameDt;
        if (health < _lastHealth - 0.5f && _lastHealth != float.MaxValue)
        {
            _hurtLeft = HurtSeconds;
            _quiet = 0f;
        }

        _lastHealth = health;
        ProgressionConfig? progression = combat.Progression?.Current;
        (ulong, int, ProgressionConfig?) key = (combat.LocalPlayerPower, GameText.Current.Version, progression);
        if (key != _textKey || _realmText.Length == 0)
        {
            _textKey = key;
            this.Refresh(combat.LocalPlayerPower, progression);
        }
    }

    /// <summary>
    /// Gets where the portrait looks: at the player, but with high dread and no fight aside for a moment, now and then.
    /// </summary>
    internal Direction8 Facing(in UnderworldMood mood)
    {
        if (mood.Dread < UneasyDread || mood.StillMotion || _quiet < QuietSeconds)
        {
            return Direction8.South;
        }

        int glance = (int)(mood.Seconds / GlanceEvery);
        return mood.Seconds - (glance * GlanceEvery) >= GlanceEvery - GlanceSeconds
            ? (glance % 2 == 0 ? Direction8.East : Direction8.West)
            : Direction8.South;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF frame = Rect;
        HudPlate.Draw(spriteBatch, skin, in frame);
        skin.DrawFill(spriteBatch, Well(), CardColors.HeroWell);
        RectangleF track = Gauge();
        skin.DrawFill(spriteBatch, in track, CardColors.Track);
        skin.DrawFill(spriteBatch, track with { Width = MathF.Round(track.Width * this.Progress) }, s_gauge);
        for (int i = 1; i < Notches; i++)
        {
            skin.DrawFill(spriteBatch, new RectangleF(track.X + MathF.Round(track.Width * i / Notches), track.Y, 1f, track.Height), s_notch);
        }
    }

    public void DrawGeometry(GeometryBatch batch, ICharacterProfile profile, IVectorArtLibrary? art, float animTime, bool reduceFlashes, UnderworldMood mood = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(profile);
        RectangleF well = Well();
        if (art is not null && CharacterLookResolver.TryResolve(art, profile.Races.Current, profile.LocalPlayerLook, out CompiledVectorRig? rig, out CharacterPalette palette) && rig is not null)
        {
            InterfaceArt.Portrait(batch, _bust.Of(rig), well.Center + new Vector2(0f, 2f), PortraitSide, art, animTime, palette: palette, facing: this.Facing(in mood));
        }

        byte wash = this.WashAlpha(reduceFlashes);
        if (wash > 0)
        {
            // The wash is part of the figure's layer, so it lies over the face and not under it.
            using ArtPixelScope scope = InterfaceArt.Scope(batch);
            batch.FillRectangle(in well, s_hurt with { A = wash });
        }

        batch.DrawRectangle(new RectangleF(well.X - 1f, well.Y - 1f, well.Width + 2f, well.Height + 2f), PowerRealmPalette.Accent(this.Tier), 2f);
    }

    /// <summary>Gets the Power line beside <paramref name="name"/>: exact while the name keeps its first letters.</summary>
    internal string PowerLine(BitmapFont font, string name)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(name);
        float line = Width - TextX - RightPadding;
        float room = line - NameGap - LeastNameWidth(font, name);
        return _power.Get(_amount, room, font, UiMetrics.CaptionScale);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, string name, Vector2? mouse, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        RectangleF frame = Rect;
        float x = frame.X + TextX;
        float right = frame.Right - RightPadding;
        ColorRgba outline = UiPalette.TextOutline;
        string power = this.PowerLine(font, name);
        float powerWidth = font.MeasureString(power, scale: UiMetrics.CaptionScale).Width;
        spriteBatch.DrawOutlinedString(font, power, new Vector2(MathF.Floor(right - powerWidth), frame.Y + 7f), UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(x, frame.Y + 5f), right - powerWidth - x - NameGap, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, _realmText, new Vector2(x, frame.Y + 24f), right - x, PowerRealmPalette.Accent(this.Tier), outline, UiMetrics.CaptionScale);
        RectangleF gauge = Gauge();
        RectangleF reach = new(gauge.X, gauge.Y - 4f, gauge.Width, gauge.Height + 8f);
        if (mouse is { } at && reach.Contains(at) && _tip.Text(_amount, _textKey.Progression) is { Length: > 0 } tip)
        {
            TextTip.Draw(spriteBatch, skin, font, tip, in reach, viewportWidth, viewportHeight);
        }
    }

    // The width the first letters of the name take, with the dots of a cut name.
    private static float LeastNameWidth(BitmapFont font, string name)
    {
        float width = font.MeasureString(name.AsSpan(0, Math.Min(NameLetters, name.Length)), scale: UiMetrics.BodyScale).Width;
        return name.Length > NameLetters ? width + font.MeasureString("..", scale: UiMetrics.BodyScale).Width : width;
    }

    private static RectangleF Well() => new(RightColumnLayout.EdgeMargin + WellInset, Top + WellInset, WellSize, WellSize);

    private static RectangleF Gauge() => new(
        RightColumnLayout.EdgeMargin + TextX,
        Top + Height - GaugeHeight - 6f,
        Width - TextX - RightPadding,
        GaugeHeight);

    private void Refresh(ulong power, ProgressionConfig? progression)
    {
        // Empty until the realms are synced.
        PowerRealmProgress? way = progression?.PowerRealms.ProgressOf(power);
        PowerRealmTierConfig? realm = way?.Current;
        this.Tier = realm?.Tier ?? 1;
        this.Progress = way?.Share ?? 0f;
        _realmText = GameText.PowerRealmName(realm?.Code ?? "forsaken_stray");
        _amount = power;
    }
}
