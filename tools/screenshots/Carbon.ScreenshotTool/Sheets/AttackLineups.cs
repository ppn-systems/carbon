// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>One row of an attack timeline: an attack with its telegraph, and the impact effect it plays, if the page shows one.</summary>
internal readonly record struct AttackRow(
    ushort ArchetypeId, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngleDeg, string Label, VfxClipId? Impact = null);

/// <summary>The rows of the attack timeline pages.</summary>
internal static class AttackLineups
{
    public static readonly AttackRow[] Monsters =
    [
        new(WorldActorCatalog.WildSlime, AttackKind.Leap, AttackAreaShape.Circle, 26f, 0f, "Wild Slime - Leap"),
        new(WorldActorCatalog.WildSlime, AttackKind.Melee, AttackAreaShape.Cone, 22f, 50f, "Wild Slime - Bite"),
        new(WorldActorCatalog.FrostWolf, AttackKind.Leap, AttackAreaShape.Circle, 22f, 0f, "Frost Wolf - Pounce"),
        new(WorldActorCatalog.SkeletonArcher, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Skeleton - Bow Shot"),
        new(WorldActorCatalog.RockGolem, AttackKind.Melee, AttackAreaShape.Cone, 34f, 80f, "Rock Golem - Slam"),
        new(WorldActorCatalog.AshWraith, AttackKind.Spell, AttackAreaShape.Circle, 40f, 0f, "Ash Wraith - Eruption"),
        new(WorldActorCatalog.OrcShaman, AttackKind.Spell, AttackAreaShape.Cone, 60f, 30f, "Orc Shaman - Hex Cone"),
        new(WorldActorCatalog.OrcShaman, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Orc Shaman - Bolt"),
        new(WorldActorCatalog.CrimsonDemon, AttackKind.Leap, AttackAreaShape.Circle, 36f, 0f, "Crimson Demon - Leap"),
    ];

    // Every world boss attack with its telegraph and the impact VFX its monsters.json visualVfxId plays on Active.
    public static readonly AttackRow[] Bosses =
    [
        new(LandBosses.ElderRootwarden, AttackKind.Spell, AttackAreaShape.Circle, 86f, 0f, "Rootwarden - Root Eruption", VfxClipId.SmokeSlamLarge),
        new(LandBosses.ElderRootwarden, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Rootwarden - Thorn Volley",
            VfxClipId.SpellPoisonLarge),
        new(LandBosses.ElderRootwarden, AttackKind.Leap, AttackAreaShape.Circle, 56f, 0f, "Rootwarden - Stomp", VfxClipId.ShockwaveCircle),
        new(LandBosses.ElderRootwarden, AttackKind.Melee, AttackAreaShape.Cone, 62f, 120f, "Rootwarden - Bough Sweep", VfxClipId.ImpactHeavyLarge),
        new(LandBosses.MireMatriarch, AttackKind.Spell, AttackAreaShape.Circle, 90f, 0f, "Matriarch - Bile Geyser", VfxClipId.PoisonGasRing),
        new(LandBosses.MireMatriarch, AttackKind.Spell, AttackAreaShape.Cone, 140f, 34f, "Matriarch - Toxic Breath", VfxClipId.PoisonGasBurst),
        new(LandBosses.MireMatriarch, AttackKind.Leap, AttackAreaShape.Circle, 78f, 0f, "Matriarch - Belly Flop", VfxClipId.AcidPool),
        new(LandBosses.MireMatriarch, AttackKind.Melee, AttackAreaShape.Cone, 96f, 18f, "Matriarch - Tongue Lash", VfxClipId.SplatterAcidLarge),
        new(LandBosses.TempestRoc, AttackKind.Spell, AttackAreaShape.Circle, 96f, 0f, "Roc - Storm Call", VfxClipId.TwoColorStorm),
        new(LandBosses.TempestRoc, AttackKind.Spell, AttackAreaShape.Circle, 56f, 0f, "Roc - Lightning Strike", VfxClipId.LightningStrikeLarge),
        new(LandBosses.TempestRoc, AttackKind.Projectile, AttackAreaShape.Circle, 0f, 0f, "Roc - Feather Barrage", VfxClipId.BlueLightningArc),
        new(LandBosses.TempestRoc, AttackKind.Leap, AttackAreaShape.Circle, 60f, 0f, "Roc - Thunder Dive", VfxClipId.LightningBurstLarge),
    ];
}
