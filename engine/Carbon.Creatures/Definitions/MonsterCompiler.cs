// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Combat.Attacks;
using Carbon.Creatures.Serialization;
using Carbon.Primitives.Validation;

namespace Carbon.Creatures.Definitions;

/// <summary>Reads <c>monsters.json</c>, judges it and builds the <see cref="MonsterCatalog"/>.</summary>
public static class MonsterCompiler
{
    /// <summary>Monster catalog document file name.</summary>
    public const string FileName = "monsters.json";

    private const string File = FileName;

    /// <summary>Parses and judges a <c>monsters.json</c> document.</summary>
    /// <exception cref="InvalidDataException">The document is refused; the message begins with its name.</exception>
    public static MonsterCatalog LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Compile(RuleDocumentReader.Read(json, CreaturesJsonContext.Default.MonsterCatalogDocument, File));
    }

    private static MonsterCatalog Compile(MonsterCatalogDocument document)
    {
        MonsterDefinition[] definitions = [.. document.Monsters];
        FrozenDictionary<string, ushort> indexById = Index(definitions);

        MonsterRow[] rows = new MonsterRow[definitions.Length];
        List<AttackProfile> profiles = new(definitions.Length * 2);
        List<AttackProfileDefinition> attacks = new(definitions.Length * 2);
        Dictionary<string, ushort> packIdByName = new(StringComparer.Ordinal);
        for (int i = 0; i < definitions.Length; i++)
        {
            MonsterDefinition def = definitions[i];
            Judge(def);
            rows[i] = new MonsterRow((ushort)profiles.Count, (byte)def.Attacks.Count, -1, PackId(def.Behavior.Pack, packIdByName));
            AddAttacks(i, def, profiles, attacks);
        }

        if (profiles.Count > ushort.MaxValue)
        {
            throw Refuse("Too many attack profiles.");
        }

        for (int i = 0; i < definitions.Length; i++)
        {
            rows[i] = rows[i] with { EliteVariant = EliteIndex(i, definitions, indexById) };
        }

        RequireKnownSummons(attacks, indexById);
        MonsterToughness toughness = document.Toughness;
        if (!(toughness.Health > 0f && toughness.Damage > 0f && float.IsFinite(toughness.Health) && float.IsFinite(toughness.Damage)))
        {
            throw Refuse("toughness needs a positive health and damage.");
        }

        return new MonsterCatalog(definitions, rows, indexById, [.. profiles], [.. attacks]) { Toughness = toughness };
    }

    private static FrozenDictionary<string, ushort> Index(MonsterDefinition[] definitions)
    {
        Dictionary<string, ushort> indexById = new(definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < definitions.Length; i++)
        {
            MonsterDefinition def = definitions[i] ?? throw RefuseNull($"monsters[{i}]");
            if (!indexById.TryAdd(def.Id, (ushort)i))
            {
                throw new InvalidDataException($"{File} monsters[{i}] repeats the id '{def.Id}'.");
            }
        }

        return definitions.Length > ushort.MaxValue
            ? throw Refuse("Too many monster definitions.")
            : indexById.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static void Judge(MonsterDefinition def)
    {
        string? fault = MonsterBodyRules.FaultOfFrame(def) ?? MonsterBehaviorRules.Fault(def) ?? MonsterBodyRules.FaultOfTraits(def);
        if (fault is not null)
        {
            throw Refuse(fault);
        }
    }

    private static ushort PackId(string? pack, Dictionary<string, ushort> packIdByName)
    {
        if (string.IsNullOrEmpty(pack))
        {
            return 0;
        }

        if (!packIdByName.TryGetValue(pack, out ushort packId))
        {
            packId = checked((ushort)(packIdByName.Count + 1));
            packIdByName.Add(pack, packId);
        }

        return packId;
    }

    private static void AddAttacks(int monster, MonsterDefinition def, List<AttackProfile> profiles, List<AttackProfileDefinition> attacks)
    {
        for (int a = 0; a < def.Attacks.Count; a++)
        {
            AttackProfileDefinition attack = def.Attacks[a] ?? throw RefuseNull($"monsters[{monster}].attacks[{a}]");
            if (!MonsterAttackCompiler.HasClip(attack.VisualVfxId))
            {
                throw Refuse($"Monster '{def.Id}' attack #{a}: Unknown visualVfxId '{attack.VisualVfxId}'.");
            }

            try
            {
                profiles.Add(MonsterAttackCompiler.Compile(attack));
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"{File}: Monster '{def.Id}' attack #{a}: {ex.Message}", ex);
            }

            attacks.Add(attack);
        }
    }

    private static int EliteIndex(int monster, MonsterDefinition[] definitions, FrozenDictionary<string, ushort> indexById)
    {
        string? elite = definitions[monster].EliteVariant;
        if (string.IsNullOrEmpty(elite))
        {
            return -1;
        }

        return indexById.TryGetValue(elite, out ushort index) && definitions[index].IsElite && index != monster
            ? index
            : throw Refuse($"Monster '{definitions[monster].Id}' references unknown or non-elite variant '{elite}'.");
    }

    private static void RequireKnownSummons(List<AttackProfileDefinition> attacks, FrozenDictionary<string, ushort> indexById)
    {
        for (int i = 0; i < attacks.Count; i++)
        {
            string? summonId = attacks[i].SummonMonsterId;
            if (!string.IsNullOrEmpty(summonId) && !indexById.ContainsKey(summonId))
            {
                throw Refuse($"Attack profile #{i} references unknown summonMonsterId '{summonId}'.");
            }
        }
    }

    private static InvalidDataException Refuse(string sentence) => new($"{File}: {sentence}");

    private static InvalidDataException RefuseNull(string place) => new($"{File} {place} is null.");
}
