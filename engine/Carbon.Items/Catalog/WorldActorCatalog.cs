// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog;

/// <summary>
/// Centralized Native-AOT catalog defining monster archetypes, zone scaling, and friendly NPC metadata.
/// </summary>
public static class WorldActorCatalog
{
    /// <summary>Wild Slime archetype identifier.</summary>
    public const ushort WildSlime = 101;

    /// <summary>Rock Golem archetype identifier.</summary>
    public const ushort RockGolem = 102;

    /// <summary>Frost Wolf archetype identifier.</summary>
    public const ushort FrostWolf = 103;

    /// <summary>Ash Wraith archetype identifier.</summary>
    public const ushort AshWraith = 104;

    /// <summary>Skeleton Archer ranged monster archetype identifier.</summary>
    public const ushort SkeletonArcher = 105;

    /// <summary>Orc Shaman tribal hex caster monster archetype identifier.</summary>
    public const ushort OrcShaman = 106;

    /// <summary>Crimson Demon heavy abyssal cleaver monster archetype identifier.</summary>
    public const ushort CrimsonDemon = 107;

    /// <summary>Orc Warlord elite (of <see cref="OrcShaman"/>) monster archetype identifier.</summary>
    public const ushort OrcWarlord = 108;

    /// <summary>Slime King elite (of <see cref="WildSlime"/>) monster archetype identifier.</summary>
    public const ushort SlimeKing = 109;

    /// <summary>Shore Crab water creature (Shore to Medium water, ADR-032 D14) archetype identifier.</summary>
    public const ushort ShoreCrab = 110;

    /// <summary>Piranha Slime water creature (Shallow to Deep water) archetype identifier.</summary>
    public const ushort PiranhaSlime = 111;

    /// <summary>Drift Jelly water creature (Medium and Deep water) archetype identifier.</summary>
    public const ushort DriftJelly = 112;

    /// <summary>Abyss Eel water creature (Deep and Abyss water) archetype identifier.</summary>
    public const ushort AbyssEel = 113;

    /// <summary>Abyss Leviathan boss (risen at its abyss lair, ADR-032 D15) archetype identifier.</summary>
    public const ushort AbyssLeviathan = 114;

    /// <summary>Crimson Overlord land boss (volcanic/mesa lairs, ADR-048) archetype identifier.</summary>
    public const ushort CrimsonOverlord = 115;

    /// <summary>Glacial Titan land boss (tundra/peaks lairs, ADR-048) archetype identifier.</summary>
    public const ushort GlacialTitan = 116;

    /// <summary>Death Knight armored skeletal warrior archetype identifier (allied with Slime packs).</summary>
    public const ushort DeathKnight = 117;

    /// <summary>Village Guard NPC archetype identifier.</summary>
    public const ushort VillageGuard = 201;

    /// <summary>Shrine Keeper NPC archetype identifier.</summary>
    public const ushort ShrineKeeper = 203;

    /// <summary>Master Blacksmith NPC archetype identifier.</summary>
    public const ushort MasterBlacksmith = 204;

    /// <summary>Village market-stall merchant NPC archetype identifier (ADR-025).</summary>
    public const ushort VillageMerchant = 205;

    /// <summary>Village general goods trader NPC archetype identifier (ADR-025).</summary>
    public const ushort GeneralTrader = 206;

    /// <summary>Ore broker NPC archetype identifier.</summary>
    public const ushort OreBroker = 207;

    /// <summary>Food provisioner NPC archetype identifier.</summary>
    public const ushort Provisioner = 208;

    /// <summary>Skill scroll merchant NPC archetype identifier.</summary>
    public const ushort ScrollMerchant = 209;

