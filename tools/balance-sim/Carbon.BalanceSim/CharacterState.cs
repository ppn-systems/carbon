// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>What the simulated character is and holds: the hero and its derived stats, the wallet, the materials and the clock.</summary>
internal sealed class CharacterState(CombatModel combat, Wallet wallet)
{
    private DerivedCharacterStats _stats;
    private ulong _instance = 100UL;

    /// <summary>Gets the character.</summary>
    public CharacterLoadout Hero { get; } = new(1, 100UL);

    /// <summary>Gets the gold and diamonds.</summary>
    public Wallet Wallet { get; } = wallet;

    /// <summary>Gets the stored materials.</summary>
    public Stockpile Stock { get; } = new();

    /// <summary>Gets or sets the play time so far.</summary>
    public double Seconds { get; set; }

    /// <summary>Gets the play time spent on quests, the tower, the world boss and treasures, part of <see cref="Seconds"/>.</summary>
    public double SourceSeconds { get; private set; }

    /// <summary>Gets the play time spent at a vein instead of a fight, part of <see cref="Seconds"/>.</summary>
    public double MiningSeconds { get; private set; }

    /// <summary>Charges time spent at a vein instead of a fight.</summary>
    /// <param name="seconds">Seconds.</param>
    public void SpendMining(double seconds)
    {
        this.Seconds += seconds;
        this.MiningSeconds += seconds;
    }

    /// <summary>Charges the time of a source beside hunting.</summary>
    /// <param name="seconds">Seconds.</param>
    public void SpendOnSource(double seconds)
    {
        this.Seconds += seconds;
        this.SourceSeconds += seconds;
    }

    /// <summary>Gets or sets the transaction tick: it orders wallet movements and keys the gameplay rolls.</summary>
    public ulong Tick { get; set; }

    /// <summary>Gets the stats of the hero as last refreshed.</summary>
    public ref readonly DerivedCharacterStats Stats => ref _stats;

    /// <summary>Recomputes the stats after the hero changed.</summary>
    public void RefreshStats() => _stats = combat.Stats(this.Hero);

    /// <summary>Wears an item and recomputes the stats.</summary>
    /// <param name="slot">Equipment slot.</param>
    /// <param name="item">Item, or empty.</param>
    public void Equip(int slot, ItemSlot item)
    {
        this.Hero.Equipment.SetSlot(slot, item);
        this.RefreshStats();
    }

    /// <summary>Gets a fresh item instance id.</summary>
    /// <returns>Instance id.</returns>
    public ulong NextInstance() => ++_instance;
}
