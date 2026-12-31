// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>Writes what one plate says: its fonts, strings, colours and the size of its bar.</summary>
internal sealed class PlateWriter
{
    private readonly NameplateTitleCache _titles = new();

    /// <summary>Writes the plate of another actor; <see cref="NameplatePlate.Shows"/> is set.</summary>
    public void Write(ref NameplatePlate plate, in RemoteEntityView actor, in OverlayFrame frame, IWorldCombatView combat, in PlateRoll roll)
    {
        plate.Accent = AccentOf(in actor, frame.Art);
        PlateContent shows = plate.Shows;
        (plate.BarWidth, plate.BarHeight) = actor.MaxHealth <= 0f ? (0f, 0f) : shows.Bar switch
        {
            PlateBar.Target => (actor.MaxHealth >= 120f ? 76f : 68f, 8f),
            PlateBar.Named => (shows.Diamonds >= 3 ? 72f : 52f, 5f),
            PlateBar.Small => (36f, 4f),
            PlateBar.None or _ => (0f, 0f),
        };
        OverlayScale scale = frame.Scale;
        plate.Scale = scale;
        (plate.BarWidth, plate.BarHeight) = plate.BarWidth > 0f ? (scale.Line(plate.BarWidth), scale.Line(plate.BarHeight)) : (0f, 0f);
        plate.Fill = actor.Kind is EntityKind.Player or EntityKind.Pet ? UiPalette.ConfirmBorder : UiPalette.HpFill;
        if (!shows.Name)
        {
            return;
        }

        GameFontSet fonts = frame.Fonts;
        plate.NameFont = shows.Face switch
        {
            PlateFace.Caption => fonts.Caption,
            PlateFace.Display => fonts.Display,
            PlateFace.Ui or _ => fonts.Ui,
        };
        plate.RealmFont = fonts.Caption;

        ProgressionConfig? progression = combat.Progression?.Current;
        bool isPlayer = actor.Kind == EntityKind.Player;
        PowerRealmTierConfig? realm = isPlayer ? progression?.PowerRealms.Resolve(actor.Power) : null;
        NameplateTitleKey key = new(
            actor.Kind,
            actor.Name,
            isPlayer ? roll.Guilds.GetGuildTag(actor.Name) : string.Empty,
            isPlayer ? roll.Achievements.GetTitle(actor.Name) : string.Empty,
            realm?.Code ?? "forsaken_stray",
            shows.Level ? actor.Level : (ushort)0,
            shows.Forge,
            frame.RealmTitles && shows.TitleRow,
            GameText.Current.Version);
        plate.Title = _titles.Get(actor.NetworkId, in key, plate.NameFont, plate.RealmFont);
        plate.RealmColor = shows.Forge ? UiPalette.TextWarm : PowerRealmPalette.Accent(realm?.Tier ?? 1);
        // A guild's tag is muted; a level says how strong the monster is against the hero.
        plate.LeadColor = isPlayer
            ? UiPalette.TextMuted
            : NameplateStyle.LevelColor(actor.Level, progression?.StagePower.GetEquivalentStage(combat.LocalPlayerPower) ?? 1);
        plate.NameColor = actor.Kind switch
        {
            EntityKind.Monster => actor.Rank == MonsterRank.Normal ? NameplateStyle.Name : UiPalette.ResolveMonsterRankAppearance(actor.Rank).Accent,
            EntityKind.Npc => NameplateStyle.Villager,
            EntityKind.Pet => NameplateStyle.Pet,
            EntityKind.Player or EntityKind.Projectile or EntityKind.LootDrop or _ => NameplateStyle.Player,
        };
    }

    /// <summary>Writes the plate of the own character.</summary>
    public void WriteHero(
        ref NameplatePlate plate, in OverlayFrame frame, IWorldCombatView combat, ICharacterProfile profile, IAchievementSession achievements)
    {
        PowerRealmTierConfig? realm = combat.Progression?.Current?.PowerRealms.Resolve(combat.LocalPlayerPower);
        NameplateTitleKey key = new(
            EntityKind.Player,
            profile.ActiveCharacterName,
            string.Empty,
            achievements.View.TitleId,
            realm?.Code ?? "forsaken_stray",
            0,
            false,
            true,
            GameText.Current.Version);
        plate.Scale = frame.Scale;
        plate.NameFont = frame.Fonts.Ui;
        plate.RealmFont = frame.Fonts.Caption;
        plate.Title = _titles.Get(plate.Id, in key, plate.NameFont, plate.RealmFont);
        plate.NameColor = NameplateStyle.Name;
        plate.RealmColor = PowerRealmPalette.Accent(realm?.Tier ?? 1);
    }

    private static ColorRgba AccentOf(in RemoteEntityView actor, IVectorArtLibrary? art)
    {
        if (actor.Kind == EntityKind.Monster)
        {
            return UiPalette.ResolveMonsterRankAppearance(actor.Rank).Accent;
        }

        return art is not null && actor.Kind == EntityKind.Npc && art.TryGetNpc(actor.ArchetypeId, out CompiledVectorRig? villager)
            ? villager.AccentColor
            : new ColorRgba(250, 204, 21, 255);
    }
}
