// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Networking.Activities;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The challenge tower with sample contents where the server would send them: the keeper's window for a climber at a given
/// floor, and the arena's display in a fight, in its last seconds, in a rest and with a chest just opened. The heights
/// follow <c>tower.json</c> up to the height from floor 71.
/// </summary>
internal static class CaptureTowerSample
{
    /// <summary>Tells the window that <paramref name="highest"/> floors are passed; from floor 50 on, things wait too.</summary>
    public static void Window(IWorldReadModel world, ushort highest)
    {
        if (world is not MultiplayerSession session)
        {
            return;
        }

        ItemCatalog catalog = world.Items.Rules.ItemCatalog;
        TowerHeightWire[] heights =
        [
            Height(catalog, 1, 2, 12, 1, 1),
            Height(catalog, 11, 16, 36, 2, 1),
            Height(catalog, 31, 18, 36, 3, 2),
            Height(catalog, 71, 20, 36, 4, 3),
        ];
        bool waits = highest >= 50;
        using TowerChangedEvent status = new()
        {
            IsReply = true,
            LimitSeconds = 180,
            HighestFloor = highest,
            Heights = heights,
            Gold = waits ? 340 : 0,
            Items = waits
                ? [Stack(catalog, "tower_bag_3", 2), Stack(catalog, "gem_bag_2", 1)]
                : [],
        };
        session.Feature<TowerSession>().OnStatus(status);
    }

    /// <summary>Shows the arena's display in the state <paramref name="modal"/> names.</summary>
    public static void Run(IWorldReadModel world, string modal)
    {
        if (world is not MultiplayerSession session)
        {
            return;
        }

        TowerSession tower = session.Feature<TowerSession>();
        bool rest = modal is "tower_rest" or "tower_chest";
        using TowerChangedEvent status = new()
        {
            Phase = rest ? TowerPhase.Break : TowerPhase.Fighting,
            Floor = rest ? (ushort)30 : (ushort)31,
            MonstersLeft = rest ? (byte)0 : (byte)3,
            SecondsLeft = rest ? (ushort)7 : modal == "tower_last" ? (ushort)17 : (ushort)142,
            LimitSeconds = rest ? (ushort)10 : (ushort)180,
        };
        tower.OnStatus(status);
        if (!string.Equals(modal, "tower_chest", StringComparison.Ordinal))
        {
            return;
        }

        ItemCatalog catalog = world.Items.Rules.ItemCatalog;
        using TowerChangedEvent pay = new()
        {
            PaidFloor = 30,
            Gold = 36,
            Items = [Stack(catalog, "tower_bag_2", 1), Stack(catalog, "gem_bag_1", 1)],
        };
        tower.OnStatus(pay);
    }

    private static TowerHeightWire Height(ItemCatalog catalog, ushort from, int gold, int chestGold, int bag, int gemBag) =>
        new()
        {
            FromFloor = from,
            Gold = gold,
            ChestGold = chestGold,
            Bag = (ushort)catalog.ResolveId($"tower_bag_{bag}"),
            GemBag = (ushort)catalog.ResolveId($"gem_bag_{gemBag}"),
        };

    private static TowerStackWire Stack(ItemCatalog catalog, string code, int count) =>
        new() { ItemId = (ushort)catalog.ResolveId(code), Count = (ushort)count };
}
