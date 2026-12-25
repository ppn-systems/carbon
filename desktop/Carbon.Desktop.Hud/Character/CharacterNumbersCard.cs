// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The left card of the character sheet: name, level, realm or title and Power, then every derived number once, in three
/// captioned groups. A value one more point would change is drawn in green.
/// </summary>
internal sealed class CharacterNumbersCard
{
    private const int Caption = -1;

    // Each group starts with its caption; the numbers are lines of CharacterStatsPreview.
    private static readonly int[] s_rows = [Caption, 0, 1, 2, 12, 13, Caption, 3, 4, 7, 8, 9, Caption, 5, 6, 11, 10];
    private static readonly string[] s_captions = ["character.group_survival", "character.group_offense", "character.group_defense"];
    private static readonly ColorRgba s_stripe = new(255, 255, 255, 10);

    private readonly CachedLabel<(string TitleId, string RealmCode, int Version)> _identity = new();
    private readonly CachedLabel<(int Level, int Version)> _level = new();
    private readonly CachedLabel<(ulong Power, int Version)> _power = new();

    /// <summary>Gets the level line of the sheet, formatted again only when it changes.</summary>
    public string LevelText(int level) => _level.Get(
        (level, GameText.Current.Version),
        static k => GameText.Format("character.level", new TextArg("level", k.Level)));

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CharacterSheetLayout layout)
    {
        RectangleF card = layout.LeftCard;
        UiSurface.DrawCard(spriteBatch, skin, in card);
    }

    public static void DrawGeometry(GeometryBatch batch, in CharacterSheetLayout layout)
    {
        int groups = 0;
        for (int row = 0; row < s_rows.Length; row++)
        {
            groups += s_rows[row] == Caption && row > 0 ? 1 : 0;
            RectangleF box = layout.StatRow(row, groups);
            if (s_rows[row] == Caption)
            {
                batch.FillRectangle(new RectangleF(box.X, box.Bottom - 2f, box.Width, 1f), UiPalette.Hairline);
            }
            else if ((row & 1) == 0)
            {
                batch.FillRectangle(box, s_stripe);
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IWorldReadModel world, CharacterStatsPreview preview, in CharacterSheetLayout layout)
    {
        BitmapFont font = fonts.Ui;
        this.DrawIdentity(spriteBatch, font, world, preview.Level, in layout);
        if (preview.Config is null)
        {
            RectangleF first = layout.StatRow(0, 0);
            Draw(spriteBatch, font, GameText.Get("character.syncing"), new Vector2(first.X, first.Y), first.Width, UiPalette.TextMuted, UiMetrics.BodyScale);
            return;
        }

        int groups = 0;
        int caption = 0;
        for (int row = 0; row < s_rows.Length; row++)
        {
            int stat = s_rows[row];
            groups += stat == Caption && row > 0 ? 1 : 0;
            RectangleF box = layout.StatRow(row, groups);
            if (stat == Caption)
            {
                Draw(spriteBatch, font, GameText.Get(s_captions[caption++]), new Vector2(box.X, box.Y + 2f), box.Width, UiPalette.TextWarm, UiMetrics.CaptionScale);
                continue;
            }

            string value = preview.GetDisplayStat(stat, out bool changes);
            float valueWidth = font.MeasureString(value, scale: UiMetrics.BodyScale).Width;
            float right = box.Right - UiMetrics.Space1;
            float left = box.X + UiMetrics.Space1;
            Draw(spriteBatch, font, CharacterStatsPreview.StatLabel(stat), new Vector2(left, box.Y + 2f), right - valueWidth - left - UiMetrics.Space2, UiPalette.TextMuted, UiMetrics.BodyScale);
            Draw(spriteBatch, font, value, new Vector2(right - valueWidth, box.Y + 2f), valueWidth + 1f, changes ? UiPalette.SuccessText : UiPalette.TextPrimary, UiMetrics.BodyScale);
        }
    }

    private void DrawIdentity(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, int level, in CharacterSheetLayout layout)
    {
        string name = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);

        // ADR-108 D4: a chosen title takes the realm's place.
        string title = _identity.Get(
            (world.Achievements.View.TitleId, realm?.Code ?? "forsaken_stray", GameText.Current.Version),
            static k => k.TitleId.Length > 0 ? AchievementText.Title(k.TitleId) : GameText.PowerRealmName(k.RealmCode));
        string levelText = this.LevelText(level);
        float levelWidth = font.MeasureString(levelText, scale: UiMetrics.BodyScale).Width;

        RectangleF first = layout.IdentityLine(0);
        Draw(spriteBatch, font, name, new Vector2(first.X, first.Y), first.Width - levelWidth - UiMetrics.Space2, UiPalette.TextWarm, UiMetrics.TitleScale);
        Draw(spriteBatch, font, levelText, new Vector2(first.Right - levelWidth, first.Y + 1f), levelWidth + 1f, UiPalette.TextMuted, UiMetrics.BodyScale);
        RectangleF second = layout.IdentityLine(1);
        Draw(spriteBatch, font, title, new Vector2(second.X, second.Y), second.Width, PowerRealmPalette.Accent(realm?.Tier ?? 1), UiMetrics.BodyScale);
        RectangleF third = layout.IdentityLine(2);
        string power = _power.Get(
            (world.LocalPlayerPower, GameText.Current.Version),
            static k => GameText.Format("character.power_exact", new TextArg("power", PowerNumberFormatter.FormatExact(k.Power))));
        Draw(spriteBatch, font, power, new Vector2(third.X, third.Y), third.Width, UiPalette.TextPrimary, UiMetrics.BodyScale);
    }

    private static void Draw(SpriteBatch spriteBatch, BitmapFont font, string text, Vector2 at, float width, ColorRgba color, float scale) =>
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text, at, width, color, UiPalette.TextOutline, scale);
}
