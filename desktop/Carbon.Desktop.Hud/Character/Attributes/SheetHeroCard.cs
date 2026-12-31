// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>
/// Who the sheet is about: the name, the bust of their own look in the realm's frame, the title or realm, level and Power,
/// and the way to the next realm.
/// </summary>
internal sealed class SheetHeroCard
{
    private readonly PortraitBust _bust = new();
    private readonly CachedLabel<(string TitleId, string RealmCode, int Version)> _title = new();
    private readonly CachedLabel<(int Level, int Version)> _level = new();
    private readonly FittedAmount _power = new("character.power_exact", "power");
    private readonly PowerWayTip _way = new();

    /// <summary>Gets the level line of the sheet, formatted again only when it changes.</summary>
    public string LevelText(int level) => _level.Get(
        (level, GameText.Current.Version),
        static k => GameText.Format("character.level", new TextArg("level", k.Level)));

    /// <summary>Gets the scale a name is read whole at: the title's, or the body's for a long one.</summary>
    public static float NameScale(BitmapFont font, string name, float width) =>
        font.MeasureString(name, scale: UiMetrics.TitleScale).Width <= width ? UiMetrics.TitleScale : UiMetrics.BodyScale;

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldCombatView world, in CharacterSheetLayout layout)
    {
        RectangleF well = layout.Well;
        skin.DrawFill(spriteBatch, in well, HudCardColors.HeroWell);
        RectangleF gauge = layout.Gauge;
        UiGauge.Draw(spriteBatch, skin, in gauge, world.Progression?.Current?.PowerRealms.ProgressOf(world.LocalPlayerPower).Share ?? 0f, UiPalette.XpFill);
    }

    public void DrawGeometry(GeometryBatch batch, ICharacterProfile profile, IWorldCombatView combat, IVectorArtLibrary? art, float animTime,
        in CharacterSheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(combat);
        RectangleF well = layout.Well;
        float scale = layout.Window.Scale;
        if (art is not null && CharacterLookResolver.TryResolve(art, profile.Races.Current, profile.LocalPlayerLook, out CompiledVectorRig? rig,
            out CharacterPalette palette) && rig is not null)
        {
            InterfaceArt.Portrait(batch, _bust.Of(rig), well.Center + new Vector2(0f, 3f * scale), 60f * scale, art, animTime, palette: palette);
        }

        byte tier = combat.Progression?.Current?.PowerRealms.ResolveTier(combat.LocalPlayerPower) ?? 1;
        batch.DrawRectangle(new RectangleF(well.X - 1f, well.Y - 1f, well.Width + 2f, well.Height + 2f), PowerRealmPalette.Accent(tier), 2f);
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, ICharacterProfile profile, IWorldCombatView combat,
        IAchievementSession achievements, int level, in CharacterSheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(achievements);
        BitmapFont font = fonts.Ui;
        string name = string.IsNullOrWhiteSpace(profile.ActiveCharacterName) ? GameText.Get("character.hero") : profile.ActiveCharacterName;
        PowerRealmTierConfig? realm = combat.Progression?.Current?.PowerRealms.Resolve(combat.LocalPlayerPower);

        // ADR-108 D4: a chosen title takes the realm's place.
        string title = _title.Get(
            (achievements.View.TitleId, realm?.Code ?? "forsaken_stray", GameText.Current.Version),
            static k => k.TitleId.Length > 0 ? AchievementText.Title(k.TitleId) : GameText.PowerRealmName(k.RealmCode));
        string power = _power.Get(combat.LocalPlayerPower, layout.Beside(2).Width, font, UiMetrics.CaptionScale);

        RectangleF line = layout.Name;
        SheetText.Draw(spriteBatch, font, name, line.X, line.Y, line.Width, UiPalette.TextWarm, NameScale(font, name, line.Width));
        line = layout.Beside(0);
        SheetText.Draw(spriteBatch, font, title, line.X, line.Y, line.Width, PowerRealmPalette.Accent(realm?.Tier ?? 1));
        line = layout.Beside(1);
        SheetText.Draw(spriteBatch, font, this.LevelText(level), line.X, line.Y, line.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        line = layout.Beside(2);
        SheetText.Draw(spriteBatch, font, power, line.X, line.Y, line.Width, UiPalette.TextPrimary, UiMetrics.CaptionScale);
        if (_way.Missing(combat.LocalPlayerPower, combat.Progression?.Current) is { Length: > 0 } missing)
        {
            line = layout.Way;
            SheetText.Draw(spriteBatch, font, missing, line.X, line.Y, line.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }
    }
}
