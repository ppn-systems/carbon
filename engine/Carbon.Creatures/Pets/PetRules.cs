// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Serialization;

namespace Carbon.Creatures.Pets;

/// <summary>The validated pet rules compiled from <c>pets.json</c> against the monster catalog (ADR-104).</summary>
public sealed class PetRules
{
    /// <summary>The document file name.</summary>
    public const string FileName = "pets.json";

    private readonly Dictionary<ushort, PetTrait> _species;

    private PetRules(PetDocument settings, Dictionary<ushort, PetTrait> species)
    {
        this.Settings = settings;
        _species = species;
    }

    /// <summary>Gets the tuning numbers.</summary>
    public PetDocument Settings { get; }

    /// <summary>Gets the trait of a tameable monster archetype.</summary>
    public bool TryGetTrait(ushort species, out PetTrait trait) => _species.TryGetValue(species, out trait);

    /// <summary>Gets whether a pet eats <paramref name="itemId"/>.</summary>
    public bool Eats(uint itemId)
    {
        IReadOnlyList<uint> foods = this.Settings.FoodItems!;
        for (int i = 0; i < foods.Count; i++)
        {
            if (foods[i] == itemId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the chance of a treat after <paramref name="misses"/> failures on the same species.</summary>
    public float TameChance(int misses) => Math.Min(1f, this.Settings.TameChance + (Math.Max(0, misses) * this.Settings.TameChancePerMiss));

    /// <summary>Gets the experience that takes a pet from <paramref name="level"/> to the next; 0 at the top.</summary>
    public uint ExperienceToNext(int level) =>
        level >= this.Settings.MaxLevel ? 0U : (uint)(Math.Max(1, level) * this.Settings.ExperiencePerLevel);

    /// <summary>Gets a pet's maximum health.</summary>
    public float MaxHealth(int level) => this.Settings.Health + (this.Settings.HealthPerLevel * (level - 1));

    /// <summary>Gets one bite from the owner's own strike.</summary>
    public float BiteDamage(float ownerStrike, int level)
    {
        float t = this.Settings.MaxLevel <= 1 ? 1f : Math.Clamp((level - 1f) / (this.Settings.MaxLevel - 1f), 0f, 1f);
        float fraction = this.Settings.DamageFractionMin + ((this.Settings.DamageFractionMax - this.Settings.DamageFractionMin) * t);
        return Math.Max(0f, ownerStrike) * fraction;
    }

    /// <summary>Gives a pet experience and returns how many levels it gained.</summary>
    public int Grow(PetRecord pet, uint experience)
    {
        ArgumentNullException.ThrowIfNull(pet);
        int gained = 0;
        ulong total = (ulong)pet.Experience + experience;
        uint need = this.ExperienceToNext(pet.Level);
        while (need > 0U && total >= need)
        {
            total -= need;
            pet.Level++;
            gained++;
            need = this.ExperienceToNext(pet.Level);
        }

        pet.Experience = need > 0U ? (uint)total : 0U;
        return gained;
    }

    /// <summary>Parses, validates and compiles a <c>pets.json</c> document.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static PetRules LoadFromJson(string json, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(monsters);
        PetDocument? d;
        try
        {
            d = JsonSerializer.Deserialize(json, CreaturesJsonContext.Default.PetDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{FileName} is malformed: {ex.Message}", ex);
        }

        Require(d is { Version: >= 1 }, "version must be >= 1");
        Require(d!.TreatItem > 0U, "treatItem is required");
        Require(d.TameHealthFraction is > 0f and <= 1f && d.TameReachTiles is > 0f and <= 8f, "bad taming reach");
        Require(d.TameChance is > 0f and <= 1f && d.TameChancePerMiss is >= 0f and <= 1f, "bad taming chance");
        Require(d.MaxLevel is >= 1 and <= 200 && d.ExperiencePerLevel is >= 1 and <= 100_000 && d.KillExperience >= 0, "bad growth");
        Require(d.DamageFractionMin is > 0f and < 0.1f && d.DamageFractionMax >= d.DamageFractionMin && d.DamageFractionMax < 0.1f, "a bite stays under 10 %");
        Require(d.BiteSeconds >= 1f && d.EngageTiles is > 0f and <= 12f, "bad fight numbers");
        Require(d.Health > 0f && d.HealthPerLevel >= 0f && d.DamageTakenFraction is >= 0f and <= 1f && d.KnockedOutSeconds > 0f, "bad health numbers");
        Require(d.HungerMinutes > 0f && d.FoodFullness is > 0f and <= 100f, "bad hunger numbers");

        Require(d.FoodItems is { Count: > 0 }, "foodItems must not be empty");

        IReadOnlyList<PetSpeciesDocument> entries = d.Species ?? [];
        Require(entries.Count > 0, "species must not be empty");
        Dictionary<ushort, PetTrait> species = new(entries.Count);
        foreach (PetSpeciesDocument entry in entries)
        {
            Require(monsters.TryGetIndex(entry.Monster, out ushort index), $"unknown monster '{entry.Monster}'");
            MonsterDefinition def = monsters.GetDefinition(index);
            Require(!def.IsBoss && !def.IsElite && def.Habitat is null, $"'{entry.Monster}' is not a common land monster");
            Require(Enum.TryParse(entry.Trait, ignoreCase: true, out PetTrait trait) && trait != PetTrait.None, $"unknown trait '{entry.Trait}'");
            Require(species.TryAdd(def.ArchetypeId, trait), $"'{entry.Monster}' is listed twice");
        }

        return new PetRules(d, species);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{FileName}: {message}.");
        }
    }
}
