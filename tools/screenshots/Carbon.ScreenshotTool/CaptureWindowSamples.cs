// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Opens the windows a player reaches only at a place or through a character, with sample contents where the server would
/// send them: <c>vault</c>, <c>vault_log</c>, <c>wheel</c>, <c>codex_compendium</c>, <c>codex_bestiary</c>, <c>bounty</c>,
/// <c>tower</c>, <c>waystone</c>, <c>map_pins</c>, <c>map_far</c>, <c>map_panned</c>, <c>map_legend</c>, <c>map_own</c>, <c>waystone_near</c>, <c>gems</c> and <c>skill_master</c>.
/// </summary>
internal static class CaptureWindowSamples
{
    private const int VaultSize = 54;

    /// <summary>Opens the window <paramref name="modal"/> names; <see langword="false"/> when it is none of these.</summary>
    public static bool TryOpen(HudOverlayRenderer hud, IWorldReadModel world, string modal)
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
            case "tower":
                hud.TowerWindow.Show(0UL);
                Tower(world);
                return true;
            case "waystone":
                ShowWaystones(hud, world);
                return true;
            case "map_pins":
                ShowMapWithPins(hud, world);
                return true;
            case "map_far":
                hud.Input.OpenWorldMapModal(world);
                hud.WorldMapWindow.Map.Camera.SetRadius(WorldMapCamera.MaxRadiusTiles);
                return true;
            case "map_legend":
                hud.Input.OpenWorldMapModal(world);
                hud.WorldMapWindow.Map.ShowLegend = true;
                return true;
            case "map_own":
                hud.Input.OpenWorldMapModal(world);
                _ = TellOwnPlaces(world);
                return true;
            case "waystone_near":
                (int stoneX, int stoneY) = TellOwnPlaces(world);
                hud.WaystoneWindow.Show(world.WorldId, stoneX, stoneY);
                return true;
            case "map_panned":
                ShowPannedMap(hud, world);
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
            case "skill_master":
                hud.State.Windows.CloseAll();
                hud.State.Windows.Open(hud.SkillMasterWindow);
                return true;
            default:
                return CaptureCompletenessSamples.TryOpen(hud, world, modal);
        }
    }

    // Eight contracts with the third ready to hand in, read at the player's own tile so that the board stays open.
    private static void Board(HudOverlayRenderer hud, IWorldReadModel world)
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
            SlotIndices = [0, 1, 2, 3, 4, 5, 6, 7],
            ObjectiveKinds = [1, 1, 1, 1, 1, 1, 1, 1],
            SlotStates = [0, 0, (byte)BountySlotState.Completed, 0, 0, 0, 0, 0],
            TargetIds = [0, 0, FirstMonster(world), 0, 0, 0, 0, 0],
            RequiredCounts = [0, 0, 8, 0, 0, 0, 0, 0],
            CurrentCounts = [0, 0, 8, 0, 0, 0, 0, 0],
            RewardGolds = [40, 90, 180, 400, 900, 2000, 4000, 9000],
            DailyTurnsUsed = 3,
            MaxDailyTurns = 10,
        };
        bounties.OnStatus(status);
    }

    // Twelve floors climbed with the first reward taken: a claimed, a claimable and three locked rows.
    private static void Tower(IWorldReadModel world)
    {
        if (world is not MultiplayerSession session)
        {
            return;
        }

        ItemCatalog catalog = world.Items.Rules.ItemCatalog;
        ushort bread = (ushort)catalog.ResolveId("bread");
        ushort ingot = (ushort)catalog.ResolveId("iron_ingot");
        using TowerChangedEvent status = new()
        {
            IsReply = true,
            HighestFloor = 12,
            ClaimedMask = 1,
            RewardGolds = [200, 500, 900, 1500, 2400],
            RewardItemIds = [bread, 0, ingot, bread, ingot, 0, ingot, bread, ingot, bread],
            RewardItemCounts = [5, 0, 4, 10, 8, 0, 12, 10, 20, 15],
        };
        session.Feature<TowerSession>().OnStatus(status);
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
    private static void ShowWaystones(HudOverlayRenderer hud, IWorldReadModel world)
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
            Ids = [1UL, 2UL, 3UL, 4UL, 5UL, 6UL, 7UL, 8UL, 9UL, 10UL],
            Names = ["Cầu Đá", "North Gate", string.Empty, "Mỏ sắt phía đông", "Harbour", "Snow Pass", "Old Mill", string.Empty, "Deep Shaft", "Camp"],
            Kinds =
            [
                (byte)WaystoneDestinationKind.HomeBed, (byte)WaystoneDestinationKind.Waystone, (byte)WaystoneDestinationKind.Skyhaven,
                (byte)WaystoneDestinationKind.Waystone, (byte)WaystoneDestinationKind.Waystone, (byte)WaystoneDestinationKind.Waystone,
                (byte)WaystoneDestinationKind.Waystone, (byte)WaystoneDestinationKind.Waystone, (byte)WaystoneDestinationKind.Waystone,
                (byte)WaystoneDestinationKind.Waystone,
            ],
            WorldIds = ["overworld", "overworld", "skyhaven", "overworld", "overworld", "overworld", "overworld", "overworld", "caverns", "overworld"],
            TileXs = [40, tile, 0, 310, -150, 60, 25, 90, 3, -40],
            TileYs = [-20, tile, 0, 45, 210, -480, 30, 90, 5, 12],
            Biomes =
            [
                (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains,
                (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains,
                (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains,
            ],
        };
        session.Feature<TravelSession>().OnListWaystonesReply(list);
    }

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
            Ids = [1UL, 2UL, 3UL],
            Names = ["Cầu Đá", "Old Mill", string.Empty],
            Kinds = [(byte)WaystoneDestinationKind.Waystone, (byte)WaystoneDestinationKind.Waystone, (byte)WaystoneDestinationKind.HomeBed],
            WorldIds = [world.WorldId, world.WorldId, world.WorldId],
            TileXs = [places[0].X, places[1].X, places[2].X],
            TileYs = [places[0].Y, places[1].Y, places[2].Y],
            Biomes = [(byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains, (byte)BiomeKind.LushPlains],
        };
        session.Feature<TravelSession>().OnListWaystonesReply(list);
        return places[0];
    }

    // The map dragged away from the player, so that they stand outside the plot.
    private static void ShowPannedMap(HudOverlayRenderer hud, IWorldReadModel world)
    {
        hud.Input.OpenWorldMapModal(world);
        WorldMapUiState map = hud.WorldMapWindow.Map;
        map.Camera.Place(map.Camera.Centre + new Vector2(150f, 60f));
    }

    // The map with a few pins, one of them chosen, so the side panel shows.
    private static void ShowMapWithPins(HudOverlayRenderer hud, IWorldReadModel world)
    {
        hud.Input.OpenWorldMapModal(world);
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
