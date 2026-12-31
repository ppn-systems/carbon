// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Rewards;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// The numbers of the sheet (ADR-021): the derived stats of the local character and, while a <c>+</c> button is hovered,
/// the stats one more point in that attribute would give. Everything comes from the synced <c>progression.json</c>
/// and <c>items.json</c> through <see cref="CharacterStatCalculator"/>, the same code the server runs, so the preview
/// matches what the server will compute. The server still decides whether a point can be spent.
/// </summary>
internal sealed class CharacterStatsPreview
{
    /// <summary>Allocatable attributes in panel order.</summary>
    public static readonly ImmutableArray<PrimaryAttributeId> Attributes =
    [
        PrimaryAttributeId.MaxHealth,
        PrimaryAttributeId.MaxMana,
        PrimaryAttributeId.Attack,
        PrimaryAttributeId.SpellPower,
        PrimaryAttributeId.Defense,
        PrimaryAttributeId.MagicResist,
        PrimaryAttributeId.MaxStamina,
        PrimaryAttributeId.Critical,
        PrimaryAttributeId.Agility,
    ];

    private readonly CharacterProgressionState _current = new();
    private readonly CharacterProgressionState _preview = new();
    private InventoryContainer? _inventory;
    private KillGains _gains;

    /// <summary>Gets the config the last <c>Update</c> used (<see langword="null"/> before the first sync).</summary>
    public ProgressionConfig? Config { get; private set; }

    /// <summary>Gets the current derived stats.</summary>
    public DerivedCharacterStats Current { get; private set; }

    /// <summary>Gets the stats with one more point in <see cref="PreviewAttribute"/> (equal to <see cref="Current"/> without a preview).</summary>
    public DerivedCharacterStats Preview { get; private set; }

    /// <summary>Gets the attribute being previewed, if any.</summary>
    public PrimaryAttributeId? PreviewAttribute { get; private set; }

    /// <summary>Gets what the worn gems add to a kill, from the same sums the server takes (ADR-198).</summary>
    public KillGains Gains => _gains;

    /// <summary>Gets the character level used.</summary>
    public int Level { get; private set; } = 1;

    /// <summary>
    /// Recomputes from the read views. Returns <see langword="false"/> (and keeps no stats) until <c>progression.json</c>
    /// has been synced.
    /// </summary>
    public bool Update(ICharacterProfile profile, IWorldCombatView combatView, IWorldInventoryView inventoryView, ProgressionConfig? config,
        PrimaryAttributeId? hovered)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(combatView);
        ArgumentNullException.ThrowIfNull(inventoryView);
        IWorldCombatView combat = combatView;
        IWorldInventoryView inventory = inventoryView;
        Span<uint> points = stackalloc uint[Attributes.Length];
        for (int i = 0; i < Attributes.Length; i++)
        {
            points[i] = combat.Growth.GetAttributePoints(Attributes[i]);
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        int stage = config?.StagePower.GetEquivalentStage(combat.LocalPlayerPower) ?? 1;
        // The race's numbers, a mod's race among them, as the server's own config lists them (ADR-042).
        StatBlock? race = profile.Races.Current?.FindRace(combatView.Growth.RaceId)?.StatModifiers;
        return this.Update(config, inventory.Items.Rules, stage, combat.LocalPlayerPotential, points, slots, inventory.SelectedHotbarSlot, hovered, combat.LocalPlayerPower, race);
    }

    /// <summary>Recomputes from explicit inputs (see the read-model overload).</summary>
    public bool Update(
        ProgressionConfig? config,
        ItemRules rules,
        int stage,
        ulong potential,
        ReadOnlySpan<uint> attributePoints,
        ReadOnlySpan<ItemSlot> slots,
        byte selectedHotbarSlot,
        PrimaryAttributeId? hovered,
        ulong power = ulong.MaxValue,
        StatBlock? raceModifiers = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        this.Config = config;
        if (config is null)
        {
            this.PreviewAttribute = null;
            return false;
        }

        this.Level = Math.Clamp(stage, 1, ushort.MaxValue);
        for (int i = 0; i < Attributes.Length; i++)
        {
            _current.SetAttribute(Attributes[i], i < attributePoints.Length ? attributePoints[i] : 0U);
        }

        InventoryContainer inventory = this.FillInventory(slots);
        _gains.Follow(rules.Gems.Sum(rules.Items, inventory, selectedHotbarSlot));
        this.Current = CharacterStatCalculator.Compute(rules, config, inventory, selectedHotbarSlot, _current, raceModifiers);

        if (hovered is PrimaryAttributeId attr &&
            config.Attributes.Get(attr) is not null)
        {
            AttributeCostConfig costCurve = config.AttributeSteps.GetAttributeCost(attr);
            uint curSteps = _current.GetAttribute(attr);
            if (config.AttributeSteps.GetRemainingSteps(attr, curSteps, power) > 0U &&
                potential >= costCurve.ComputeBatchCost(curSteps, 1))
            {
                _current.CopyTo(_preview);
                _preview.AddAttribute(attr, 1U);
                this.Preview = CharacterStatCalculator.Compute(rules, config, inventory, selectedHotbarSlot, _preview, raceModifiers);
                this.PreviewAttribute = attr;
                return true;
            }
        }

        this.Preview = this.Current;
        this.PreviewAttribute = null;
        return true;
    }

    private InventoryContainer FillInventory(ReadOnlySpan<ItemSlot> slots)
    {
        _inventory ??= new InventoryContainer(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < slots.Length && i < _inventory.Capacity; i++)
        {
            _inventory.SetSlot(i, in slots[i]);
        }

        return _inventory;
    }
}
