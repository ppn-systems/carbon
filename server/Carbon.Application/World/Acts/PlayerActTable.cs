// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Props;
using Carbon.Items.Definitions;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Maps.Building.Structures;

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
        [WorldCommandKind.DuelCommand] = default,
        [WorldCommandKind.GuildVaultOpen] = default,
        [WorldCommandKind.GuildVaultDeposit] = default,
        [WorldCommandKind.GuildVaultWithdraw] = default,
        [WorldCommandKind.GuildVaultDonate] = default,
        [WorldCommandKind.TreasureDig] = new(PlayerAct.Dig, ActPlace.Self),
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

    /// <summary>
    /// Gets what <paramref name="command"/> is seen as. What it carries can change that: a farm plot is tilled rather
    /// than hammered, giving a hunt up digs nothing, and closing a window reaches for nothing.
    /// </summary>
    public static CommandAct Of(in WorldCommand command)
    {
        CommandAct row = s_byKind.GetValueOrDefault(command.Kind);
        if (command.Kind is WorldCommandKind.PlaceStructure or WorldCommandKind.PlaceStructureBatch)
        {
            return row with { Act = OfStructure(command.StructureType) };
        }

        bool showsNothing =
            (command.Kind == WorldCommandKind.TreasureDig && command.Arg0 != (ushort)TreasureAction.Dig) ||
            (command.Kind is WorldCommandKind.ChestOpen or WorldCommandKind.FurnaceOpen && command.Arg0 == 0);
        return showsNothing ? default : row;
    }

    /// <summary>Gets what placing <paramref name="item"/> from the hand is seen as.</summary>
    public static PlayerAct OfPlaceable(ItemArchetype item) =>
        item.Code == PropHarvestService.SaplingCode ? PlayerAct.Sow : OfStructure((StructureKind)item.PlaceableStructureType);

    /// <summary>Gets what putting <paramref name="structure"/> down is seen as, from the build menu or from the hand.</summary>
    public static PlayerAct OfStructure(StructureKind structure) =>
        structure == StructureKind.FarmPlot ? PlayerAct.Till : PlayerAct.Hammer;
}
