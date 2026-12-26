// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what runs the queued requests of the players of one world.</summary>
internal sealed class RequestParts
{
    public RequestParts(WorldBlueprint built)
    {
        this.FishingRequests = new(built.Environment.Cast, built.Environment.Reel, built.Ground.Commands);
        this.SeasonRequests = new(built.Settlement.Seasons, built.Ground.Commands);
        this.FarmRequests = new(built.Field.Fields, built.Ground.Commands);
        this.ShrineRequests = new(built.Gate, built.Command.Shrines, built.Ground.Commands);
        this.InventoryRequests = new(built.Command.Bag, built.Ground.Commands);
        this.ForgeRequests = new(built.Command.Enhancement, built.Command.Wallets, built.Command.Enchanting, built.Command.Sockets, built.Ground.Commands);
        this.CreativeRequests = new(built.Command.CreativeHand, built.Command.CreativeFlight, built.Ground.Commands);
        this.CommandExecutor = new(
            new PlayerCommandGates(built.Conflict.Death, built.Character.BagLocks, built.Ground.Players),
            built.Hand.Acts,
            new TargetWorldCommands(built.Target),
            this.InventoryRequests,
            this.ForgeRequests,
            this.CreativeRequests,
            this.FishingRequests,
            built.Treasure.TreasureRequests,
            built.Character.QuestRequests,
            this.SeasonRequests,
            built.Pet.PetStable,
            this.FarmRequests,
            this.ShrineRequests,
            built.Command.Harvest);
    }

    internal WorldCommandExecutor CommandExecutor { get; }

    internal Fishing.FishingRequests FishingRequests { get; }

    internal Inventory.InventoryRequests InventoryRequests { get; }

    internal Inventory.ForgeRequests ForgeRequests { get; }

    internal Creative.CreativeRequests CreativeRequests { get; }

    internal Seasons.SeasonRequests SeasonRequests { get; }

    internal Farming.FarmRequests FarmRequests { get; }

    internal Shrines.ShrineRequests ShrineRequests { get; }
}
