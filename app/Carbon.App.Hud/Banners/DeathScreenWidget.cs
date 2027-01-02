// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.Contracts.Entities.Death;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// Draws the window of a death (ADR-031): the cause, the dropped gold with its countdown (ADR-122 D1) and the two ways
/// back; or, in a rift, the wait until the hero stands again. Where it stands is <see cref="DeathWindowLayout"/>, when is
/// <see cref="DeathMotion"/>. The server alone decides the death and the respawn.
/// </summary>
internal sealed class DeathScreenWidget
{
    private static readonly ColorRgba s_bar = UiPalette.DangerBorder.WithAlpha(255);

    private readonly CachedText _killedBy = new();
    private readonly CachedText _diamondsText = new();
    private readonly CachedText _priceText = new();
    private readonly CachedText _spawnSubtext = new();
    private readonly CachedText _lootText = new();
    private readonly CachedText _wait = new();
    private string _lootTime = string.Empty;
    private int _lootSeconds = -1;

    /// <summary>Gets the window of a death with <paramref name="text"/>.</summary>
    internal static RectangleF Panel(int viewportWidth, int viewportHeight, in DeathScreenText text) =>
        DeathWindowLayout.Panel(viewportWidth, viewportHeight, Notes(in text));

    /// <summary>Draws the plate and the two buttons, <paramref name="offsetY"/> below their places.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in DeathView death,
        bool pending,
        long diamonds,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float opacity,
        float offsetY)
    {
        ArgumentNullException.ThrowIfNull(skin);
        DeathScreenText text = this.GetText(in death, pending, diamonds, !skin.Mood.IsNeutral);
        RectangleF panel = Panel(viewportWidth, viewportHeight, in text);
        HudPlate.Draw(spriteBatch, skin, Below(panel, offsetY), edge: s_bar, opacity: opacity);

        RectangleF spawn = DeathWindowLayout.Respawn(viewportWidth, viewportHeight);
        UiButton.Draw(spriteBatch, skin, Below(spawn, offsetY), UiButtonKind.Primary, UiButton.Resolve(in spawn, mouse, pointerDown: false, !pending), opacity);
        RectangleF revive = DeathWindowLayout.ReviveHere(viewportWidth, viewportHeight);
        UiButton.Draw(
            spriteBatch, skin, Below(revive, offsetY), UiButtonKind.Secondary,
            UiButton.Resolve(in revive, mouse, pointerDown: false, !pending && death.AffordsRevival(diamonds)), opacity);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in DeathView death,
        bool pending,
        long diamonds,
        int viewportWidth,
        int viewportHeight,
        float opacity,
        float offsetY,
        bool below = false)
    {
        DeathScreenText text = this.GetText(in death, pending, diamonds, below);
        bool affordable = death.AffordsRevival(diamonds);
        RectangleF panel = Below(Panel(viewportWidth, viewportHeight, in text), offsetY);
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        float y = panel.Y + DeathWindowLayout.Pad;
        if (text.Title.Length > 0)
        {
            Line(spriteBatch, font, text.Title, panel, ref y, DeathWindowLayout.CauseHeight, UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, UiMetrics.TitleScale);
            Line(spriteBatch, font, text.Cause, panel, ref y, DeathWindowLayout.LineHeight, UiPalette.TextMuted.WithAlphaFactor(opacity), outline, UiMetrics.BodyScale);
        }
        else
        {
            Line(spriteBatch, font, text.Cause, panel, ref y, DeathWindowLayout.CauseHeight, UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, UiMetrics.TitleScale);
        }
        if (text.LootLine.Length > 0)
        {
            Line(spriteBatch, font, text.LootLine, panel, ref y, DeathWindowLayout.LineHeight, UiPalette.TextWarm.WithAlphaFactor(opacity), outline, UiMetrics.BodyScale);
        }

        if (text.DiamondsLine.Length > 0)
        {
            ColorRgba ink = affordable ? UiPalette.DiamondText : UiPalette.TextMuted;
            Line(spriteBatch, font, text.DiamondsLine, panel, ref y, DeathWindowLayout.LineHeight, ink.WithAlphaFactor(opacity), outline, UiMetrics.CaptionScale);
        }

        RectangleF spawn = Below(DeathWindowLayout.Respawn(viewportWidth, viewportHeight), offsetY);
        Label(spriteBatch, font, text.Button, text.SpawnSubtext, spawn, pending ? UiPalette.TextDisabled : UiPalette.TextPrimary, pending ? UiPalette.TextDisabled : UiPalette.TextMuted, opacity);

        RectangleF revive = Below(DeathWindowLayout.ReviveHere(viewportWidth, viewportHeight), offsetY);
        bool open = affordable && !pending;
        Label(spriteBatch, font, text.ReviveHereButton, text.ReviveHereSubtext, revive, open ? UiPalette.TextPrimary : UiPalette.TextDisabled, open ? UiPalette.DiamondText : UiPalette.TextDisabled, opacity);
    }

    /// <summary>Draws the plate of a rift's wait, which has no buttons: the server stands the hero up.</summary>
    public static void DrawWaitSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, int viewportHeight, float opacity, float offsetY)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF panel = DeathWindowLayout.Panel(viewportWidth, viewportHeight, notes: 0, buttons: false);
        HudPlate.Draw(spriteBatch, skin, Below(panel, offsetY), edge: s_bar, opacity: opacity);
    }

    public void DrawWaitText(SpriteBatch spriteBatch, BitmapFont font, int seconds, int viewportWidth, int viewportHeight, float opacity, float offsetY)
    {
        RectangleF panel = Below(DeathWindowLayout.Panel(viewportWidth, viewportHeight, notes: 0, buttons: false), offsetY);
        float y = panel.Y + DeathWindowLayout.Pad;
        Line(
            spriteBatch, font, this.DescribeWait(seconds), panel, ref y, DeathWindowLayout.CauseHeight,
            UiPalette.TextWarm.WithAlphaFactor(opacity), UiPalette.TextOutline.WithAlphaFactor(opacity), UiMetrics.TitleScale);
    }

    /// <summary>Gets the line of a rift's wait.</summary>
    internal string DescribeWait(int seconds) => _wait.Format("rift.run.respawn", new TextArg("seconds", seconds));

    /// <summary>Gets every line <see cref="DrawText"/> draws for <paramref name="death"/>, in drawing order.</summary>
    internal DeathScreenText GetText(in DeathView death, bool pending, long diamonds = 0L, bool below = false) => new(
        this.DescribeCause(in death),
        this.DescribeLoot(in death),
        this.DescribeDiamonds(in death, diamonds),
        GameText.Get(pending ? "death.respawning" : "death.respawn"),
        _spawnSubtext.Format("death.respawn_free", new TextArg("key", GameText.Get("settings.key.confirm"))),
        GameText.Get(pending ? "death.respawning" : "death.revive_here"),
        this.DescribePrice(death.ReviveDiamonds),
        below ? GameText.Get("underworld.death.title") : string.Empty);

    /// <summary>Gets the cause of the death.</summary>
    internal string DescribeCause(in DeathView death) => death.Cause switch
    {
        DeathCause.Monster when death.KillerNameKey is { Length: > 0 } key =>
            _killedBy.Format("death.killed_by", new TextArg("name", GameText.Get(key))),
        DeathCause.Starvation => GameText.Get("death.cause.starvation"),
        DeathCause.Drowning => GameText.Get("death.cause.drowning"),
        DeathCause.Explosion => GameText.Get("death.cause.explosion"),
        DeathCause.Lava => GameText.Get("death.cause.lava"),
        DeathCause.Unknown or DeathCause.Monster => GameText.Get("death.cause.unknown"),
        _ => GameText.Get("death.cause.unknown"),
    };

    private static int Notes(in DeathScreenText text) => (text.Title.Length > 0 ? 1 : 0) + (text.LootLine.Length > 0 ? 1 : 0) + (text.DiamondsLine.Length > 0 ? 1 : 0);

    private static RectangleF Below(RectangleF box, float offsetY) => new(box.X, box.Y + offsetY, box.Width, box.Height);

    private static void Line(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF panel, ref float y, float height, ColorRgba ink, ColorRgba outline, float scale)
    {
        RectangleF at = new(panel.X + DeathWindowLayout.Pad, y, panel.Width - (DeathWindowLayout.Pad * 2f), height);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, text, in at, at.Width, ink, outline, scale);
        y += height;
    }

    private static void Label(SpriteBatch spriteBatch, BitmapFont font, string title, string sub, RectangleF button, ColorRgba titleInk, ColorRgba subInk, float opacity)
    {
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        UiText.DrawCenteredText(spriteBatch, font, title, new RectangleF(button.X + 4f, button.Y + 4f, button.Width - 8f, 24f), titleInk.WithAlphaFactor(opacity), outline, UiMetrics.BodyScale);
        UiText.DrawCenteredText(spriteBatch, font, sub, new RectangleF(button.X + 4f, button.Y + 26f, button.Width - 8f, 20f), subInk.WithAlphaFactor(opacity), outline, UiMetrics.CaptionScale);
    }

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
}
