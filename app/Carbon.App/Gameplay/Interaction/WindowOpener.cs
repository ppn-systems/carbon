// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Auction;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;

namespace Carbon.App.Gameplay.Interaction;

/// <summary>
/// The one place that knows which window answers what the player stands at: what an NPC offers the click, the interact key
/// and its prompt alike, and which window serves each <see cref="InteractionKind"/>.
/// </summary>
/// <param name="terrain">The world the hero is in.</param>
/// <param name="economy">The wheel, the tower, the rift, the forge and journeys.</param>
/// <param name="auction">The auction house.</param>
/// <param name="bounties">The bounty board.</param>
/// <param name="hud">HUD that draws the windows.</param>
internal sealed class WindowOpener(
    IWorldTerrainView terrain,
    IWorldEconomyView economy,
    IAuctionSession auction,
    IBountySession bounties,
    HudOverlay hud) : IWindowOpener
{
    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly HudOverlay _hud = hud ?? throw new ArgumentNullException(nameof(hud));

    /// <summary>
    /// Gets what an NPC offers, or <see cref="InteractionKind.None"/>. The first that holds wins: the talk a quest asks
    /// for, the trade, the NPC's own service, the teaching, the forge. A trading teacher or smith is asked for its trade,
    /// whose window leads on to the other.
    /// </summary>
    /// <param name="capabilities">What the NPC offers.</param>
    /// <param name="isTalkGoal">Whether a quest of the player sends them to talk to it.</param>
    public static InteractionKind KindOf(NpcCapabilities capabilities, bool isTalkGoal) =>
        isTalkGoal ? InteractionKind.Quest
        : (capabilities & NpcCapabilities.Trader) != 0 ? InteractionKind.Trade
        : (capabilities & NpcCapabilities.Quest) != 0 ? InteractionKind.Quest
        : (capabilities & NpcCapabilities.Auction) != 0 ? InteractionKind.Auction
        : (capabilities & NpcCapabilities.Tower) != 0 ? InteractionKind.Tower
        : (capabilities & NpcCapabilities.Festival) != 0 ? InteractionKind.Festival
        : (capabilities & NpcCapabilities.Rift) != 0 ? InteractionKind.Rift
        : (capabilities & NpcCapabilities.LuckyWheel) != 0 ? InteractionKind.LuckyWheel
        : (capabilities & NpcCapabilities.SkillMaster) != 0 ? InteractionKind.SkillMaster
        : (capabilities & NpcCapabilities.ForgeArtisan) != 0 ? InteractionKind.Forge
        : InteractionKind.None;

    /// <summary>Gets whether a player at <paramref name="player"/> is near enough to click the NPC at <paramref name="npc"/>.</summary>
    public static bool IsInClickReach(HandRule hand, Vector2 player, Vector2 npc) =>
        hand.ReachesPoint(player, npc, InteractionReach.TalkPx);

    /// <inheritdoc/>
    public bool TryOpen(in InteractionTarget target)
    {
        switch (target.Kind)
        {
            case InteractionKind.Forge:
                return _hud.ForgeWindow.TryOpen();
            case InteractionKind.Auction:
                return auction.TryOpen();
            case InteractionKind.BountyBoard:
                _hud.BountyBoardWindow.Open(bounties, target.TileX, target.TileY);
                return true;
            case InteractionKind.InnBoard:
                _hud.InnBoardWindow.Open(target.TileX, target.TileY);
                return true;
            case InteractionKind.SkillMaster:
                _hud.SkillMasterWindow.Open(target.NetworkId);
                return true;
            case InteractionKind.LuckyWheel:
                _hud.LuckyWheelWindow.Open(economy.LuckyWheel, target.NetworkId);
                return true;
            case InteractionKind.Tower:
                _hud.TowerWindow.Open(economy.Tower, target.NetworkId);
                return true;
            case InteractionKind.Quest:
                _hud.QuestWindow.Open(target.NetworkId);
                return true;
            case InteractionKind.Festival:
                _hud.FestivalWindow.Open(target.NetworkId);
                return true;
            case InteractionKind.Rift:
                _hud.RiftWindow.Open(economy.Rift, target.NetworkId);
                return true;
            case InteractionKind.Waystone:
                _hud.WaystoneWindow.Open(economy.Travel, _terrain.WorldId, target.TileX, target.TileY);
                return true;
            case InteractionKind.Craft:
            case InteractionKind.Cook:
            case InteractionKind.Brew:
                _hud.PlayerWindow.OpenCraftingAt(StationAct.StationOf(target.Kind));
                return true;
            case InteractionKind.None:
            case InteractionKind.PickUp:
            case InteractionKind.PickUpFull:
            case InteractionKind.Trade:
            case InteractionKind.OpenDoor:
            case InteractionKind.CloseDoor:
            case InteractionKind.Portal:
            case InteractionKind.Furnace:
            case InteractionKind.Chest:
            case InteractionKind.EnterCave:
            case InteractionKind.ExitCave:
            case InteractionKind.DescendShaft:
            case InteractionKind.ClimbAscent:
            case InteractionKind.GuildVault:
            case InteractionKind.Mailbox:
            case InteractionKind.FarmPlant:
            case InteractionKind.FarmWater:
            case InteractionKind.FarmFill:
            case InteractionKind.FarmHarvest:
            case InteractionKind.FarmClear:
            case InteractionKind.Shrine:
            default:
                return false;
        }
    }
}