    private static readonly MonsterArchetypeSpec[] s_monsters =
    [
        new(WildSlime, "Wild Slime", BaseLevel: 1, BaseMaxHealth: 75f, MoveSpeed: 130f, Radius: 8f, BaseAttackDamage: 9f, WindupTicks: 8U, StarterGameCatalog.BerryHerb, 1, 2, SecondaryDropItemId: StarterGameCatalog.ManaCrystal, SecondaryDropQuantity: 1, SecondaryDropChance: 0.22f),
        new(RockGolem, "Rock Golem", BaseLevel: 10, BaseMaxHealth: 150f, MoveSpeed: 105f, Radius: 11f, BaseAttackDamage: 16f, WindupTicks: 18U, StarterGameCatalog.IronOre, 2, 3, SecondaryDropItemId: StarterGameCatalog.StoneChunk, SecondaryDropQuantity: 2, SecondaryDropChance: 0.65f, RareDropItemId: StarterGameCatalog.StonePickaxe, RareDropChance: 0.10f),
        new(FrostWolf, "Frost Wolf", BaseLevel: 5, BaseMaxHealth: 95f, MoveSpeed: 168f, Radius: 8.5f, BaseAttackDamage: 12f, WindupTicks: 6U, StarterGameCatalog.BeastPelt, 1, 2, SecondaryDropItemId: StarterGameCatalog.RoastMeat, SecondaryDropQuantity: 1, SecondaryDropChance: 0.45f),
        new(AshWraith, "Ash Wraith", BaseLevel: 20, BaseMaxHealth: 110f, MoveSpeed: 148f, Radius: 8.5f, BaseAttackDamage: 14f, WindupTicks: 14U, StarterGameCatalog.ManaCrystal, 1, 2, AttackRange: 215f, ProjectileSpeed: 340f, ProjectileArchetype: 4, SecondaryDropItemId: StarterGameCatalog.ManaTonic, SecondaryDropQuantity: 1, SecondaryDropChance: 0.45f, RareDropItemId: StarterGameCatalog.ArcaneStaff, RareDropChance: 0.08f),
        new(SkeletonArcher, "Skeleton Archer", BaseLevel: 8, BaseMaxHealth: 85f, MoveSpeed: 142f, Radius: 8f, BaseAttackDamage: 13f, WindupTicks: 18U, StarterGameCatalog.BoneShard, 1, 3, AttackRange: 240f, ProjectileSpeed: 390f, ProjectileArchetype: 5, SecondaryDropItemId: StarterGameCatalog.WoodLog, SecondaryDropQuantity: 2, SecondaryDropChance: 0.35f, RareDropItemId: StarterGameCatalog.HuntingBow, RareDropChance: 0.08f),
        new(OrcShaman, "Orc Shaman", BaseLevel: 15, BaseMaxHealth: 165f, MoveSpeed: 140f, Radius: 9.0f, BaseAttackDamage: 22f, WindupTicks: 16U, StarterGameCatalog.ManaCrystal, 1, 3, AttackRange: 195f, ProjectileSpeed: 360f, ProjectileArchetype: 6, SecondaryDropItemId: StarterGameCatalog.BoneShard, SecondaryDropQuantity: 2, SecondaryDropChance: 0.55f, RareDropItemId: StarterGameCatalog.ShamanStaff, RareDropChance: 0.12f),
        new(CrimsonDemon, "Crimson Demon", BaseLevel: 45, BaseMaxHealth: 310f, MoveSpeed: 158f, Radius: 10.5f, BaseAttackDamage: 34f, WindupTicks: 14U, StarterGameCatalog.DemonEmber, 1, 2, AttackRange: 44f, SecondaryDropItemId: StarterGameCatalog.ManaCrystal, SecondaryDropQuantity: 2, SecondaryDropChance: 0.65f, RareDropItemId: StarterGameCatalog.DemonCleaver, RareDropChance: 0.15f),
        new(OrcWarlord, "Orc Warlord", BaseLevel: 20, BaseMaxHealth: 560f, MoveSpeed: 128f, Radius: 12f, BaseAttackDamage: 30f, WindupTicks: 16U, StarterGameCatalog.IronOre, 2, 4, AttackRange: 44f, SecondaryDropItemId: StarterGameCatalog.BeastPelt, SecondaryDropQuantity: 2, SecondaryDropChance: 0.65f, RareDropItemId: StarterGameCatalog.IronSword, RareDropChance: 0.15f),
        new(SlimeKing, "Slime King", BaseLevel: 5, BaseMaxHealth: 480f, MoveSpeed: 110f, Radius: 16f, BaseAttackDamage: 20f, WindupTicks: 12U, StarterGameCatalog.ManaCrystal, 2, 4, AttackRange: 44f, SecondaryDropItemId: StarterGameCatalog.BerryHerb, SecondaryDropQuantity: 3, SecondaryDropChance: 0.75f, RareDropItemId: StarterGameCatalog.ArcanePie, RareDropChance: 0.15f),
        new(ShoreCrab, "Shore Crab", BaseLevel: 1, BaseMaxHealth: 85f, MoveSpeed: 112f, Radius: 8f, BaseAttackDamage: 9f, WindupTicks: 10U, StarterGameCatalog.RoastMeat, 1, 2, AttackRange: 44f, SecondaryDropItemId: StarterGameCatalog.StoneChunk, SecondaryDropQuantity: 1, SecondaryDropChance: 0.45f),
        new(PiranhaSlime, "Piranha Slime", BaseLevel: 10, BaseMaxHealth: 60f, MoveSpeed: 165f, Radius: 7f, BaseAttackDamage: 12f, WindupTicks: 6U, StarterGameCatalog.RoastMeat, 1, 2, AttackRange: 44f, SecondaryDropItemId: StarterGameCatalog.ManaCrystal, SecondaryDropQuantity: 1, SecondaryDropChance: 0.30f),
        new(DriftJelly, "Drift Jelly", BaseLevel: 10, BaseMaxHealth: 120f, MoveSpeed: 92f, Radius: 9f, BaseAttackDamage: 14f, WindupTicks: 24U, StarterGameCatalog.ManaCrystal, 1, 2, AttackRange: 160f, SecondaryDropItemId: StarterGameCatalog.ManaTonic, SecondaryDropQuantity: 1, SecondaryDropChance: 0.40f),
        new(AbyssEel, "Abyss Eel", BaseLevel: 25, BaseMaxHealth: 200f, MoveSpeed: 175f, Radius: 9.5f, BaseAttackDamage: 22f, WindupTicks: 10U, StarterGameCatalog.RoastMeat, 1, 3, AttackRange: 44f, SecondaryDropItemId: StarterGameCatalog.BeastPelt, SecondaryDropQuantity: 1, SecondaryDropChance: 0.45f),
        new(AbyssLeviathan, "Abyss Leviathan", BaseLevel: 1, BaseMaxHealth: 2400f, MoveSpeed: 120f, Radius: 22f, BaseAttackDamage: 36f, WindupTicks: 20U, StarterGameCatalog.ManaCrystal, 3, 5, AttackRange: 46f, SecondaryDropItemId: StarterGameCatalog.ManaTonic, SecondaryDropQuantity: 2, SecondaryDropChance: 0.80f, RareDropItemId: StarterGameCatalog.CrystalStaff, RareDropChance: 0.25f),
        new(CrimsonOverlord, "Crimson Overlord", BaseLevel: 1, BaseMaxHealth: 2600f, MoveSpeed: 124f, Radius: 20f, BaseAttackDamage: 40f, WindupTicks: 20U, StarterGameCatalog.DemonEmber, 3, 5, AttackRange: 48f, SecondaryDropItemId: StarterGameCatalog.ManaCrystal, SecondaryDropQuantity: 3, SecondaryDropChance: 0.85f, RareDropItemId: StarterGameCatalog.DemonCleaver, RareDropChance: 0.30f),
        new(GlacialTitan, "Glacial Titan", BaseLevel: 1, BaseMaxHealth: 2800f, MoveSpeed: 112f, Radius: 21f, BaseAttackDamage: 38f, WindupTicks: 22U, StarterGameCatalog.IronOre, 4, 6, AttackRange: 48f, SecondaryDropItemId: StarterGameCatalog.ManaCrystal, SecondaryDropQuantity: 3, SecondaryDropChance: 0.85f, RareDropItemId: StarterGameCatalog.CrystalStaff, RareDropChance: 0.25f),
        new(DeathKnight, "Death Knight", BaseLevel: 1, BaseMaxHealth: 185f, MoveSpeed: 138f, Radius: 9.0f, BaseAttackDamage: 18f, WindupTicks: 12U, StarterGameCatalog.BoneShard, 1, 2, AttackRange: 44f, SecondaryDropItemId: StarterGameCatalog.IronOre, SecondaryDropQuantity: 1, SecondaryDropChance: 0.20f, RareDropItemId: StarterGameCatalog.IronSword, RareDropChance: 0.002f),
    ];

