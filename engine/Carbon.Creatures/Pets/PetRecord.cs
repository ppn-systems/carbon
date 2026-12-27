// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Pets;

namespace Carbon.Creatures.Pets;

/// <summary>
/// One pet in a stable (ADR-104 D8), and what changes it: hunger, what a fight costs it, being knocked out, recovering and
/// growing. A knocked out pet is away until its wait is over; a starving one follows but neither fights nor grows.
/// </summary>
public sealed class PetRecord
{
    /// <summary>The fullness of a fed pet.</summary>
    public const float MaxFullness = 100f;

    // Above this a pet turns food down.
    private const float FullEnough = 99f;

    // A resting pet heals its whole health in a minute.
    private const float HealPerSecond = 1f / 60f;

    /// <summary>Initializes a pet of <paramref name="species"/>; the defaults are those of a newly tamed one.</summary>
    public PetRecord(
        ushort species,
        byte level = 1,
        uint experience = 0U,
        float fullness = MaxFullness,
        float health = 1f,
        long knockedOutUntilMs = 0L)
    {
        this.Species = species;
        this.Level = level;
        this.Experience = experience;
        this.Fullness = fullness;
        this.Health = health;
        this.KnockedOutUntilMs = knockedOutUntilMs;
    }

    /// <summary>Gets the monster archetype the pet was tamed from.</summary>
    public ushort Species { get; }

    /// <summary>Gets the level, from 1.</summary>
    public byte Level { get; private set; }

    /// <summary>Gets the experience toward the next level.</summary>
    public uint Experience { get; private set; }

    /// <summary>Gets the fullness, 0 to <see cref="MaxFullness"/>.</summary>
    public float Fullness { get; private set; }

    /// <summary>Gets the health as a fraction of the pet's maximum.</summary>
    public float Health { get; private set; }

    /// <summary>Gets when a knocked out pet returns (unix milliseconds); 0 when well.</summary>
    public long KnockedOutUntilMs { get; private set; }

    /// <summary>Gets whether the pet is knocked out.</summary>
    public bool IsKnockedOut => this.KnockedOutUntilMs > 0L;

    /// <summary>Gets whether the pet has nothing left to go on, so it neither fights nor grows.</summary>
    public bool IsStarving => this.Fullness <= 0f;

    /// <summary>Gets whether the pet would take food.</summary>
    public bool IsHungry => this.Fullness <= FullEnough;

    /// <summary>Lets hunger grow by <paramref name="seconds"/> of following.</summary>
    /// <returns>Whether the fullness dropped into another tenth, which is worth telling its owner.</returns>
    public bool Starve(float seconds, PetRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (this.IsStarving)
        {
            return false;
        }

        int before = (int)MathF.Ceiling(this.Fullness / 10f);
        this.Fullness = MathF.Max(0f, this.Fullness - (seconds * MaxFullness / (rules.Settings.HungerMinutes * 60f)));
        return (int)MathF.Ceiling(this.Fullness / 10f) != before;
    }

    /// <summary>Gives the pet one item of food.</summary>
    public void Eat(PetRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        this.Fullness = MathF.Min(MaxFullness, this.Fullness + rules.Settings.FoodFullness);
    }

    /// <summary>Takes the pet's share of a monster's hit of <paramref name="monsterDamage"/>.</summary>
    public void TakeHit(float monsterDamage, PetRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        float taken = monsterDamage * rules.Settings.DamageTakenFraction / rules.MaxHealth(this.Level);
        this.Health = MathF.Max(0f, this.Health - taken);
    }

    /// <summary>Knocks out a pet with no health left until the wait after <paramref name="nowMs"/> is over.</summary>
    /// <returns>Whether it was knocked out.</returns>
    public bool TryKnockOut(long nowMs, PetRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (this.Health > 0f)
        {
            return false;
        }

        this.KnockedOutUntilMs = nowMs + (long)(rules.Settings.KnockedOutSeconds * 1000f);
        return true;
    }

    /// <summary>Brings a knocked out pet back, whole, once its wait is over.</summary>
    /// <returns>Whether it came back now.</returns>
    public bool TryRecover(long nowMs)
    {
        if (!this.IsKnockedOut || nowMs < this.KnockedOutUntilMs)
        {
            return false;
        }

        this.KnockedOutUntilMs = 0L;
        this.Health = 1f;
        return true;
    }

    /// <summary>Gives a hurt pet one second of rest.</summary>
    /// <returns>Whether it was hurt.</returns>
    public bool TryHealOneSecond()
    {
        if (this.Health >= 1f)
        {
            return false;
        }

        this.Health = MathF.Min(1f, this.Health + HealPerSecond);
        return true;
    }

    /// <summary>Gives the pet experience and returns how many levels it gained.</summary>
    public int Grow(uint experience, PetRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int gained = 0;
        ulong total = (ulong)this.Experience + experience;
        uint need = rules.ExperienceToNext(this.Level);
        while (need > 0U && total >= need)
        {
            total -= need;
            this.Level++;
            gained++;
            need = rules.ExperienceToNext(this.Level);
        }

        this.Experience = need > 0U ? (uint)total : 0U;
        return gained;
    }

    /// <summary>Gets the presence of this pet for an owner who does or does not hide it.</summary>
    public PetPresence PresenceWith(in PetOwner owner) =>
        this.IsKnockedOut ? PetPresence.KnockedOut
        : owner.HidesPet ? PetPresence.Hidden
        : PetPresence.Following;
}
