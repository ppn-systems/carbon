// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters.S2C;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>The hero's health, mana, stamina ceiling and power, as the server last told them.</summary>
internal sealed class HeroVitals
{
    private const ulong LeastPower = 100UL;

    /// <summary>Initializes the vitals of a hero the server has said nothing of.</summary>
    public HeroVitals() => this.Reset();

    public float Health { get; set; }

    public float MaxHealth { get; set; }

    public ulong Power { get; set; }

    public ulong Potential { get; private set; }

    public float Mana { get; private set; }

    public float MaxMana { get; private set; }

    public float MaxStamina { get; private set; }

    /// <summary>Gets <paramref name="told"/>, or the least power anyone has when it is below that.</summary>
    public static ulong AtLeast(ulong told) => Math.Max(LeastPower, told);

    /// <summary>Forgets what was told.</summary>
    public void Reset()
    {
        this.Health = 100f;
        this.MaxHealth = 100f;
        this.Power = LeastPower;
        this.Potential = 0UL;
        this.Mana = 80f;
        this.MaxMana = 80f;
        this.MaxStamina = 100f;
    }

    /// <summary>Takes its share of the answer to an entry.</summary>
    public void Take(SelectCharacterReply enter)
    {
        this.Power = AtLeast(enter.Power);
        this.Potential = enter.Potential;
        this.Health = enter.CurrentHealth;
        this.MaxHealth = MathF.Max(1f, enter.MaxHealth);
        this.Mana = enter.CurrentMana;
        this.MaxMana = MathF.Max(1f, enter.MaxMana);
        this.MaxStamina = MathF.Max(1f, enter.MaxStamina);
    }

    /// <summary>Takes its share of the hero's own spawn.</summary>
    public void Take(EntityEnteredViewEvent spawn)
    {
        this.Health = spawn.CurrentHealth;
        this.MaxHealth = spawn.MaxHealth > 0f ? spawn.MaxHealth : 100f;
        this.Power = AtLeast(spawn.Power);
    }

    /// <summary>Takes its share of the hero's numbers.</summary>
    /// <param name="stats">The numbers.</param>
    /// <param name="castInGrace">Whether a predicted cast may not have reached the server yet: its mana stays spent.</param>
    /// <returns>The power gained since the numbers before.</returns>
    public ulong Take(PlayerStatsChangedEvent stats, bool castInGrace)
    {
        ulong before = this.Power;
        float mana = this.Mana;
        this.Power = AtLeast(stats.Power);
        this.Potential = stats.Potential;
        this.Health = stats.CurrentHealth;
        this.MaxHealth = MathF.Max(1f, stats.MaxHealth);
        this.Mana = castInGrace ? MathF.Min(mana, stats.CurrentMana) : stats.CurrentMana;
        this.MaxMana = MathF.Max(1f, stats.MaxMana);
        this.MaxStamina = MathF.Max(1f, stats.MaxStamina);
        return this.Power > before ? this.Power - before : 0UL;
    }

    /// <summary>Locally predicts mana regeneration toward <see cref="MaxMana"/>.</summary>
    public void RegenerateMana(float deltaSeconds, float manaRegenPerSecond)
    {
        if (deltaSeconds > 0f && this.Mana < this.MaxMana)
        {
            this.Mana = MathF.Min(this.MaxMana, this.Mana + (manaRegenPerSecond * deltaSeconds));
        }
    }

    /// <summary>Deducts <paramref name="cost"/> mana locally for action prediction.</summary>
    public void SpendMana(float cost)
    {
        if (cost > 0f)
        {
            this.Mana = MathF.Max(0f, this.Mana - cost);
        }
    }
}
