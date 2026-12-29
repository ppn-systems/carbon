// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Catalog;

namespace Carbon.Application.World.Acts;

/// <summary>
/// Which command is which act (ADR-135). Every <see cref="WorldCommandKind"/> stands in the table, as an act or as none;
/// a test holds it to that.
/// </summary>
internal static class PlayerActTable
{
    private static readonly FrozenDictionary<WorldCommandKind, CommandAct> s_byKind = new Dictionary<WorldCommandKind, CommandAct>
    {
        [WorldCommandKind.HarvestProp] = new(PlayerAct.Swing, ActPlace.Tile),
        [WorldCommandKind.PlaceStructure] = new(PlayerAct.Hammer, ActPlace.Tile),
        [WorldCommandKind.DemolishStructure] = new(PlayerAct.Fell, ActPlace.Tile),
        [WorldCommandKind.ToggleDoor] = new(PlayerAct.Reach, ActPlace.Tile),
        [WorldCommandKind.SetResting] = default,
        [WorldCommandKind.SleepUntilDawn] = default,
        [WorldCommandKind.PlaceStructureBatch] = new(PlayerAct.Hammer, ActPlace.FirstTile),
        [WorldCommandKind.RepairStructure] = new(PlayerAct.Hammer, ActPlace.Tile),
        [WorldCommandKind.UninstallStructure] = new(PlayerAct.Fell, ActPlace.Tile),
        [WorldCommandKind.ToggleNoRoof] = default,
        [WorldCommandKind.UpdateBuildPermission] = default,
        [WorldCommandKind.SelectHotbarSlot] = default,
        [WorldCommandKind.CraftRecipe] = default,
        [WorldCommandKind.MoveInventorySlot] = default,
        [WorldCommandKind.UpgradeInventoryItem] = new(PlayerAct.Hammer, ActPlace.Self),
        [WorldCommandKind.DropInventoryItem] = default,
        [WorldCommandKind.SplitInventorySlot] = default,
        [WorldCommandKind.SortInventory] = default,
        [WorldCommandKind.DestroyInventoryItem] = default,
        [WorldCommandKind.RepairItem] = new(PlayerAct.Hammer, ActPlace.Self),
        [WorldCommandKind.EnchantItem] = new(PlayerAct.Reach, ActPlace.Self),
        [WorldCommandKind.TraderOpen] = default,
        [WorldCommandKind.TraderSellBatch] = default,
        [WorldCommandKind.TraderBuyBatch] = default,
        [WorldCommandKind.FurnaceOpen] = new(PlayerAct.Reach, ActPlace.Tile),
        [WorldCommandKind.FurnaceTransfer] = default,
        [WorldCommandKind.ChestOpen] = new(PlayerAct.Reach, ActPlace.Tile),
        [WorldCommandKind.ChestTransfer] = default,
        [WorldCommandKind.SocketItem] = new(PlayerAct.Reach, ActPlace.Self),
        [WorldCommandKind.DrillSocket] = new(PlayerAct.Hammer, ActPlace.Self),
        [WorldCommandKind.PlayerTradeRequest] = default,
        [WorldCommandKind.PlayerTradeRespond] = default,
        [WorldCommandKind.PlayerTradeOffer] = default,
        [WorldCommandKind.PlayerTradeCommand] = default,
        [WorldCommandKind.AllocateCharacterPoint] = default,
        [WorldCommandKind.Respawn] = default,
        [WorldCommandKind.EquipSkillSlot] = default,
        [WorldCommandKind.CreativeSpawnItem] = default,
        [WorldCommandKind.CreativeFlight] = default,
        [WorldCommandKind.SkillTraining] = default,
        [WorldCommandKind.CharacterRespec] = default,
        [WorldCommandKind.FishingCast] = default,
        [WorldCommandKind.FishingReel] = default,
        [WorldCommandKind.FishingPlay] = default,
        [WorldCommandKind.DuelCommand] = default,
        [WorldCommandKind.GuildVaultOpen] = new(PlayerAct.Reach, ActPlace.Tile),
        [WorldCommandKind.GuildVaultDeposit] = default,
        [WorldCommandKind.GuildVaultWithdraw] = default,
        [WorldCommandKind.GuildVaultDonate] = default,
        [WorldCommandKind.TreasureDig] = new(PlayerAct.Dig, ActPlace.Self),
        [WorldCommandKind.TreasureGiveUp] = default,
        [WorldCommandKind.AuctionOpen] = default,
        [WorldCommandKind.AuctionCreate] = default,
        [WorldCommandKind.AuctionBuy] = default,
        [WorldCommandKind.AuctionCancel] = default,
        [WorldCommandKind.AuctionClaim] = default,
        [WorldCommandKind.GuildWarCommand] = default,
        [WorldCommandKind.FarmPlant] = new(PlayerAct.Sow, ActPlace.Tile),
        [WorldCommandKind.FarmWater] = new(PlayerAct.Pour, ActPlace.Tile),
        [WorldCommandKind.FarmHarvest] = new(PlayerAct.Pluck, ActPlace.Tile),
        [WorldCommandKind.FarmClear] = new(PlayerAct.Till, ActPlace.Tile),
        [WorldCommandKind.PetCommand] = default,
        [WorldCommandKind.QuestAccept] = default,
        [WorldCommandKind.QuestTurnIn] = default,
        [WorldCommandKind.QuestTrack] = default,
        [WorldCommandKind.QuestSkip] = default,
        [WorldCommandKind.SeasonExchange] = default,
        [WorldCommandKind.SeasonSwitch] = default,
        [WorldCommandKind.MailOpen] = default,
        [WorldCommandKind.MailSend] = default,
        [WorldCommandKind.MailClaim] = default,
        [WorldCommandKind.QuickStack] = default,
        [WorldCommandKind.StorageWatch] = default,
        [WorldCommandKind.ShrinePray] = new(PlayerAct.Kneel, ActPlace.Tile),
        [WorldCommandKind.WaystoneRename] = default,
        [WorldCommandKind.BountyAccept] = default,
        [WorldCommandKind.BountyAbandon] = default,
        [WorldCommandKind.BountyClaim] = default,
    }.ToFrozenDictionary();

    /// <summary>Gets whether the table names <paramref name="kind"/>, as an act or as none.</summary>
    public static bool Names(WorldCommandKind kind) => s_byKind.ContainsKey(kind);

    /// <summary>Gets the row of <paramref name="kind"/>, whatever a command of it carries.</summary>
    public static CommandAct Of(WorldCommandKind kind) => s_byKind.GetValueOrDefault(kind);

    /// <summary>
    /// Gets what <paramref name="command"/> is seen as. What it carries can change that: a farm plot is tilled rather
    /// than hammered, and closing a window reaches for nothing.
    /// </summary>
    public static CommandAct Of(in WorldCommand command)
    {
        CommandAct row = Of(command.Kind);
        if (command.Kind is WorldCommandKind.PlaceStructure or WorldCommandKind.PlaceStructureBatch)
        {
            return row with { Act = ItemActRules.OfStructure(command.StructureType) };
        }

        bool showsNothing = command.Kind is WorldCommandKind.ChestOpen or WorldCommandKind.FurnaceOpen && command.Arg0 == 0;
        return showsNothing ? default : row;
    }
}
