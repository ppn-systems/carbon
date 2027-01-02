// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
    private static readonly string[] s_firstGems = ["ruby", "topaz", "garnet", "emerald"];
    private static readonly string[] s_secondGems = ["sapphire", "amethyst", "turquoise", "jade"];
    private static readonly string[] s_thirdGems = ["citrine", "aquamarine", "pearl", "onyx"];

    /// <summary>Tells the window that <paramref name="highest"/> floors are passed; from floor 50 on, things wait too.</summary>
    public static void Window(IWorldReadModel world, ushort highest)
    {
        if (world is not MultiplayerSession session)
        {
            return;
        }

        ItemCatalog catalog = world.Items.Rules.ItemCatalog;
        List<TowerItemWire> chest = [];
        TowerHeightWire[] heights =
        [
            Height(catalog, chest, 1, 2, 12, 1, s_firstGems, 1, [1], ["iron_ingot", "rough_gem", "lucky_spin_ticket"]),
            Height(catalog, chest, 11, 16, 36, 2, s_secondGems, 1, [1], ["enchant_scroll_minor", "steel_ingot", "rough_gem", "lucky_spin_ticket"]),
            Height(
                catalog, chest, 31, 18, 44, 2, s_thirdGems, 2, [1, 2],
                ["enchant_scroll_minor", "enchant_scroll_greater", "silverthorn_ingot", "rough_gem", "lucky_spin_ticket"]),
            Height(
                catalog, chest, 71, 20, 50, 3, s_firstGems, 3, [2],
                ["enchant_scroll_greater", "emberite_ingot", "rough_gem", "lucky_spin_ticket"]),
        ];
        bool waits = highest >= 50;
        using TowerChangedEvent status = new()
        {
            IsReply = true,
            LimitSeconds = 180,
            HighestFloor = highest,
            Heights = heights,
            ChestItems = [.. chest],
            Gold = waits ? 340 : 0,
            Items = waits
                ? [Stack(catalog, "silverthorn_ingot", 4), Stack(catalog, "rough_gem", 2), Stack(catalog, "ruby_2", 1)]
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
            Items = [Stack(catalog, "sapphire_1", 1), Stack(catalog, "steel_ingot", 2), Stack(catalog, "enchant_scroll_minor", 1)],
        };
        tower.OnStatus(pay);
    }

    // A height lists the gems a tenth floor holds for certain, then everything else its chests draw.
    private static TowerHeightWire Height(
        ItemCatalog catalog, List<TowerItemWire> chest, ushort from, int gold, int chestGold, byte picks,
        string[] kinds, int sureLevel, int[] drawnLevels, string[] others)
    {
        int first = chest.Count;
        foreach (string kind in kinds)
        {
            chest.Add(Stack(catalog, $"{kind}_{sureLevel}", 1));
        }

        foreach (string code in others)
        {
            chest.Add(Stack(catalog, code, 1));
        }

        foreach (int level in drawnLevels)
        {
            foreach (string kind in kinds)
            {
                chest.Add(Stack(catalog, $"{kind}_{level}", 1));
            }
        }

        return new TowerHeightWire
        {
            FromFloor = from,
            Gold = gold,
            ChestGold = chestGold,
            Picks = picks,
            Items = (byte)(chest.Count - first),
            SureGems = (byte)kinds.Length,
        };
    }

    private static TowerItemWire Stack(ItemCatalog catalog, string code, int count) =>
        new() { ItemId = (ushort)catalog.ResolveId(code), Count = (ushort)count };
}