    private static readonly NpcArchetypeSpec[] s_npcs =
    [
        new(VillageGuard, "Village Guard", Level: 10, Radius: 8f, NpcCapabilities.TownGuard),
        new(ShrineKeeper, "Shrine Keeper", Level: 12, Radius: 8f, NpcCapabilities.Shrine),
        new(MasterBlacksmith, "Master Blacksmith", Level: 15, Radius: 8.5f, NpcCapabilities.ForgeArtisan | NpcCapabilities.Trader),
        new(VillageMerchant, "Village Merchant", Level: 8, Radius: 8f, NpcCapabilities.Trader),
        new(GeneralTrader, "General Trader", Level: 8, Radius: 8f, NpcCapabilities.Trader),
        new(OreBroker, "Ore Broker", Level: 10, Radius: 8f, NpcCapabilities.Trader),
        new(Provisioner, "Food Provisioner", Level: 8, Radius: 8f, NpcCapabilities.Trader),
        new(ScrollMerchant, "Scroll Merchant", Level: 12, Radius: 8f, NpcCapabilities.Trader),
    ];

    /// <summary>Resolves static baseline specs for <paramref name="archetypeId"/> (defaults to <see cref="WildSlime"/>).</summary>
    public static MonsterArchetypeSpec GetMonsterSpec(ushort archetypeId)
    {
        for (int i = 0; i < s_monsters.Length; i++)
        {
            if (s_monsters[i].ArchetypeId == archetypeId)
            {
                return s_monsters[i];
            }
        }

        return s_monsters[0];
    }

    /// <summary>Resolves friendly NPC specs for <paramref name="archetypeId"/>.</summary>
    public static NpcArchetypeSpec GetNpcSpec(ushort archetypeId)
    {
        for (int i = 0; i < s_npcs.Length; i++)
        {
            if (s_npcs[i].ArchetypeId == archetypeId)
            {
                return s_npcs[i];
            }
        }

        return s_npcs[0];
    }
}
