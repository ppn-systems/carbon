// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Primitives.Validation;

namespace Carbon.Combat.Statuses.Config;

/// <summary>Refuses a <c>status_effects.json</c> document that is inconsistent.</summary>
internal static class StatusEffectValidator
{
    private const string FileName = StatusEffectCatalog.FileName;

    /// <summary>Checks <paramref name="document"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is inconsistent.</exception>
    public static void Validate(StatusEffectsDocument document)
    {
        if (document.SchemaVersion != 1)
        {
            throw new InvalidDataException($"{FileName} schemaVersion {document.SchemaVersion} is not supported.");
        }

        HashSet<ushort> ids = [];
        Dictionary<string, StatusEffectDefinition> keys = new(StringComparer.Ordinal);
        HashSet<StatusDerivation> derivations = [];
        foreach (StatusEffectDefinition def in document.Effects ?? throw new InvalidDataException($"{FileName} must define effects."))
        {
            if (def is null || def.Id == 0 || !ids.Add(def.Id))
            {
                throw new InvalidDataException($"{FileName} has a missing, zero or duplicate effect id.");
            }

            RequireName(def.Key, $"effect {def.Id} key");
            RequireName(def.Icon, $"effect '{def.Key}' icon");
            if (!keys.TryAdd(def.Key, def))
            {
                throw new InvalidDataException($"{FileName} has a duplicate effect key '{def.Key}'.");
            }

            if (def.Derived != StatusDerivation.None)
            {
                if (!derivations.Add(def.Derived) || def.DurationSeconds != 0f || def.TickIntervalSeconds != 0f)
                {
                    throw new InvalidDataException($"{FileName} derived effect '{def.Key}' must be unique per condition and untimed.");
                }
            }
            else
            {
                RequireRange(def.DurationSeconds, 0.05f, 86_400f, def.Key, "durationSeconds");
            }

            RequireRange(def.MaxStacks, 1f, 20f, def.Key, "maxStacks");
            RequireRange(def.TickIntervalSeconds, 0f, 600f, def.Key, "tickIntervalSeconds");
            if (def.IsPercentMaxHealth)
            {
                if (def.TickIntervalSeconds <= 0f || def.Magnitude <= 0f || def.Magnitude > 1f)
                {
                    throw new InvalidDataException($"{FileName} percent-max-HP effect '{def.Key}' needs tickIntervalSeconds > 0 and magnitude in (0, 1].");
                }

                RequireRange(def.MagnitudePerLevel, 0f, 1f, def.Key, "magnitudePerLevel");
            }
            else
            {
                RequireRange(def.Magnitude, 0f, 10_000f, def.Key, "magnitude");
                RequireRange(def.MagnitudePerLevel, 0f, 10_000f, def.Key, "magnitudePerLevel");
            }

            RequireRange(def.MoveSpeedMultiplier, 0.05f, 3f, def.Key, "moveSpeedMultiplier");
            RequireRange(def.HealthRegenMultiplier, 0f, 10f, def.Key, "healthRegenMultiplier");
            RequireRange(def.StaminaRegenMultiplier, 0f, 10f, def.Key, "staminaRegenMultiplier");
            RequireRange(def.HarvestYieldMultiplier, 1f, 3f, def.Key, "harvestYieldMultiplier");
            RequireRange(def.MaxLevel, 1f, byte.MaxValue, def.Key, "maxLevel");
            RequireRange(def.MoveSpeedMultiplierPerLevel, -1f, 1f, def.Key, "moveSpeedMultiplierPerLevel");
            RequireRange(def.HealthRegenMultiplierPerLevel, -1f, 1f, def.Key, "healthRegenMultiplierPerLevel");
            RequireRange(def.StaminaRegenMultiplierPerLevel, -1f, 1f, def.Key, "staminaRegenMultiplierPerLevel");
            RequireRange(def.DamageDealtMultiplier, 0.05f, 3f, def.Key, "damageDealtMultiplier");
            RequireRange(def.DamageDealtMultiplierPerLevel, -1f, 1f, def.Key, "damageDealtMultiplierPerLevel");
            RequireRange(def.ViewRadiusMultiplier, StatusEffectDefinition.MinViewRadiusMultiplier, 3f, def.Key, "viewRadiusMultiplier");
            RequireRange(def.ViewRadiusMultiplierPerLevel, -1f, 1f, def.Key, "viewRadiusMultiplierPerLevel");
            if (def.MaxLevel == 1 && (def.MagnitudePerLevel != 0f || def.MoveSpeedMultiplierPerLevel != 0f ||
                def.HealthRegenMultiplierPerLevel != 0f || def.StaminaRegenMultiplierPerLevel != 0f ||
                def.DamageDealtMultiplierPerLevel != 0f || def.ViewRadiusMultiplierPerLevel != 0f))
            {
                throw new InvalidDataException($"{FileName} effect '{def.Key}' scales per level but has maxLevel 1.");
            }

            if (def.MagnitudePerLevel > 0f && def.TickIntervalSeconds <= 0f)
            {
                throw new InvalidDataException($"{FileName} effect '{def.Key}' has a magnitudePerLevel but no tickIntervalSeconds.");
            }
            if (def.Magnitude > 0f && def.TickIntervalSeconds <= 0f)
            {
                throw new InvalidDataException($"{FileName} effect '{def.Key}' has a magnitude but no tickIntervalSeconds.");
            }
        }

        if (document.Shrines is null)
        {
            throw new InvalidDataException($"{FileName} needs a shrines block.");
        }

        RequireRange(document.Shrines.PrayerSeconds, 0.1f, 30f, "shrines", "prayerSeconds");
        RequireRange(document.Shrines.DailyLimit, 1f, 16f, "shrines", "dailyLimit");

        if (document.HeavyHit is { } heavy)
        {
            RequireTimed(keys, heavy.Effect, "heavyHit");
            RequireRange(heavy.MinDamageFraction, 0.01f, 1f, "heavyHit", "minDamageFraction");
        }

        if (document.RestedOnWake is { } rested)
        {
            RequireTimed(keys, rested.Effect, "restedOnWake");
            RequireRange(rested.MinRestFraction, 0.01f, 1f, "restedOnWake", "minRestFraction");
        }

        foreach (MonsterStatusProc proc in document.MonsterProcs ?? [])
        {
            if (proc is null || string.IsNullOrWhiteSpace(proc.Monster))
            {
                throw new InvalidDataException($"{FileName} has a monster proc without a monster.");
            }

            RequireTimed(keys, proc.Effect, $"monsterProcs[{proc.Monster}]");
            RequireRange(proc.Chance, 0f, 1f, proc.Monster, "chance");
            RequireRange(proc.Level, 1f, byte.MaxValue, proc.Monster, "level");
            RequireRange(proc.DurationSeconds, 0f, 86_400f, proc.Monster, "durationSeconds");
            RequireRange(proc.MinDamageFraction, 0f, 1f, proc.Monster, "minDamageFraction");
        }

        if (document.ProcLevelScaling is { } scaling)
        {
            RequireRange(scaling.MonsterLevelsPerEffectLevel, 0f, 1000f, "procLevelScaling", "monsterLevelsPerEffectLevel");
            RequireRange(scaling.NightBonusLevels, 0f, byte.MaxValue, "procLevelScaling", "nightBonusLevels");
        }
    }

    private static void RequireTimed(Dictionary<string, StatusEffectDefinition> keys, string key, string owner)
    {
        if (!keys.TryGetValue(key ?? string.Empty, out StatusEffectDefinition? def) || def.Derived != StatusDerivation.None)
        {
            throw new InvalidDataException($"{FileName} {owner} names '{key}', which is not a timed effect.");
        }
    }

    private static void RequireName(string value, string what)
    {
        bool valid = !string.IsNullOrEmpty(value) && value.Length <= 48;
        for (int i = 0; valid && i < value.Length; i++)
        {
            char c = value[i];
            valid = c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_';
        }

        if (!valid)
        {
            throw new InvalidDataException($"{FileName} {what} '{value}' must be 1-48 characters of [a-z0-9_].");
        }
    }

    private static void RequireRange(float value, float min, float max, string owner, string name) =>
        ConfigRange.Require(value, min, max, FileName, $"{owner}.{name}");
}
