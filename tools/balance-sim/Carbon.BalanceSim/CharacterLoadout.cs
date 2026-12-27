// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Growth;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// The simulated character's combat Power (SM), Potential (TN), equivalent monster stage, direct attribute steps and
/// equipment, held in a real player inventory layout (weapon in hotbar slot 0, armour in slots 36..39, accessories in
/// slots 40..41) so <see cref="CharacterStatCalculator"/> reads it as the server does under ADR-080.
/// </summary>
internal sealed class CharacterLoadout
{
    /// <summary>Number of direct attributes defined by ADR-080 (<see cref="PrimaryAttributeId"/> 0..8).</summary>
    public const int AttributeCount = 9;

    /// <summary>Number of uncapped core attributes (<see cref="PrimaryAttributeId"/> 0..5).</summary>
    public const int CoreAttributeCount = 6;

    /// <summary>Hotbar slot of the weapon.</summary>
    public const int WeaponSlot = 0;

    /// <summary>The armour slots the simulator fills, in equip order.</summary>
    public static readonly int[] ArmorSlots =
    [
        PlayerInventoryLayout.ChestSlot, PlayerInventoryLayout.LegsSlot, PlayerInventoryLayout.HeadSlot, PlayerInventoryLayout.FeetSlot,
    ];

    private readonly ulong[] _spentByAttribute = new ulong[AttributeCount];

    public CharacterLoadout(int level, ulong power = 100UL)
    {
        this.Level = level;
        this.Power = power;
    }

    /// <summary>Gets or sets the equivalent monster stage (<see cref="Carbon.Progression.Characters.PowerStageCurve.GetEquivalentStage"/>).</summary>
    public int Level { get; set; }

    /// <summary>Gets or sets the character's cumulative combat Power (SM, ADR-080).</summary>
    public ulong Power { get; set; }

    /// <summary>Gets or sets the character's unspent Potential (TN, ADR-080).</summary>
    public ulong Potential { get; set; }

    /// <summary>Gets the cumulative Potential (TN) spent on direct attribute steps.</summary>
    public ulong SpentPotential { get; private set; }

    /// <summary>Gets the equipment container.</summary>
    public InventoryContainer Equipment { get; } = new(PlayerInventoryLayout.TotalCapacity);

    /// <summary>Gets the attribute and skill allocations.</summary>
    public CharacterProgressionState Progression { get; } = new();

    /// <summary>Gets the held weapon.</summary>
    public ItemSlot Weapon => this.Equipment.GetSlot(WeaponSlot);

    /// <summary>Gets the total steps allocated across the 6 core attributes (0..5).</summary>
    public uint TotalCoreSteps
    {
        get
        {
            uint sum = 0U;
            for (int i = 0; i < CoreAttributeCount; i++)
            {
                sum += this.Progression.GetAttribute((PrimaryAttributeId)i);
            }

            return sum;
        }
    }

    /// <summary>Gets the total steps allocated across the 3 capped special attributes (6..8).</summary>
    public uint TotalSpecialSteps
    {
        get
        {
            uint sum = 0U;
            for (int i = CoreAttributeCount; i < AttributeCount; i++)
            {
                sum += this.Progression.GetAttribute((PrimaryAttributeId)i);
            }

            return sum;
        }
    }

    /// <summary>Maps an equipment slot kind to its inventory slot.</summary>
    /// <param name="kind">Slot kind.</param>
    /// <returns>Inventory slot index, or <c>-1</c>.</returns>
    public static int SlotOf(EquipmentSlotKind kind) => kind switch
    {
        EquipmentSlotKind.MainHand => WeaponSlot,
        EquipmentSlotKind.Head => PlayerInventoryLayout.HeadSlot,
        EquipmentSlotKind.Chest => PlayerInventoryLayout.ChestSlot,
        EquipmentSlotKind.Legs => PlayerInventoryLayout.LegsSlot,
        EquipmentSlotKind.Feet => PlayerInventoryLayout.FeetSlot,
        EquipmentSlotKind.Accessory1 => PlayerInventoryLayout.Accessory1Slot,
        EquipmentSlotKind.Accessory2 => PlayerInventoryLayout.Accessory2Slot,
        EquipmentSlotKind.None or EquipmentSlotKind.OffHand or EquipmentSlotKind.Tool or _ => -1,
    };

