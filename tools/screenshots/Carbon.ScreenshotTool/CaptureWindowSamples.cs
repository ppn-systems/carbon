// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Social;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Hud.Minimap.WorldMap;
using Carbon.App.Networking.Activities;
using Carbon.App.Networking.Session;
using Carbon.App.Networking.World.Lifecycle;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Opens the windows a player reaches only at a place or through a character, with sample contents where the server would
/// send them: <c>vault</c>, <c>vault_log</c>, <c>wheel</c>, <c>codex_compendium</c>, <c>codex_bestiary</c>, <c>bounty</c>,
/// <c>tower</c>, <c>tower_new</c>, <c>tower_high</c>, <c>tower_chosen</c>, <c>tower_fight</c>, <c>tower_last</c>, <c>tower_rest</c>,
/// <c>tower_chest</c>, <c>waystone</c>, <c>map_pins</c>, <c>map_far</c>, <c>map_panned</c>, <c>map_legend</c>, <c>map_ruins</c>, <c>map_own</c>, <c>waystone_near</c>, <c>gems</c>, <c>combine</c> and <c>skill_master</c>.
/// </summary>
internal static class CaptureWindowSamples
{
    private const int VaultSize = 54;

    /// <summary>Opens the window <paramref name="modal"/> names; <see langword="false"/> when it is none of these.</summary>
    public static bool TryOpen(HudOverlay hud, IWorldReadModel world, string modal)
    {
        switch (modal)
        {
            case "vault":
            case "vault_log":
            case "vault_donate":
                hud.GuildVaultWindow.Show(Vault(world.Items.Rules.ItemCatalog));
                hud.GuildVaultWindow.View.ShowLog = modal == "vault_log";
                hud.GuildVaultWindow.View.ConfirmDonate = modal == "vault_donate" ? 2 : -1;
                return true;
            case "wheel":
                hud.LuckyWheelWindow.Show(0UL);
                return true;
            case "codex_compendium":
            case "codex_bestiary":
                hud.Input.OpenCodexModal();
                hud.CodexWindow.State.ActiveTab = modal == "codex_bestiary" ? CodexModalTab.Bestiary : CodexModalTab.Compendium;
                CaptureCodexSample.Fill(world, hud.CodexWindow.State);
                return true;
            case "bounty":
                hud.State.Windows.CloseAll();
                Board(hud, world);
                return true;
            case "inn_board":
                OpenInnBoard(hud, world);
                return true;
            case "tower":
            case "tower_new":
            case "tower_high":
                hud.TowerWindow.Show(0UL);
                CaptureTowerSample.Window(world, modal == "tower" ? (ushort)30 : modal == "tower_high" ? (ushort)57 : (ushort)0);
                return true;
            case "tower_chosen":
                hud.TowerWindow.Show(0UL);
                CaptureTowerSample.Window(world, 57);
                hud.TowerWindow.Choose(60);
                return true;
            case "tower_fight":
            case "tower_last":
            case "tower_rest":
            case "tower_chest":
                CaptureTowerSample.Run(world, modal);
                return true;
            case "waystone":
                ShowWaystones(hud, world);
                return true;
            case "map_pins":
                ShowMapWithPins(hud, world);
                return true;
            case "map_far":
                hud.Input.OpenWorldMapModal();
                hud.WorldMapWindow.Map.Camera.SetRadius(WorldMapCamera.MaxRadiusTiles);
                return true;
            case "map_legend":
                hud.Input.OpenWorldMapModal();
                hud.WorldMapWindow.Map.ShowLegend = true;
                return true;
            case "map_ruins":
                ShowMapWithRuins(hud, world);
                return true;
            case "map_own":
                hud.Input.OpenWorldMapModal();
                _ = TellOwnPlaces(world);
                return true;
            case "waystone_near":
                (int stoneX, int stoneY) = TellOwnPlaces(world);
                hud.WaystoneWindow.Show(world.WorldId, stoneX, stoneY);
                return true;
            case "map_panned":
                ShowPannedMap(hud);
                return true;
            case "forge":
                hud.State.Windows.CloseAll();
                hud.State.Windows.Open(hud.ForgeWindow);
                return true;
            case "gems":
                hud.State.Windows.CloseAll();
                hud.State.Windows.Open(hud.ForgeWindow);
                hud.ForgeWindow.SocketMode = true;
                return true;
            case "combine":
                hud.State.Windows.CloseAll();
                hud.State.Windows.Open(hud.ForgeWindow);
                hud.ForgeWindow.Widget.Tab = ForgeTab.Combine;
                return true;
            case "skill_master":
                hud.State.Windows.CloseAll();
                hud.State.Windows.Open(hud.SkillMasterWindow);
                return true;
            default:
                return CaptureCompletenessSamples.TryOpen(hud, world, modal);
        }
    }

