// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.PlayerFrame;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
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

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Who the sheet is about: the name, the bust of their own look in the realm's frame, the title or realm, level and Power,
/// and the way to the next realm.
/// </summary>
internal sealed class SheetHeroCard
{
    private static readonly ColorRgba s_gauge = new(198, 168, 104, 255);

    private readonly PortraitBust _bust = new();
    private readonly CachedLabel<(string TitleId, string RealmCode, int Version)> _title = new();
    private readonly CachedLabel<(int Level, int Version)> _level = new();
    private readonly CachedLabel<(ulong Power, int Version)> _power = new();

    /// <summary>Gets the level line of the sheet, formatted again only when it changes.</summary>
    public string LevelText(int level) => _level.Get(
        (level, GameText.Current.Version),
        static k => GameText.Format("character.level", new TextArg("level", k.Level)));

    /// <summary>Gets the scale a name is read whole at: the title's, or the body's for a long one.</summary>
    public static float NameScale(BitmapFont font, string name, float width) =>
        font.MeasureString(name, scale: UiMetrics.TitleScale).Width <= width ? UiMetrics.TitleScale : UiMetrics.BodyScale;

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, in CharacterSheetLayout layout)
    {
        RectangleF well = layout.Well;
        skin.DrawFill(spriteBatch, in well, HudCardColors.HeroWell);
        RectangleF gauge = layout.Gauge;
        UiGauge.Draw(spriteBatch, skin, in gauge, world.Progression?.Current?.PowerRealms.ProgressOf(world.LocalPlayerPower).Share ?? 0f, s_gauge);
    }

    public void DrawGeometry(GeometryBatch batch, IWorldReadModel world, IVectorArtLibrary? art, float animTime, in CharacterSheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(world);
        RectangleF well = layout.Well;
        float scale = layout.Window.Scale;
        if (art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? rig, out CharacterPalette palette) && rig is not null)
        {
            VectorRigRenderer.DrawPortraitRig(batch, _bust.Of(rig), well.Center + new Vector2(0f, 3f * scale), 60f * scale, Direction8.South, "idle", animTime, palette: palette, art: art);
        }

        byte tier = world.Progression?.Current?.PowerRealms.ResolveTier(world.LocalPlayerPower) ?? 1;
        batch.DrawRectangle(new RectangleF(well.X - 1f, well.Y - 1f, well.Width + 2f, well.Height + 2f), PowerRealmPalette.Accent(tier), 2f);
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IWorldReadModel world, int level, in CharacterSheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        BitmapFont font = fonts.Ui;
        string name = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);

        // ADR-108 D4: a chosen title takes the realm's place.
        string title = _title.Get(
            (world.Achievements.View.TitleId, realm?.Code ?? "forsaken_stray", GameText.Current.Version),
            static k => k.TitleId.Length > 0 ? AchievementText.Title(k.TitleId) : GameText.PowerRealmName(k.RealmCode));
        string power = _power.Get(
            (world.LocalPlayerPower, GameText.Current.Version),
            static k => GameText.Format("character.power_exact", TextArg.Compact("power", k.Power)));

        RectangleF line = layout.Name;
        SheetText.Draw(spriteBatch, font, name, line.X, line.Y, line.Width, UiPalette.TextWarm, NameScale(font, name, line.Width));
        line = layout.Beside(0);
        SheetText.Draw(spriteBatch, font, title, line.X, line.Y, line.Width, PowerRealmPalette.Accent(realm?.Tier ?? 1));
        line = layout.Beside(1);
        SheetText.Draw(spriteBatch, font, this.LevelText(level), line.X, line.Y, line.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        line = layout.Beside(2);
        SheetText.Draw(spriteBatch, font, power, line.X, line.Y, line.Width, UiPalette.TextPrimary, UiMetrics.CaptionScale);
    }
}
