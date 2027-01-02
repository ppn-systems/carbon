// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Primitives.Random;

/// <summary>
/// Domain-separation tags for <see cref="GameplayKey"/> (ADR-026): each roll kind hashes its own tag first, so two kinds
/// never share a stream even when their other inputs collide. Values are 8-byte ASCII tags read little endian; never reuse or renumber one.
/// </summary>
public static class GameplayDomain
{
    /// <summary>Per-epoch subkey derivation.</summary>
    public const ulong Epoch = 0x48434F50455F4B47UL; // "GK_EPOCH"

    /// <summary>Trader stock subkey derivation (stable across restarts).</summary>
    public const ulong TraderStock = 0x45444152545F4B47UL; // "GK_TRADE"

    /// <summary>Forge enhancement attempt.</summary>
    public const ulong Forge = 0x4547524F465F4B47UL; // "GK_FORGE"

    /// <summary>Attempt at drilling a socket (ADR-197 D6).</summary>
    public const ulong Drill = 0x4C4C4952445F4B47UL; // "GK_DRILL"

    /// <summary>Loot table roll of a kill or a gathered node.</summary>
    public const ulong Loot = 0x5F544F4F4C5F4B47UL; // "GK_LOOT_"

    /// <summary>Monster kill loot rolls using <see cref="GameplayDomain"/> entropy.</summary>
    public const ulong MonsterDrop = 0x504F52444D5F4B47UL; // "GK_MDROP"

    /// <summary>Critical hit roll.</summary>
    public const ulong Critical = 0x5F544952435F4B47UL; // "GK_CRIT_"

    /// <summary>Evasion (dodge) roll.</summary>
    public const ulong Evasion = 0x45444156455F4B47UL; // "GK_EVADE"

    /// <summary>Food poisoning roll.</summary>
    public const ulong FoodPoisoning = 0x4E53494F505F4B47UL; // "GK_POISN"

    /// <summary>Monster spawn placement, species and elite rolls.</summary>
    public const ulong Spawn = 0x4E574150535F4B47UL; // "GK_SPAWN"

    /// <summary>Split and scatter of the gold a dying player drops (ADR-031).</summary>
    public const ulong DeathDrop = 0x48544145445F4B47UL; // "GK_DEATH"

    /// <summary>Monster hit status effect proc roll (ADR-029 D7).</summary>
    public const ulong StatusProc = 0x53544154535F4B47UL; // "GK_STATS"

    /// <summary><see cref="GameplayKey.GetHashCode"/> (never a roll).</summary>
    public const ulong HashCode = 0x5F485341485F4B47UL; // "GK_HASH_"

    /// <summary>Sapling items a felled tree or a dug-up stump drops (ADR-040 D1).</summary>
    public const ulong SaplingDrop = 0x4E4C5041535F4B47UL; // "GK_SAPLN"

    /// <summary>Enchanting panel roll: which enchant and which rank (ADR-052).</summary>
    public const ulong Enchant = 0x5448434E455F4B47UL; // "GK_ENCHT"

    /// <summary>Enchant on-hit proc roll, such as a bleed line (ADR-052).</summary>
    public const ulong EnchantHit = 0x5449484E455F4B47UL; // "GK_ENHIT"

    /// <summary>Enchant harvest yield roll: extra drop or rare find (ADR-052).</summary>
    public const ulong EnchantYield = 0x444C594E455F4B47UL; // "GK_ENYLD"

    /// <summary>Bonus rough gem a mined gold vein may drop (ADR-053).</summary>
    public const ulong VeinBonus = 0x534E4F42565F4B47UL; // "GK_VBONS"

    /// <summary>Random loot rolled when a procedural village or shrine chest is materialized.</summary>
    public const ulong ChestLoot = 0x54534548435F4B47UL; // "GK_CHEST"

    /// <summary>What a miner's cache fills with (ADR-194 D5).</summary>
    public const ulong CacheLoot = 0x45484341435F4B47UL; // "GK_CACHE"

    /// <summary>Lucky Wheel prize wedge rolls when redeeming spin tickets (ADR-082).</summary>
    public const ulong LuckyWheel = 0x4C454548575F4B47UL; // "GK_WHEEL"

    /// <summary>Challenge tower wave composition (ADR-095 D6).</summary>
    public const ulong Tower = 0x5245574F545F4B47UL; // "GK_TOWER"

    /// <summary>Fishing bite wait and species rolls (ADR-083 D2).</summary>
    public const ulong Fishing = 0x4E485349465F4B47UL; // "GK_FISHN"

    /// <summary>Base defence wave species and spawn places (ADR-096).</summary>
    public const ulong Defence = 0x434E4645445F4B47UL; // "GK_DEFNC"

    /// <summary>Weather of each period and lightning strikes (ADR-091 D2).</summary>
    public const ulong Weather = 0x48544557465F4B47UL; // "GK_WETH"

    /// <summary>Wandering trader schedule key and visit rolls (ADR-089 D2).</summary>
    public const ulong WanderingTrader = 0x444E41575F4B47UL; // "GK_WAND"

    /// <summary>Which gem a rough gem is cut into (ADR-099 D1).</summary>
    public const ulong GemCut = 0x53544D45475F4B47UL; // "GK_GEMTS"

    /// <summary>Treasure site, circle offset, guards, reward and map drop rolls (ADR-088 D5).</summary>
    public const ulong Treasure = 0x5341455254_4B47UL; // "GKTREAS"

    /// <summary>Farm harvest yields (ADR-103 D6).</summary>
    public const ulong Farming = 0x4D5241465F_4B47UL; // "GKFARM"

    /// <summary>Whether a taming treat works (ADR-104 D1).</summary>
    public const ulong PetTaming = 0x53544550_5F4B47UL; // "GKPETS"

    /// <summary>World boss species and spot per turn, and each character's reward (ADR-102).</summary>
    public const ulong WorldBoss = 0x534F42574B47UL; // "GKWBOS"

    /// <summary>Bounty board contracts and their rewards (ADR-077).</summary>
    public const ulong Bounty = 0x59544E4F425F4B47UL; // "GK_BONTY"

    /// <summary>Whether a kill during a seasonal event also drops a token (ADR-109 D2).</summary>
    public const ulong SeasonToken = 0x4E534145535F4B47UL; // "GK_SEASN"

    /// <summary>The two modifiers of a rift offer (ADR-106 D5).</summary>
    public const ulong Rift = 0x544649525F4B47UL; // "GK_RIFT"

    /// <summary>The extra harvest of the forest shrine blessing (ADR-126 D11).</summary>
    public const ulong ShrineYield = 0x44594853_4B47UL; // "GKSHYD"

    /// <summary>Whether a lunar day brings a Blood Moon (ADR-068).</summary>
    public const ulong NightEvent = 0x54494E5F4B47UL; // "GK_NIT"

    /// <summary>The share of a motherlode's stage each of its crew gets (ADR-194 D8).</summary>
    public const ulong Motherlode = 0x45444F4C5F4B47UL; // "GK_LODE"

    /// <summary>What a great rock holds, drawn as it breaks (ADR-228 D2).</summary>
    public const ulong GreatRock = 0x4B434F52475F4B47UL; // "GK_GROCK"

    /// <summary>The <c>chance</c> of mod script rules (ADR-069).</summary>
    public const ulong ModScript = 0x4353444F4D5F4B47UL; // "GK_MODSC"
}