    /// <summary>
    /// Greedily purchases direct attribute steps using available <see cref="Potential"/> (TN) along <paramref name="split"/>,
    /// obeying per-attribute escalating TN cost curves and the current Dark Fantasy Power Realm's step caps (ADR-080).
    /// </summary>
    /// <param name="config">Progression rules.</param>
    /// <param name="split">Target TN share per attribute id (0..8).</param>
    public void SpendPotential(ProgressionConfig config, IReadOnlyList<double> split)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(split);
        int limit = Math.Min(split.Count, AttributeCount);
        while (this.Potential > 0UL)
        {
            int bestIndex = -1;
            ulong bestCost = 0UL;
            double bestRatio = double.PositiveInfinity;
            for (int i = 0; i < limit; i++)
            {
                double weight = split[i];
                if (weight <= 0d)
                {
                    continue;
                }

                PrimaryAttributeId attr = (PrimaryAttributeId)i;
                uint currentSteps = this.Progression.GetAttribute(attr);
                if (config.AttributeSteps.GetRemainingSteps(attr, currentSteps, this.Power) == 0U)
                {
                    continue;
                }

                ulong stepCost = config.AttributeSteps.GetAttributeCost(attr).ComputeStepCost(currentSteps);
                if (stepCost == 0UL || stepCost > this.Potential)
                {
                    continue;
                }

                double ratio = (_spentByAttribute[i] + stepCost) / weight;
                if (ratio < bestRatio)
                {
                    bestRatio = ratio;
                    bestIndex = i;
                    bestCost = stepCost;
                }
            }

            if (bestIndex < 0)
            {
                break;
            }

            this.Potential -= bestCost;
            this.SpentPotential += bestCost;
            _spentByAttribute[bestIndex] += bestCost;
            this.Progression.AddAttribute((PrimaryAttributeId)bestIndex, 1U);
        }
    }

    /// <summary>
    /// Resets and allocates attributes for a character whose Power (SM) and earned Potential (TN) match
    /// <see cref="Carbon.Progression.Characters.PowerStageCurve.GetStagePowerThreshold"/> at <see cref="Level"/> (or an explicit <paramref name="power"/>).
    /// </summary>
    /// <param name="config">Progression rules.</param>
    /// <param name="split">Target TN share per attribute id (0..8).</param>
    /// <param name="power">Optional explicit combat Power (SM); defaults to the stage threshold of <see cref="Level"/>.</param>
    public void AllocateAttributes(ProgressionConfig config, IReadOnlyList<double> split, ulong? power = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(split);
        for (int i = 0; i < AttributeCount; i++)
        {
            this.Progression.SetAttribute((PrimaryAttributeId)i, 0U);
            _spentByAttribute[i] = 0UL;
        }

        this.SpentPotential = 0UL;
        ulong resolvedPower = power ?? config.StagePower.GetStagePowerThreshold(this.Level);
        this.Power = Math.Max(100UL, resolvedPower);
        this.Potential = this.Power > 100UL ? this.Power - 100UL : 0UL;
        this.SpendPotential(config, split);
    }

    /// <summary>Copies this character (stage, SM/TN, attribute steps and every equipped slot).</summary>
    /// <returns>An independent copy.</returns>
    public CharacterLoadout Clone()
    {
        CharacterLoadout copy = new(this.Level, this.Power)
        {
            Potential = this.Potential,
            SpentPotential = this.SpentPotential,
        };
        Array.Copy(_spentByAttribute, copy._spentByAttribute, AttributeCount);
        this.Progression.CopyTo(copy.Progression);
        for (int i = 0; i < this.Equipment.Capacity; i++)
        {
            copy.Equipment.SetSlot(i, this.Equipment.GetSlot(i));
        }

        return copy;
    }
}
