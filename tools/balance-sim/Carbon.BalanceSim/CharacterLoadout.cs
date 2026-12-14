// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// The simulated character's level, attribute points and equipment, held in a real player inventory layout (weapon in
/// hotbar slot 0, armour in slots 36..39) so <see cref="CharacterStatCalculator"/> reads it as the server does.
/// </summary>
internal sealed class CharacterLoadout
{
    /// <summary>Hotbar slot of the weapon.</summary>
    public const int WeaponSlot = 0;

    /// <summary>The armour slots the simulator fills, in equip order.</summary>
    public static readonly int[] ArmorSlots =
    [
        PlayerInventoryLayout.ChestSlot, PlayerInventoryLayout.LegsSlot, PlayerInventoryLayout.HeadSlot, PlayerInventoryLayout.FeetSlot,
    ];

    public CharacterLoadout(int level) => this.Level = level;

    /// <summary>Gets or sets the character level.</summary>
    public int Level { get; set; }

    /// <summary>Gets the equipment container.</summary>
    public InventoryContainer Equipment { get; } = new(PlayerInventoryLayout.TotalCapacity);

    /// <summary>Gets the attribute allocations.</summary>
    public CharacterProgressionState Progression { get; } = new();

    /// <summary>Gets the held weapon.</summary>
    public ItemSlot Weapon => this.Equipment.GetSlot(WeaponSlot);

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

    /// <summary>Spends every attribute point <see cref="Level"/> grants along <paramref name="split"/>.</summary>
    /// <param name="config">Progression rules.</param>
    /// <param name="split">Share per attribute id (0..4).</param>
    public void AllocateAttributes(ProgressionConfig config, IReadOnlyList<double> split)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(split);
        int total = config.GetTotalStatPoints(this.Level);
        double cumulative = 0d;
        int given = 0;
        for (int i = 0; i < split.Count && i < 6; i++)
        {
            cumulative += split[i];
            int upTo = (int)Math.Floor(total * cumulative);
            this.Progression.SetAttribute((PrimaryAttributeId)i, (uint)Math.Max(0, upTo - given));
            given = Math.Max(given, upTo);
        }
    }

    /// <summary>Copies this character (level, points and every equipped slot).</summary>
    /// <returns>An independent copy.</returns>
    public CharacterLoadout Clone()
    {
        CharacterLoadout copy = new(this.Level);
        this.Progression.CopyTo(copy.Progression);
        for (int i = 0; i < this.Equipment.Capacity; i++)
        {
            copy.Equipment.SetSlot(i, this.Equipment.GetSlot(i));
        }

        return copy;
    }
}
