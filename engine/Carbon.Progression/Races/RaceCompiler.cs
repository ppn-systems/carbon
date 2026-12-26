// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Primitives.Validation;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;
using static Carbon.Progression.Races.RaceFields;

namespace Carbon.Progression.Races;

/// <summary>Reads and judges <c>races.json</c> (ADR-042, ADR-170) and builds the <see cref="RaceCatalog"/> of it.</summary>
public static class RaceCompiler
{
    /// <summary>The only schema version this build reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private const int MaxBodies = 8;

    /// <summary>Parses and compiles <c>races.json</c>.</summary>
    /// <param name="json">JSON object text.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the payload is empty, malformed or a value is invalid.</exception>
    public static RaceCatalog LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Compile(RuleDocumentReader.Read(json, ProgressionJsonContext.Default.RaceDocument, "races.json"));
    }

    /// <summary>Judges and compiles <paramref name="document"/>.</summary>
    /// <param name="document">Parsed document.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when a value is invalid.</exception>
    public static RaceCatalog Compile(RaceDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.SchemaVersion != CurrentSchemaVersion)
        {
            throw Refuse($"schemaVersion must be {CurrentSchemaVersion} (was {document.SchemaVersion}).");
        }

        if (document.Races.Count == 0)
        {
            throw Refuse("needs at least one race.");
        }

        Dictionary<ushort, RaceDefinition> byId = [];
        HashSet<string> codes = new(StringComparer.Ordinal);
        RaceDefinition[] races = new RaceDefinition[document.Races.Count];
        for (int r = 0; r < races.Length; r++)
        {
            RaceDefinition race = document.Races[r] ?? throw Refuse($"races[{r}] is null.");
            string at = $"races[{r}]";
            if (race.Id == 0)
            {
                throw Refuse($"{at} id must be 1..65535 (0 means no race).");
            }

            RequireCode(race.Code, $"{at}.code");
            RequireKey(race.NameKey, $"{at}.nameKey");
            if (byId.ContainsKey(race.Id))
            {
                throw Refuse($"{at} repeats race id {race.Id}.");
            }

            if (!codes.Add(race.Code))
            {
                throw Refuse($"{at} repeats race code '{race.Code}'.");
            }

            JudgeBodies(race.Bodies, at);
            races[r] = race with { Options = AppearanceCompiler.Compile(race.Options, at) };
            JudgeModifiers(race.StatModifiers, at);
            byId.Add(race.Id, races[r]);
        }

        return new RaceCatalog(races, byId.ToFrozenDictionary());
    }

    private static void JudgeBodies(IReadOnlyList<BodyTypeDefinition> bodies, string at)
    {
        if (bodies.Count is 0 or > MaxBodies)
        {
            throw Refuse($"{at}.bodies needs 1..{MaxBodies} body types.");
        }

        HashSet<byte> ids = [];
        HashSet<string> codes = new(StringComparer.Ordinal);
        for (int b = 0; b < bodies.Count; b++)
        {
            BodyTypeDefinition body = bodies[b] ?? throw Refuse($"{at}.bodies[{b}] is null.");
            string bat = $"{at}.bodies[{b}]";
            RequireCode(body.Code, $"{bat}.code");
            RequireKey(body.NameKey, $"{bat}.nameKey");
            RequireRigPath(body.Rig, $"{bat}.rig");
            if (!ids.Add(body.Id))
            {
                throw Refuse($"{bat} repeats body id {body.Id}.");
            }

            if (!codes.Add(body.Code))
            {
                throw Refuse($"{bat} repeats body code '{body.Code}'.");
            }
        }
    }

    private static void JudgeModifiers(StatBlock m, string at)
    {
        ReadOnlySpan<float> values =
        [
            m.MaxHealth, m.MaxMana, m.MaxStamina, m.Defense, m.MagicResist, m.Attack, m.SpellPower, m.CritChance,
            m.CritDamage, m.AttackSpeed, m.MoveSpeed, m.Evasion, m.HealthRegen, m.ManaRegen,
        ];
        for (int i = 0; i < values.Length; i++)
        {
            if (!float.IsFinite(values[i]) || MathF.Abs(values[i]) > 10_000f)
            {
                throw Refuse($"{at}.statModifiers must be finite and within ±10000.");
            }
        }
    }
}
