// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Networking.World;

namespace Carbon.Desktop.Networking.Session;

/// <summary>What the hero carries, and the acts of the hero's own body that the features start.</summary>
internal sealed class SessionCarried
{
    public InventoryBag Bag { get; }

    public InventoryGainTracker Gains { get; }

    public InventoryFilling Filling { get; }

    public InventorySession Inventory { get; }

    public ItemRequestNumbers ItemNumbers { get; } = new();

    public NightSleepSession NightSleep { get; }

    public LocalActionState Action { get; }

    public OwnActs Acts { get; }

    public SessionCarried(SessionCore core)
    {
        ArgumentNullException.ThrowIfNull(core);
        GameConfigSession data = core.GameData;
        this.Bag = new InventoryBag(core.World);
        this.Gains = new InventoryGainTracker(this.Bag, data.Items, data.Foods, () => core.Avatar.PositionLocked, core.Feedback);
        this.NightSleep = new NightSleepSession(() => core.Outbox.Ready);
        this.Action = new LocalActionState(this.NightSleep);
        this.Filling = new InventoryFilling(this.Bag, this.Gains, core.Outbox);
        this.Inventory = new InventorySession(this.Bag, this.Filling, this.Gains, data.Items, core.Avatar, core.Feedback);
        this.Acts = new OwnActs(core.World, core.Avatar, this.Action, this.Bag, data.Items, data.Foods);
    }
}
