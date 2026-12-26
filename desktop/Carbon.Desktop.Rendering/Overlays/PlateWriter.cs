// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using System;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Writes what one plate says: its fonts, strings, colours and the size of its bar.</summary>
internal sealed class PlateWriter
{
    private readonly NameplateTitleCache _titles = new();

    /// <summary>Writes the plate of another actor; <see cref="NameplatePlate.Tier"/> is set.</summary>
    public void Write(ref NameplatePlate plate, in RemoteEntityView actor, in OverlayFrame frame, float distanceSq)
    {
        IWorldReadModel world = frame.World;
        plate.Accent = AccentOf(in actor, frame.Art);
        bool boss = actor.Rank == MonsterRank.Boss;
        bool hurt = NameplateTiers.IsHurt(in actor);
        (plate.BarWidth, plate.BarHeight) = actor.MaxHealth <= 0f ? (0f, 0f) : plate.Tier switch
        {
            NameplateTier.Full => (actor.MaxHealth >= 120f ? 76f : 68f, 9f),
            NameplateTier.Named => (boss ? 72f : 52f, 6f),
            NameplateTier.SmallBar => (36f, 5f),
            NameplateTier.Tag => hurt ? (52f, 6f) : (0f, 0f),
            NameplateTier.Pip or _ => (0f, 0f),
        };
        OverlayScale scale = frame.Scale;
        plate.Scale = scale;
        (plate.BarWidth, plate.BarHeight) = plate.BarWidth > 0f ? (scale.Line(plate.BarWidth), scale.Line(plate.BarHeight)) : (0f, 0f);
        plate.Fill = actor.Kind switch
        {
            EntityKind.Player or EntityKind.Pet => new ColorRgba(34, 197, 94, 255),
            EntityKind.Npc => new ColorRgba(234, 179, 8, 255),
            EntityKind.Monster or EntityKind.Projectile or EntityKind.LootDrop or _ =>
                actor.CurrentHealth > actor.MaxHealth * 0.45f ? new ColorRgba(225, 29, 72, 255) : new ColorRgba(249, 115, 22, 255),
        };
        plate.Diamonds = plate.Tier switch
        {
            NameplateTier.Full => Math.Max(1, NameplateStyle.Diamonds(actor.Rank)),
            NameplateTier.Named => NameplateStyle.Diamonds(actor.Rank),
            NameplateTier.Pip or NameplateTier.SmallBar or NameplateTier.Tag or _ => 0,
        };
        if (plate.Tier is NameplateTier.Pip or NameplateTier.SmallBar)
        {
            return;
        }

        GameFontSet fonts = frame.Fonts;
        plate.NameFont = plate.Tier switch
        {
            NameplateTier.Named => fonts.Caption,
            NameplateTier.Full when boss => fonts.Display,
            NameplateTier.Full or NameplateTier.Tag or NameplateTier.Pip or NameplateTier.SmallBar or _ => fonts.Ui,
        };
        plate.RealmFont = fonts.Caption;

        ProgressionConfig? progression = world.Progression?.Current;
        bool isPlayer = actor.Kind == EntityKind.Player;
        PowerRealmTierConfig? realm = isPlayer ? progression?.PowerRealms.Resolve(actor.Power) : null;
        bool nearForge = actor.Kind == EntityKind.Npc && distanceSq <= (StationReach.NpcPx * StationReach.NpcPx) &&
            (world.GetNpcCapabilities(actor.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0;
        NameplateTitleKey key = new(
            actor.Kind,
            actor.Name,
            isPlayer ? world.GetGuildTag(actor.Name) : string.Empty,
            isPlayer ? world.Achievements.GetTitle(actor.Name) : string.Empty,
            realm?.Code ?? "forsaken_stray",
            plate.Tier == NameplateTier.Full ? actor.Level : (ushort)0,
            nearForge,
            frame.RealmTitles,
            GameText.Current.Version);
        plate.Title = _titles.Get(actor.NetworkId, in key, plate.NameFont, plate.RealmFont);
        plate.RealmColor = PowerRealmPalette.Accent(realm?.Tier ?? 1);
        plate.LevelColor = NameplateStyle.LevelColor(actor.Level, progression?.StagePower.GetEquivalentStage(world.LocalPlayerPower) ?? 1);
        plate.NameColor = actor.Kind switch
        {
            EntityKind.Monster => actor.Rank == MonsterRank.Normal ? NameplateStyle.Name : UiPalette.ResolveMonsterRankAppearance(actor.Rank).Accent,
            EntityKind.Npc => NameplateStyle.Villager,
            EntityKind.Pet => NameplateStyle.Pet,
            EntityKind.Player or EntityKind.Projectile or EntityKind.LootDrop or _ => NameplateStyle.Player,
        };
    }

    /// <summary>Writes the plate of the own character.</summary>
    public void WriteHero(ref NameplatePlate plate, in OverlayFrame frame)
    {
        IWorldReadModel world = frame.World;
        PowerRealmTierConfig? realm = world.Progression?.Current?.PowerRealms.Resolve(world.LocalPlayerPower);
        NameplateTitleKey key = new(
            EntityKind.Player,
            world.ActiveCharacterName,
            string.Empty,
            world.Achievements.View.TitleId,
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
