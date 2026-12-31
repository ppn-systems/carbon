// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Activities.Bosses;

/// <summary>
/// The scheduled world boss in the right-hand column (ADR-102 D9): its name, the countdown and place, the player's own
/// contribution and, at the end, the result. It has no buttons.
/// </summary>
internal sealed class WorldBossWidget
{
    private const float Width = HudColumnLayout.ColumnWidth;
    private const float LineHeight = 19f;
    private const float TitleLineHeight = LineHeight + 1f;

    /// <summary>The card's room above and under its lines together.</summary>
    private const float VerticalPadding = 12f;
    private const float Padding = 10f;

    private static readonly string[] s_padded = ["00", "01", "02", "03", "04", "05", "06", "07", "08", "09"];

    private readonly CachedText _title = new();
    private readonly CachedText _timer = new();
    private readonly CachedText _place = new();
    private readonly CachedText _share = new();
    private readonly CachedText _verdict = new();
    private readonly CachedText _standing = new();

    /// <summary>Gets how many lines the card of <paramref name="phase"/> has, its title among them.</summary>
    internal static int LineCount(WorldBossPhase phase) => phase switch
    {
        WorldBossPhase.Announced => 4,
        WorldBossPhase.Active => 5,
        WorldBossPhase.Defeated => 4,
        WorldBossPhase.Escaped => 3,
        WorldBossPhase.None or _ => 1,
    };

    /// <summary>Gets the card's height in <paramref name="phase"/>: its lines and their padding.</summary>
    public static float HeightOf(WorldBossPhase phase) => TitleLineHeight + ((LineCount(phase) - 1) * LineHeight) + VerticalPadding;

    /// <summary>Gets the card.</summary>
    public static RectangleF Rect(int viewportWidth, float top, WorldBossPhase phase) =>
        HudColumnLayout.GetCardRect(viewportWidth, top, HeightOf(phase));

    /// <summary>Draws the card.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, WorldBossPhase phase, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF card = Rect(viewportWidth, top, phase);
        HudPlate.Draw(spriteBatch, skin, in card, edge: HudCardColors.Bad);
    }

    /// <summary>Draws the lines of the current phase.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in WorldBossView boss, DateTimeOffset now, float tileSize, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        RectangleF card = Rect(viewportWidth, top, boss.Phase);
        Vector2 line = new(card.X + Padding, card.Y + (VerticalPadding * 0.5f));
        Draw(spriteBatch, font, _title.Format("world_boss.title", new TextArg("monster", GameText.Get(boss.NameKey))), line, UiPalette.TextWarm, 0.9f);
        line.Y += TitleLineHeight;

        // Whole seconds and tenths of a percent keep the cached strings stable between changes.
        int seconds = Math.Max(0, (int)Math.Ceiling((boss.EndsAt - now).TotalSeconds));
        TextArg minutes = new("minutes", seconds / 60);
        TextArg rest = seconds % 60 < 10 ? new("seconds", s_padded[seconds % 60]) : new TextArg("seconds", seconds % 60);
        switch (boss.Phase)
        {
            case WorldBossPhase.Announced:
            case WorldBossPhase.Active:
                string timerKey = boss.Phase == WorldBossPhase.Announced ? "world_boss.appears_in" : "world_boss.leaves_in";
                Draw(spriteBatch, font, _timer.Format(timerKey, minutes, rest), line, UiPalette.TextPrimary, 0.82f);
                line.Y += LineHeight;
                if (boss.Phase == WorldBossPhase.Announced)
                {
                    float tile = MathF.Max(1f, tileSize);
                    TextArg x = TextArg.Ungrouped("x", (int)(boss.Position.X / tile));
                    TextArg y = TextArg.Ungrouped("y", (int)(boss.Position.Y / tile));
                    Draw(spriteBatch, font, _place.Format("world_boss.place", x, y), line, UiPalette.TextPrimary, 0.82f);
                    line.Y += LineHeight;
                    Draw(spriteBatch, font, _verdict.Format("world_boss.see_map"), line, UiPalette.TextMuted, 0.78f);
                    break;
                }

                TextArg health = new("health", boss.HealthPermille / 10f, 1);
                Draw(spriteBatch, font, _place.Format("world_boss.health", health), line, UiPalette.TextPrimary, 0.82f);
                line.Y += LineHeight;
                TextArg damage = new("damage", boss.DamagePermille / 10f, 1);
                Draw(spriteBatch, font, _share.Format("world_boss.share", damage, new TextArg("hits", boss.Hits), new TextArg("near", boss.NearSeconds)), line, boss.Qualified ? UiPalette.TextWarm : UiPalette.TextMuted, 0.78f);
                line.Y += LineHeight;
                Draw(spriteBatch, font, _standing.Format(StandingKey(boss.Qualified)), line, boss.Qualified ? UiPalette.SuccessText : UiPalette.TextMuted, 0.78f);
                break;
            case WorldBossPhase.Defeated:
                Draw(spriteBatch, font, _timer.Format("world_boss.defeated"), line, UiPalette.TextPrimary, 0.82f);
                line.Y += LineHeight;
                TextArg dealt = new("damage", boss.DamagePermille / 10f, 1);
                Draw(spriteBatch, font, _share.Format("world_boss.share", dealt, new TextArg("hits", boss.Hits), new TextArg("near", boss.NearSeconds)), line, UiPalette.TextMuted, 0.78f);
                line.Y += LineHeight;
                string verdict = boss.Gold > 0 || boss.Items > 0
                    ? _verdict.Format("world_boss.reward", new TextArg("gold", boss.Gold), new TextArg("items", boss.Items))
                    : _verdict.Format(boss.Qualified ? "world_boss.reward_waiting" : "world_boss.no_reward");
                Draw(spriteBatch, font, verdict, line, UiPalette.TextWarm, 0.82f);
                break;
            case WorldBossPhase.Escaped:
                Draw(spriteBatch, font, _timer.Format("world_boss.escaped"), line, UiPalette.TextPrimary, 0.82f);
                line.Y += LineHeight;
                Draw(spriteBatch, font, _verdict.Format("world_boss.no_reward_for_anyone"), line, UiPalette.TextMuted, 0.82f);
                break;
            case WorldBossPhase.None:
            default:
                break;
        }
    }

    /// <summary>Gets the words that say whether the player's share has earned a reward so far.</summary>
    internal static string StandingKey(bool qualified) => qualified ? "world_boss.earned" : "world_boss.not_earned";

    // Lines longer than the card shrink to fit.
    private static void Draw(SpriteBatch spriteBatch, BitmapFont font, string text, Vector2 position, ColorRgba color, float scale)
    {
        const float Room = Width - (Padding * 2f);
        float width = font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        float fitted = width > Room ? scale * Room / width : scale;
        spriteBatch.DrawOutlinedString(font, text, position, color, UiPalette.TextOutline, fitted);
    }
}
