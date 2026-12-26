// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Items.Catalog;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.Host.Tests;

// What the wear tests read: the changes and the stats that a worn or broken piece asks for.
internal sealed class RecordingWornGear : ICharacterChanges, IWornGear
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly ProgressionConfig s_progression = ProgressionConfig.LoadShippedDefaults();

    public int InventoryDirtyMarks { get; private set; }

    public int StatRecomputes { get; private set; }

    public int EquipmentBroadcasts { get; private set; }

    public void MarkExchanged(PlayerState state)
    {
    }

    public void MarkDirty(PlayerState state, bool inventoryChanged)
    {
        if (inventoryChanged)
        {
            this.InventoryDirtyMarks++;
        }
    }

    public ushort EffectiveLevel { get; set; } = ushort.MaxValue;

    public void RecomputeDerivedStats(PlayerState state)
    {
        this.StatRecomputes++;
        state.Stats = CharacterStatCalculator.Compute(s_rules, s_progression, state.Inventory, state.Session.SelectedHotbarSlot, state.Progression);
    }

    public void RecomputeDerivedStats(PlayerState state, byte hotbarSlot)
    {
        state.Session = state.Session with { SelectedHotbarSlot = hotbarSlot };
        this.RecomputeDerivedStats(state);
    }

    public void BroadcastEquipment(PlayerState state) => this.EquipmentBroadcasts++;
}
