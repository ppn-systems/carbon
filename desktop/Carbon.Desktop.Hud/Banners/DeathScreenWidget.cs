// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The death screen (ADR-031): darkens and drains colour from the world, then shows the localized "You died" title,
/// the killer or cause, the dropped gold with its countdown (ADR-122 D1), and a Respawn button, centred over a red vignette (Enter also respawns).
/// The server alone decides the death and the respawn; this only draws <see cref="DeathView"/>.
/// </summary>
internal sealed class DeathScreenWidget
{
    /// <summary>Panel width.</summary>
    public const float PanelWidth = 560f;

    /// <summary>Panel height.</summary>
    public const float PanelHeight = 232f;

    private const float ButtonWidth = 240f;
    private const float ButtonHeight = 52f;
    private const float ButtonGap = 20f;
    private const float ButtonBottomMargin = 20f;

    private static readonly ColorRgba s_veil = new(18, 18, 22, 168);
    private static readonly ColorRgba s_vignetteCenter = new(70, 8, 12, 0);
    private static readonly ColorRgba s_vignetteEdge = new(46, 4, 8, 210);
    private static readonly ColorRgba s_title = new(232, 86, 86, 255);

    private readonly CachedText _killedBy = new();
    private readonly CachedText _diamondsText = new();
    private readonly CachedText _priceText = new();
    private readonly CachedText _spawnSubtext = new();
    private readonly CachedText _lootText = new();
    private string _lootTime = string.Empty;
    private int _lootSeconds = -1;

    /// <summary>Returns the free Return to Spawn button rectangle for a viewport.</summary>
    public static RectangleF GetRespawnButtonRect(int viewportWidth, int viewportHeight)
    {
        (float x, float y) = Origin(viewportWidth, viewportHeight);
        float startX = x + ((PanelWidth - ((ButtonWidth * 2f) + ButtonGap)) * 0.5f);
        return new RectangleF(startX, y + PanelHeight - ButtonHeight - ButtonBottomMargin, ButtonWidth, ButtonHeight);
    }

    /// <summary>Returns the revive-on-the-spot button rectangle for a viewport.</summary>
    public static RectangleF GetReviveInPlaceButtonRect(int viewportWidth, int viewportHeight)
    {
        RectangleF spawn = GetRespawnButtonRect(viewportWidth, viewportHeight);
        return new RectangleF(spawn.X + ButtonWidth + ButtonGap, spawn.Y, ButtonWidth, ButtonHeight);
    }

    public static void DrawVeil(GeometryBatch batch, int viewportWidth, int viewportHeight, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        RectangleF screen = new(0f, 0f, viewportWidth, viewportHeight);
        batch.FillRectangle(screen, s_veil.WithAlphaFactor(opacity));

        // A red vignette darkening toward the edges keeps the eye on the centred dialog; the circle reaches every corner.
        Vector2 center = new(viewportWidth * 0.5f, viewportHeight * 0.5f);
        batch.FillRadialGradient(center, center.Length(), s_vignetteCenter, s_vignetteEdge.WithAlphaFactor(opacity), 48);
    }