    // One mark of each ruin round the player, with the card that names them; the marks are the tool's own, since no spot
    // of the world has all four within one view.
    private static void ShowMapWithRuins(HudOverlay hud, IWorldReadModel world)
    {
        ExploredChunks explored = hud.Map.Exploration.Map.Chunks;
        int x = (int)MathF.Floor(world.LocalPlayerInterpolatedPosition.X / world.ChunkWorld.TileSize);
        int y = (int)MathF.Floor(world.LocalPlayerInterpolatedPosition.Y / world.ChunkWorld.TileSize);
        _ = explored.Mark(x - 14, y - 7, MapLandmarkKind.LeftHome);
        _ = explored.Mark(x + 13, y - 8, MapLandmarkKind.MinersCamp);
        _ = explored.Mark(x - 12, y + 8, MapLandmarkKind.RootTemple);
        _ = explored.Mark(x + 14, y + 7, MapLandmarkKind.GreatTemple);
        hud.Input.OpenWorldMapModal();
        hud.WorldMapWindow.Map.ShowLegend = true;
    }

    private static readonly int[] s_boardGolds = [40, 90, 180, 400, 900, 2000, 4000, 9000];

    // Eight contracts with the third ready to hand in, read at the player's own tile so that the board stays open.
    private static void Board(HudOverlay hud, IWorldReadModel world)
    {
        if (world is not IWorldSession { Bounties: BountySession bounties } session)
        {
            return;
        }

        float tile = session.ChunkWorld.TileSize;
        hud.BountyBoardWindow.Show((int)(session.LocalPlayerInterpolatedPosition.X / tile), (int)(session.LocalPlayerInterpolatedPosition.Y / tile));
        using BountyBoardReply status = new()
        {
            DayNumber = 12,
            Contracts =
            [
                .. s_boardGolds.Select((gold, i) => new BountyContractWire
                {
                    SlotIndex = (byte)i,
                    ObjectiveKind = (BountyObjectiveKind)1,
                    State = i == 2 ? BountySlotState.Completed : default,
                    TargetId = i == 2 ? FirstMonster(world) : (ushort)0,
                    RequiredCount = (ushort)(i == 2 ? 8 : 0),
                    CurrentCount = (ushort)(i == 2 ? 8 : 0),
                    RewardGold = gold,
                }),
            ],
            DailyTurnsUsed = 3,
            MaxDailyTurns = 10,
        };
        bounties.OnStatus(status);
    }

