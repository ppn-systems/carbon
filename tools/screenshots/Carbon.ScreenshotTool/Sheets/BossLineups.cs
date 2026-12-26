// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>One boss row: its rig, where it lairs, what it drops and its signature attack with the effect it plays.</summary>
internal readonly record struct BossEntry(
    ushort ArchetypeId, string Name, string Lair, string Drop, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg,
    VfxClipId Vfx);

/// <summary>The bosses of the boss pages.</summary>
internal static class BossLineups
{
    // (archetype, name, lair biomes, drop, signature attack kind, shape, area radius, half-angle degrees, impact VFX).
    public static readonly BossEntry[] Lair =
    [
        new(LandBosses.ElderRootwarden, "ELDER ROOTWARDEN", "AncientForest / BlossomWoods", "Rootwarden Heart",
            AttackKind.Spell, AttackAreaShape.Circle, 86f, 0f, VfxClipId.SmokeSlamLarge),
        new(LandBosses.MireMatriarch, "MIRE MATRIARCH", "MistySwamp / TropicalJungle", "Matriarch Gland",
            AttackKind.Spell, AttackAreaShape.Circle, 90f, 0f, VfxClipId.PoisonGasRing),
        new(LandBosses.TempestRoc, "TEMPEST ROC", "AlpinePeaks", "Tempest Plume",
            AttackKind.Spell, AttackAreaShape.Circle, 56f, 0f, VfxClipId.LightningStrikeLarge),
    ];

    // Round 4 phased bosses (archetypes 138-140, data-only), on their own page so the rows keep their height.
    public static readonly BossEntry[] Phased =
    [
        new(138, "SUN SCARAB PHARAOH", "DuneDesert / Savanna", "Pharaoh's Ankh",
            AttackKind.Spell, AttackAreaShape.Cone, 150f, 32f, VfxClipId.PoisonGasBurst),
        new(139, "TIDECALLER HYDRA", "BeachSand / LushPlains", "Hydra Fang", AttackKind.Spell, AttackAreaShape.Cone, 160f, 26f, VfxClipId.AcidPool),
        new(140, "GNOLL WARCHIEF", "Savanna", "Warchief Banner", AttackKind.Leap, AttackAreaShape.Circle, 56f, 0f, VfxClipId.ShockwaveCircle),
    ];

    // Core land bosses (archetypes 115-116) on their own page.
    public static readonly BossEntry[] CoreLand =
    [
        new(WorldActorCatalog.CrimsonOverlord, "CRIMSON OVERLORD", "VolcanicAshland / RedMesa", "Demon Ember",
            AttackKind.Spell, AttackAreaShape.Circle, 92f, 0f, VfxClipId.InfernoCataclysm),
        new(WorldActorCatalog.GlacialTitan, "GLACIAL TITAN", "FrozenTundra / AlpinePeaks", "Mana Crystal",
            AttackKind.Spell, AttackAreaShape.Circle, 76f, 0f, VfxClipId.TidalFrostDome),
    ];
}
