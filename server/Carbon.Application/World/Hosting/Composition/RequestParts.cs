// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what runs the queued requests of the players of one world.</summary>
internal sealed class RequestParts
{
    public RequestParts(WorldBlueprint built)
    {
        this.FishingRequests = new(built.Environment.Cast, built.Environment.Reel, built.Environment.Play, built.Ground.Commands);
        this.SeasonRequests = new(built.Settlement.FestivalExchange, built.Settlement.SeasonNow, built.Gate, built.Ground.Commands);
        this.FarmRequests = new(built.Field.Fields, built.Ground.Commands);
        this.ShrineRequests = new(built.Gate, built.Command.Shrines, built.Ground.Commands);
        this.InventoryRequests = new(new Inventory.BagSnapshot(built.Gate, built.Ground.Players), built.Tick.Pickups, built.Ground.Commands);
        this.ForgeRequests = new(built.Ground.Commands);
        this.CreativeRequests = new(built.Command.CreativeHand, built.Command.CreativeFlight, built.Ground.Commands);
        this.InputRequests = new(built.Gate, built.Ground.Players, built.Ground.Traits, built.Action.HeldItemKinds, built.Lifecycle.MoveInputs);
        this.ProgressionRequests = new(
            new(
                built.Gate,
                built.Ground.Players,
                built.Ground.Simulation,
                built.Character.AttributeAllocation,
                built.Character.SkillBar,
                built.Character.Updates),
            new(
                built.Gate,
                built.Ground.Players,
                built.Ground.Simulation,
                built.Character.SkillTraining,
                built.Character.Updates,
                built.Ground.Time,
                built.Ground.NpcReach),
            new(
                built.Gate,
                built.Ground.Players,
                built.Ground.Simulation,
                built.Character.AttributeAllocation,
                new Progression.ResetElixirs(built.Ground.Tables, built.Character.Codex, built.Character.Changes, built.Ground.BagReplicator),
                new Progression.ResetNews(built.Ground.Simulation, built.Character.Updates, built.Character.CombatAnnouncer)),
            built.Ground.Commands);
        this.SurvivalRequests = new(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Environment.Rest,
            new Death.Respawn(
                built.Ground.Traits.IsRift, built.Ground.Simulation, built.Conflict.RevivalPrice, built.Ground.Clock, built.Ground.BagReplicator,
                built.Environment.Revival, built.Hand.Protection),
            built.Ground.Commands);
        this.BuildingRequests = new(built.Building.Placements, built.Building.Structures, built.Building.DoorRequests, built.Ground.Commands);
        this.BuildRightsRequests = new(built.Gate, built.Ground.Players, built.Creature.Permissions, built.Field.Fields, built.Ground.Commands);
        this.WaystoneRequests = new(built.Gate, built.Field.WaystoneNames, built.Ground.Commands);
        this.CommandExecutor = new(
            new PlayerCommandGates(this.SurvivalRequests, built.Character.BagLocks, built.Ground.Players),
            built.Hand.Acts,
            built.Hand.CommandActs,
            this.BuildingRequests,
            this.BuildRightsRequests,
            this.WaystoneRequests,
            built.Settlement.BountyCommands,
            built.Command.HotbarSelection,
            built.Command.SlotArrangement,
            built.Command.ItemDrop,
            built.Command.CraftWork,
            built.Command.EnhanceWork,
            built.Command.RepairWork,
            built.Command.EnchantWork,
            built.Command.SocketWork,
            built.Command.DrillWork,
            this.CreativeRequests,
            this.ProgressionRequests,
            this.SurvivalRequests,
            this.FishingRequests,
            built.Treasure.TreasureRequests,
            built.Character.QuestRequests,
            this.SeasonRequests,
            built.Pet.PetStable,
            this.FarmRequests,
            this.ShrineRequests,
            built.Sleep.Requests,
            built.Command.Harvest);
    }

    internal WorldCommandExecutor CommandExecutor { get; }

    internal Fishing.FishingRequests FishingRequests { get; }

    internal Inventory.InventoryRequests InventoryRequests { get; }

    internal Inventory.Forge.ForgeRequests ForgeRequests { get; }

    internal Creative.CreativeRequests CreativeRequests { get; }

    internal Players.Steps.PlayerInputs InputRequests { get; }

    internal Progression.ProgressionRequests ProgressionRequests { get; }

    internal Death.SurvivalRequests SurvivalRequests { get; }

    internal Construction.BuildingRequests BuildingRequests { get; }

    internal Construction.Permissions.BuildRightsRequests BuildRightsRequests { get; }

    internal FastTravel.WaystoneRequests WaystoneRequests { get; }

    internal Seasons.SeasonRequests SeasonRequests { get; }

    internal Farming.FarmRequests FarmRequests { get; }

    internal Shrines.ShrineRequests ShrineRequests { get; }
}
