// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Creatures.Pets;

/// <summary>JSON shape of <c>resources/config/pets.json</c> (server-only, ADR-104).</summary>
public sealed record PetDocument
{
    /// <summary>Gets the document version.</summary>
    public int Version { get; init; }

    /// <summary>Gets the taming bait item id.</summary>
    public uint TreatItem { get; init; }

    /// <summary>Gets the health fraction below which a monster can be tamed.</summary>
    public float TameHealthFraction { get; init; }

    /// <summary>Gets how far a treat reaches, in tiles.</summary>
    public float TameReachTiles { get; init; }

    /// <summary>Gets the chance of the first treat.</summary>
    public float TameChance { get; init; }

    /// <summary>Gets what every failure adds for the same species.</summary>
    public float TameChancePerMiss { get; init; }

    /// <summary>Gets the top level.</summary>
    public int MaxLevel { get; init; }

    /// <summary>Gets the experience of level one; level n needs n times this.</summary>
    public int ExperiencePerLevel { get; init; }

    /// <summary>Gets the experience a kill gives, on top of the monster's level.</summary>
    public int KillExperience { get; init; }

    /// <summary>Gets a bite as a fraction of the owner's strike at level one.</summary>
    public float DamageFractionMin { get; init; }

    /// <summary>Gets a bite as a fraction of the owner's strike at the top level.</summary>
    public float DamageFractionMax { get; init; }

    /// <summary>Gets the seconds between bites.</summary>
    public float BiteSeconds { get; init; }

    /// <summary>Gets how far from the owner a target may be, in tiles.</summary>
    public float EngageTiles { get; init; }

    /// <summary>Gets the health at level one.</summary>
    public float Health { get; init; }

    /// <summary>Gets the health each level adds.</summary>
    public float HealthPerLevel { get; init; }

    /// <summary>Gets the share of a monster's hit a fighting pet takes.</summary>
    public float DamageTakenFraction { get; init; }

    /// <summary>Gets the seconds a knocked out pet stays away.</summary>
    public float KnockedOutSeconds { get; init; }

    /// <summary>Gets the minutes a full pet takes to starve while it follows.</summary>
    public float HungerMinutes { get; init; }

    /// <summary>Gets the fullness one food item gives.</summary>
    public float FoodFullness { get; init; }

    /// <summary>Gets the item ids a pet eats: meat, fish and crops.</summary>
    public IReadOnlyList<uint>? FoodItems { get; init; }

    /// <summary>Gets the tameable species.</summary>
    public IReadOnlyList<PetSpeciesDocument>? Species { get; init; }
}