    /// <summary>Draws the dialog and its two buttons; <paramref name="quiet"/> ones take no press yet, or no more.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, bool quiet, int viewportWidth, int viewportHeight, Vector2? mouse, bool affordable)
    {
        ArgumentNullException.ThrowIfNull(skin);
        (float x, float y) = Origin(viewportWidth, viewportHeight);
        UiWindowFrame.DrawDialog(spriteBatch, skin, new RectangleF(x, y, PanelWidth, PanelHeight));

        RectangleF spawnBtn = GetRespawnButtonRect(viewportWidth, viewportHeight);
        UiButton.Draw(spriteBatch, skin, in spawnBtn, UiButtonKind.Primary, UiButton.Resolve(in spawnBtn, mouse, pointerDown: false, !quiet));
        RectangleF reviveBtn = GetReviveInPlaceButtonRect(viewportWidth, viewportHeight);
        UiButton.Draw(spriteBatch, skin, in reviveBtn, UiButtonKind.Secondary, UiButton.Resolve(in reviveBtn, mouse, pointerDown: false, !quiet && affordable));
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in DeathView death,
        bool pending,
        int viewportWidth,
        int viewportHeight,
        long diamonds = 0L,
        BitmapFont? titleFont = null,
        float titleOpacity = 1f,
        float titleOffsetY = 0f,
        bool asleep = false)
    {
        (float x, float y) = Origin(viewportWidth, viewportHeight);
        ColorRgba outline = UiPalette.TextOutline;
        DeathScreenText text = this.GetText(in death, pending, diamonds);
        bool affordable = death.AffordsRevival(diamonds);
        if (titleOpacity > 0f)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, titleFont ?? font, text.Title, new RectangleF(x, y + 12f + titleOffsetY, PanelWidth, 42f), s_title.WithAlphaFactor(titleOpacity), outline.WithAlphaFactor(titleOpacity), 2f);
        }
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text.Cause, new RectangleF(x, y + 60f, PanelWidth, 24f), UiPalette.TextPrimary, outline, 1f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text.DiamondsLine, new RectangleF(x, y + 90f, PanelWidth, 24f), affordable ? UiPalette.DiamondText : UiPalette.TextMuted, outline, 0.9f);
        if (text.LootLine.Length > 0)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text.LootLine, new RectangleF(x, y + 114f, PanelWidth, 22f), UiPalette.TextWarm, outline, 0.9f);
        }

        RectangleF spawnBtn = GetRespawnButtonRect(viewportWidth, viewportHeight);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text.Button, new RectangleF(spawnBtn.X + 4f, spawnBtn.Y + 4f, spawnBtn.Width - 8f, 24f), asleep ? UiPalette.TextDisabled : UiPalette.TextPrimary, outline, 0.95f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text.SpawnSubtext, new RectangleF(spawnBtn.X + 4f, spawnBtn.Y + 26f, spawnBtn.Width - 8f, 20f), asleep ? UiPalette.TextDisabled : UiPalette.TextMuted, outline, 0.8f);

        RectangleF reviveBtn = GetReviveInPlaceButtonRect(viewportWidth, viewportHeight);
        ColorRgba reviveTitleColor = affordable && !pending && !asleep ? UiPalette.TextPrimary : UiPalette.TextDisabled;
        ColorRgba reviveCostColor = affordable && !pending && !asleep ? UiPalette.DiamondText : UiPalette.TextDisabled;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text.ReviveHereButton, new RectangleF(reviveBtn.X + 4f, reviveBtn.Y + 4f, reviveBtn.Width - 8f, 24f), reviveTitleColor, outline, 0.95f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text.ReviveHereSubtext, new RectangleF(reviveBtn.X + 4f, reviveBtn.Y + 26f, reviveBtn.Width - 8f, 20f), reviveCostColor, outline, 0.8f);
    }

    /// <summary>Gets every line <see cref="DrawText"/> draws for <paramref name="death"/>, in drawing order.</summary>
    internal DeathScreenText GetText(in DeathView death, bool pending, long diamonds = 0L) => new(
        GameText.Get("death.title"),
        this.DescribeCause(in death),
        GameText.Get(pending ? "death.respawning" : "death.respawn"),
        _spawnSubtext.Format("death.respawn_free", new TextArg("key", GameText.Get("settings.key.confirm"))),
        GameText.Get(pending ? "death.respawning" : "death.revive_here"),
        this.DescribePrice(death.ReviveDiamonds),
        this.DescribeDiamonds(in death, diamonds),
        this.DescribeLoot(in death));

    private string DescribePrice(int price) => price > 0
        ? _priceText.Format(price == 1 ? "death.revive_here_cost.one" : "death.revive_here_cost.other", new TextArg("count", price))
        : GameText.Get("death.revive_here_free");

    // A free revival needs no purse; a short one says why the button is dark.
    private string DescribeDiamonds(in DeathView death, long diamonds)
    {
        if (death.ReviveDiamonds <= 0)
        {
            return string.Empty;
        }

        return death.AffordsRevival(diamonds)
            ? _diamondsText.Format("death.your_diamonds", new TextArg("count", diamonds))
            : GameText.Get("death.no_diamonds");
    }

    // Formats a new string only when the second shown changes.
    private string DescribeLoot(in DeathView death)
    {
        if (death.GoldDropped <= 0L || death.Loot?.SecondsLeft is not (int seconds and > 0))
        {
            return string.Empty;
        }

        if (seconds != _lootSeconds)
        {
            _lootSeconds = seconds;
            _lootTime = DurationTextFormatter.FormatClock(seconds);
        }

        return _lootText.Format("death.gold_dropped", new TextArg("gold", death.GoldDropped), new TextArg("time", _lootTime));
    }

    private static (float X, float Y) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelWidth) * 0.5f), MathF.Floor((viewportHeight - PanelHeight) * 0.5f));

    internal string DescribeCause(in DeathView death) => death.Cause switch
    {
        DeathCause.Monster when death.KillerNameKey is { Length: > 0 } key => _killedBy.Format("death.killed_by", new TextArg("name", GameText.Get(key))),
        DeathCause.Starvation => GameText.Get("death.cause.starvation"),
        DeathCause.Drowning => GameText.Get("death.cause.drowning"),
        DeathCause.Unknown or DeathCause.Monster => GameText.Get("death.cause.unknown"),
        _ => GameText.Get("death.cause.unknown"),
    };
}
