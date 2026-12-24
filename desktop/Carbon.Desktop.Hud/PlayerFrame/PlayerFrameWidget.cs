// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.PlayerFrame;

/// <summary>
/// The local player's frame at the top left: a portrait of their own look framed in the realm's colour, their name and
/// realm, and the way from this realm's power to the next on a notched gauge. A hit washes the portrait red for a moment.
/// </summary>
internal sealed class PlayerFrameWidget
{
    /// <summary>Top of the frame, the head of the left column.</summary>
    public const float Top = 8f;

    public const float Width = 232f;
    public const float Height = 52f;

    /// <summary>How long a hit washes the portrait.</summary>
    public const float HurtSeconds = 0.18f;

    private const float WellSize = 40f;
    private const float WellInset = 6f;
    private const float TextX = WellInset + WellSize + 8f;
    private const float RightPadding = 8f;
    private const float GaugeHeight = 6f;
    private const int Notches = 10;
    private const byte HurtAlpha = 110;
    private const byte HurtAlphaReduced = 40;

    private static readonly ColorRgba s_well = new(24, 32, 48, 255);
    private static readonly ColorRgba s_gauge = new(198, 168, 104, 255);
    private static readonly ColorRgba s_notch = new(8, 11, 18, 190);
    private static readonly ColorRgba s_hurt = new(200, 24, 24, HurtAlpha);

    private readonly PortraitBust _bust = new();
    private (ulong Power, int Version, ProgressionConfig? Progression) _textKey;
    private string _powerText = string.Empty;
    private string _realmText = string.Empty;
    private float _lastHealth = float.MaxValue;
    private float _hurtLeft;

    /// <summary>Gets the frame.</summary>
    public static RectangleF Rect => new(HudLeftColumn.X, Top, Width, Height);

    /// <summary>Gets the share of the way to the next realm, 0 to 1.</summary>
    internal float Progress { get; private set; }

    /// <summary>Gets the realm's tier, which picks the frame's colour.</summary>
    internal byte Tier { get; private set; } = 1;

    /// <summary>Gets the power line, "SM 1.2K / 5K"; only the first number in the last realm.</summary>
    internal string PowerText => _powerText;

    /// <summary>Gets how red the portrait is washed now; 0 when the player was not just hit.</summary>
    internal byte WashAlpha(bool reduceFlashes) => _hurtLeft > 0f ? (reduceFlashes ? HurtAlphaReduced : HurtAlpha) : (byte)0;

    /// <summary>Takes this frame's health and power.</summary>
    public void Step(IWorldReadModel world, float frameDt)
    {
        ArgumentNullException.ThrowIfNull(world);
        _hurtLeft = MathF.Max(0f, _hurtLeft - frameDt);
        float health = world.LocalPlayerHealth;
        if (health < _lastHealth - 0.5f && _lastHealth != float.MaxValue)
        {
            _hurtLeft = HurtSeconds;
        }

        _lastHealth = health;
        ProgressionConfig? progression = world.Progression?.Current;
        (ulong, int, ProgressionConfig?) key = (world.LocalPlayerPower, GameText.Current.Version, progression);
        if (key != _textKey || _powerText.Length == 0)
        {
            _textKey = key;
            this.Refresh(world.LocalPlayerPower, progression);
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF frame = Rect;
        HudPlate.Draw(spriteBatch, skin, in frame);
        skin.DrawFill(spriteBatch, Well(), s_well);
        RectangleF track = Gauge();
        skin.DrawFill(spriteBatch, in track, HudCardColors.Track);
        skin.DrawFill(spriteBatch, track with { Width = MathF.Round(track.Width * this.Progress) }, s_gauge);
        for (int i = 1; i < Notches; i++)
        {
            skin.DrawFill(spriteBatch, new RectangleF(track.X + MathF.Round(track.Width * i / Notches), track.Y, 1f, track.Height), s_notch);
        }
    }

    public void DrawGeometry(GeometryBatch batch, IWorldReadModel world, IVectorArtLibrary? art, float animTime, bool reduceFlashes)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        RectangleF well = Well();
        if (art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? rig, out CharacterPalette palette) && rig is not null)
        {
            VectorRigRenderer.DrawPortraitRig(batch, _bust.Of(rig), well.Center + new Vector2(0f, 2f), 46f, Direction8.South, "idle", animTime, palette: palette, art: art);
        }

        byte wash = this.WashAlpha(reduceFlashes);
        if (wash > 0)
        {
            batch.FillRectangle(in well, s_hurt with { A = wash });
        }

        batch.DrawRectangle(new RectangleF(well.X - 1f, well.Y - 1f, well.Width + 2f, well.Height + 2f), PowerRealmPalette.Accent(this.Tier), 2f);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, string name)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        RectangleF frame = Rect;
        float x = frame.X + TextX;
        float right = frame.Right - RightPadding;
        ColorRgba outline = UiPalette.TextOutline;
        float powerWidth = font.MeasureString(_powerText, scale: UiMetrics.CaptionScale).Width;
        spriteBatch.DrawOutlinedString(font, _powerText, new Vector2(MathF.Floor(right - powerWidth), frame.Y + 7f), UiPalette.TextMuted, outline, 1, UiMetrics.CaptionScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(x, frame.Y + 5f), right - powerWidth - x - 6f, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _realmText, new Vector2(x, frame.Y + 24f), right - x, PowerRealmPalette.Accent(this.Tier), outline, UiMetrics.CaptionScale);
    }

    private static RectangleF Well() => new(HudLeftColumn.X + WellInset, Top + WellInset, WellSize, WellSize);

    private static RectangleF Gauge() => new(
        HudLeftColumn.X + TextX,
        Top + Height - GaugeHeight - 6f,
        Width - TextX - RightPadding,
        GaugeHeight);

    private void Refresh(ulong power, ProgressionConfig? progression)
    {
        PowerRealmTierConfig? realm = progression?.PowerRealms.Resolve(power);
        PowerRealmTierConfig? next = null;
        IReadOnlyList<PowerRealmTierConfig>? tiers = progression?.PowerRealms.Tiers;
        for (int i = 0; tiers is not null && realm is not null && i < tiers.Count - 1; i++)
        {
            if (tiers[i].Tier == realm.Tier)
            {
                next = tiers[i + 1];
            }
        }

        this.Tier = realm?.Tier ?? 1;
        // Full in the last realm; empty until the realms are synced.
        this.Progress = next is null
            ? (realm is null ? 0f : 1f)
            : Math.Clamp((power - realm!.MinPower) / (float)(next.MinPower - realm.MinPower), 0f, 1f);
        _realmText = GameText.PowerRealmName(realm?.Code ?? "forsaken_stray");
        _powerText = next is null
            ? GameText.Format("hud.player_power_last", new TextArg("power", PowerNumber.Format(power)))
            : GameText.Format("hud.player_power", new TextArg("power", PowerNumber.Format(power)), new TextArg("next", PowerNumber.Format(next.MinPower)));
    }
}
