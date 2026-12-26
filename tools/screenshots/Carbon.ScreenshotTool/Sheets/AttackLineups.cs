// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>One row of an attack timeline: an attack with its telegraph as the server announces it.</summary>
internal readonly record struct AttackRow(
    ushort ArchetypeId, AttackKind Kind, AttackAreaShape Shape, float Radius, float HalfAngle, string Label, float Damage, VfxClipId? Impact);

/// <summary>
/// The rows of the attack timeline pages: one row for each way each named monster strikes, read from
/// <c>monsters.json</c>.
/// </summary>
internal static class AttackLineups
{
    public static readonly string[] Monsters =
    [
        "wild_slime", "slime_king", "rock_golem", "frost_wolf", "ash_wraith", "skeleton_archer", "orc_shaman", "orc_warlord",
        "crimson_demon", "death_knight", "shore_crab", "drift_jelly", "abyss_eel", "moss_warden", "gnoll_raider",
        "tundra_yeti", "reef_siren", "crypt_spider", "crypt_warden",
    ];

    public static readonly string[] Bosses =
    [
        "crimson_overlord", "glacial_titan", "elder_rootwarden", "mire_matriarch", "tempest_roc", "sun_scarab_pharaoh",
        "gnoll_warchief",
    ];

    /// <summary>Gets the rows of the named monsters, in the order named.</summary>
    public static AttackRow[] Of(string[] ids)
    {
        MonsterCatalog catalog = MonsterCatalog.FromJson(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "resources", "config", "monsters.json")));
        List<AttackRow> rows = [];
        HashSet<(AttackKind, AttackAreaShape, bool, bool)> seen = [];
        foreach (string id in ids)
        {
            ushort index = catalog.GetIndex(id);
            MonsterDefinition def = catalog.GetDefinition(index);
            catalog.GetAttackProfileRange(index, out ushort first, out int count);
            seen.Clear();
            for (int a = 0; a < count; a++)
            {
                AttackProfile profile = catalog.AttackProfiles[first + a];
                AttackPhaseChangedEvent blow = AnnouncedBlow.Of(in profile);
                bool allRound = blow.HalfAngleRadians >= MathF.PI - 0.01f && blow.Kind == AttackKind.Melee;
                if (!seen.Add((blow.Kind, blow.Shape, allRound, profile.ProjectileCount > 1)))
                {
                    continue;
                }

                string way = (blow.Kind, allRound) switch
                {
                    (AttackKind.Melee, true) => "Slam",
                    (AttackKind.Melee, false) => "Swing",
                    (AttackKind.Projectile, _) => profile.ProjectileCount > 1 ? "Volley" : "Shot",
                    (AttackKind.Spell, _) => blow.Shape == AttackAreaShape.Cone ? "Cone spell" : "Marked spell",
                    _ => "Leap",
                };
                VfxClipId? impact = profile.VisualVfxId == 0 ? null : (VfxClipId)profile.VisualVfxId;
                rows.Add(new AttackRow(def.ArchetypeId, blow.Kind, blow.Shape, blow.AreaRadius, blow.HalfAngleRadians,
                    $"{def.DisplayName} - {way}", profile.DamageMultiplier, impact));
            }
        }

        return [.. rows];
    }
}
