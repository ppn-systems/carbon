// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Audio.Creatures;

/// <summary>The one table from monster archetype (<c>monsters.json</c> <c>archetypeId</c>) to voice family.</summary>
internal static class CreatureFamilies
{
    /// <summary>Gets the family, or <see langword="null"/> for an archetype the game does not ship (a mod's monster).</summary>
    public static CreatureFamily? Of(ushort archetypeId) => archetypeId switch
    {
        // wild_slime, slime_king, piranha_slime, drift_jelly
        101 or 109 or 111 or 112 => CreatureFamily.Slime,
        // rock_golem, glacial_titan, moss_warden, elder_rootwarden, glowcap_brute, magma_tortoise, root_fire_keeper
        102 or 116 or 119 or 126 or 146 or 152 or 154 => CreatureFamily.Stone,
        // frost_wolf, abyss_eel, abyss_leviathan, thornback_boar, bog_lurker, shade_panther,
        // cinder_salamander, plains_stalker_hound, sand_wyrm, tundra_yeti, tidecaller_hydra, pale_wader,
        // shard_stag, kiln_hound
        103 or 113 or 114 or 118 or 120 or 122 or 124 or 131 or 135 or 136 or 139 or 149 or 150 or 153 => CreatureFamily.Beast,
        // shore_crab, dune_scorpion, sand_crawler_hatchling, sun_scarab_pharaoh, crypt_spider, gloom_snapper, prism_weaver
        110 or 121 or 130 or 138 or 142 or 148 or 151 => CreatureFamily.Insect,
        // skeleton_archer, death_knight, bone_stalker, crypt_warden
        105 or 117 or 143 or 145 => CreatureFamily.Undead,
        // ash_wraith, orc_shaman, mire_matriarch, dust_djinn, reef_siren, abyss_gazer
        104 or 106 or 127 or 134 or 137 or 144 => CreatureFamily.Caster,
        // crimson_demon, orc_warlord, crimson_overlord, tide_reaver, gnoll_raider, gnoll_trapper,
        // gnoll_warchief
        107 or 108 or 115 or 129 or 132 or 133 or 140 => CreatureFamily.Humanoid,
        // bloom_moth, storm_harpy, tempest_roc, blood_bat, spore_drifter
        123 or 125 or 128 or 141 or 147 => CreatureFamily.Flying,
        _ => null,
    };

    /// <summary>Gets the cue id of one family sound; a boss has its own, pitched down.</summary>
    public static string Cue(CreatureFamily family, CreatureSound sound, bool boss) =>
        s_cues[((((int)family * SoundCount) + (int)sound) * 2) + (boss ? 1 : 0)];

    private const int SoundCount = 4;

    private static readonly string[] s_cues = BuildCues();

    private static string[] BuildCues()
    {
        CreatureFamily[] families = System.Enum.GetValues<CreatureFamily>();
        string[] cues = new string[families.Length * SoundCount * 2];
        int i = 0;
        foreach (CreatureFamily family in families)
        {
            foreach (CreatureSound sound in System.Enum.GetValues<CreatureSound>())
            {
                string id = $"creature_{family}_{sound}".ToLowerInvariant();
                cues[i++] = id;
                cues[i++] = id + "_boss";
            }
        }

        return cues;
    }
}