    // The board of the inn the player stands at; with none in reach the window stays shut.
    private static void OpenInnBoard(HudOverlay hud, IWorldReadModel world)
    {
        if (world is not IWorldSession session)
        {
            return;
        }

        float tile = session.ChunkWorld.TileSize;
        int x = (int)(session.LocalPlayerInterpolatedPosition.X / tile);
        int y = (int)(session.LocalPlayerInterpolatedPosition.Y / tile);
        for (int dy = -3; dy <= 3; dy++)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                if (session.ChunkWorld.Buildings.TryGetStructure(x + dx, y + dy, out StructureTile piece) && piece.Type == StructureKind.InnBoard)
                {
                    hud.InnBoardWindow.Open(x + dx, y + dy);
                    return;
                }
            }
        }
    }

    private static ushort FirstMonster(IWorldReadModel world)
    {
        for (ushort id = 1; id < ushort.MaxValue; id++)
        {
            if (world.ResolveMonsterNameKey(id) is not null)
            {
                return id;
            }
        }

        return 0;
    }

    // The stone the player is said to stand at, and more destinations than one page holds.
    private static void ShowWaystones(HudOverlay hud, IWorldReadModel world)
    {
        const int tile = 12;
        hud.WaystoneWindow.Show("overworld", tile, tile);
        if (world is not MultiplayerSession session)
        {
            return;
        }

        using ListWaystonesReply list = new()
        {
            Status = OpStatus.Ok,
            TileX = tile,
            TileY = tile,
            Destinations =
            [
                Stone(1UL, "Cầu Đá", WaystoneDestinationKind.HomeBed, "overworld", 40, -20),
                Stone(2UL, "North Gate", WaystoneDestinationKind.Waystone, "overworld", tile, tile),
                Stone(3UL, string.Empty, WaystoneDestinationKind.Skyhaven, "skyhaven", 0, 0),
                Stone(4UL, "Mỏ sắt phía đông", WaystoneDestinationKind.Waystone, "overworld", 310, 45),
                Stone(5UL, "Harbour", WaystoneDestinationKind.Waystone, "overworld", -150, 210),
                Stone(6UL, "Snow Pass", WaystoneDestinationKind.Waystone, "overworld", 60, -480),
                Stone(7UL, "Old Mill", WaystoneDestinationKind.Waystone, "overworld", 25, 30),
                Stone(8UL, string.Empty, WaystoneDestinationKind.Waystone, "overworld", 90, 90),
                Stone(9UL, "Deep Shaft", WaystoneDestinationKind.Waystone, "caverns", 3, 5),
                Stone(10UL, "Camp", WaystoneDestinationKind.Waystone, "overworld", -40, 12),
            ],
        };
        session.Feature<TravelSession>().OnListWaystonesReply(list);
    }

    private static WaystoneWire Stone(ulong id, string name, WaystoneDestinationKind kind, string worldId, int tileX, int tileY) =>
        new() { Id = id, Name = name, Kind = kind, WorldId = worldId, TileX = tileX, TileY = tileY, Biome = (byte)BiomeKind.LushPlains };

    // What a stone tells once used: two waystones and the bed, standing where the list says. Returns the used stone's tile.
    private static (int X, int Y) TellOwnPlaces(IWorldReadModel world)
    {
        if (world is not MultiplayerSession session)
        {
            return default;
        }

        float tile = MathF.Max(1f, world.ChunkWorld.TileSize);
        Vector2 at = world.LocalPlayerInterpolatedPosition / tile;
        (int X, int Y)[] places = [((int)at.X - 46, (int)at.Y - 24), ((int)at.X + 52, (int)at.Y + 30), ((int)at.X + 30, (int)at.Y - 34)];
        StructureKind[] kinds = [StructureKind.Waystone, StructureKind.Waystone, StructureKind.WoodBed];
        for (int i = 0; i < places.Length; i++)
        {
            StructureTile structure = StructureTile.Empty with { Type = kinds[i], Category = StructureCategory.Furniture };
            world.ChunkWorld.Buildings.PlaceStructure(places[i].X, places[i].Y, in structure);
        }

        using ListWaystonesReply list = new()
        {
            Status = OpStatus.Ok,
            TileX = places[0].X,
            TileY = places[0].Y,
            Destinations =
            [
                Stone(1UL, "Cầu Đá", WaystoneDestinationKind.Waystone, world.WorldId, places[0].X, places[0].Y),
                Stone(2UL, "Old Mill", WaystoneDestinationKind.Waystone, world.WorldId, places[1].X, places[1].Y),
                Stone(3UL, string.Empty, WaystoneDestinationKind.HomeBed, world.WorldId, places[2].X, places[2].Y),
            ],
        };
        session.Feature<TravelSession>().OnListWaystonesReply(list);
        return places[0];
    }

    // The map dragged away from the player, so that they stand outside the plot.
    private static void ShowPannedMap(HudOverlay hud)
    {
        hud.Input.OpenWorldMapModal();
        WorldMapUiState map = hud.WorldMapWindow.Map;
        map.Camera.Place(map.Camera.Centre + new Vector2(150f, 60f));
    }

    // The map with a few pins, one of them chosen, so the side panel shows.
    private static void ShowMapWithPins(HudOverlay hud, IWorldReadModel world)
    {
        hud.Input.OpenWorldMapModal();
        float tile = MathF.Max(1f, world.ChunkWorld.TileSize);
        Vector2 at = world.LocalPlayerInterpolatedPosition / tile;
        ExploredMap map = hud.Map.Exploration.Map;
        map.Way.RecordDeath(new Vector2((at.X - 14f) * tile, (at.Y + 10f) * tile), tile);
        _ = map.Pins.Add(at.X + 18f, at.Y - 12f, MapPinIconKind.Home, "Trại chính");
        _ = map.Pins.Add(at.X - 22f, at.Y - 16f, MapPinIconKind.Treasure, "Old chest by the river bend");
        MapPinEntry? chosen = map.Pins.Add(at.X + 20f, at.Y + 18f, MapPinIconKind.Danger, "Hang sói");
        hud.WorldMapWindow.Map.SelectPin(chosen);
    }

    // A level 2 guild's vault with a few stacks and a few lines of its log.
    private static GuildVaultContents Vault(ItemCatalog catalog)
    {
        ItemSlot[] slots = new ItemSlot[VaultSize];
        slots[0] = new ItemSlot(catalog.ResolveId("iron_sword"), 1, Durability: 90f, UpgradeLevel: 4);
        slots[1] = new ItemSlot(catalog.ResolveId("iron_ingot"), 42);
        slots[2] = new ItemSlot(catalog.ResolveId("crystal_crown"), 1, Durability: 400f, UpgradeLevel: 10);
        slots[9] = new ItemSlot(catalog.ResolveId("bread"), 18);
        slots[10] = new ItemSlot(catalog.ResolveId("leather_tunic"), 1, Durability: 30f);
        return new GuildVaultContents(
            Level: 2,
            SlotCount: 36,
            Donated: 1840L,
            LevelGold: 1000L,
            NextLevelGold: 5000L,
            WithdrawalsLeft: 3,
            slots,
            [
                new GuildVaultLine("Lan", GuildVaultLogKind.Deposit, catalog.ResolveId("iron_ingot"), 42L, 1_780_000_000L),
                new GuildVaultLine("Minh", GuildVaultLogKind.Withdraw, catalog.ResolveId("bread"), 2L, 1_780_000_600L),
                new GuildVaultLine("Quỳnh", GuildVaultLogKind.Donate, 0U, 250L, 1_780_001_200L),
            ]);
    }
}
