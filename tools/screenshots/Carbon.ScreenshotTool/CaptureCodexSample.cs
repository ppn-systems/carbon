// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Codex;
using Carbon.App.Networking.Activities;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Codex.S2C;
using Carbon.Creatures.Definitions;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool;

/// <summary>A codex part way through: some monsters hunted, some items found, and a crafted weapon chosen.</summary>
internal static class CaptureCodexSample
{
    public static void Fill(IWorldReadModel world, CodexModalState state, uint biomes = 0b0000_0000_0110_1111U)
    {
        if (world is not MultiplayerSession session)
        {
            return;
        }

        ReadOnlySpan<MonsterDefinition> monsters = world.Monsters.Current.Definitions;
        uint[] kills = [30U, 6U, 2U, 0U, 12U, 1U, 0U];
        List<ushort> species = [];
        List<uint> counted = [];
        List<ushort> owners = [];
        List<ushort> drops = [];
        for (int i = 0; i < monsters.Length; i++)
        {
            uint count = kills[i % kills.Length];
            if (count == 0U)
            {
                continue;
            }

            species.Add(monsters[i].ArchetypeId);
            counted.Add(count);
            foreach (string code in (string[])["iron_ore", "stone", "wood", "iron_sword"])
            {
                if (world.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? drop) && drop is not null)
                {
                    owners.Add(monsters[i].ArchetypeId);
                    drops.Add((ushort)drop.Id);
                }
            }
        }

        ReadOnlySpan<ItemCatalogEntry> catalog = world.Items.Rules.ItemCatalog.All;
        List<ushort> found = [];
        for (int i = 0; i < catalog.Length; i++)
        {
            // Two of three, so the grid shows both kinds of cell.
            if (i % 3 != 2)
            {
                found.Add((ushort)catalog[i].Id);
            }
        }

        ushort sword = (ushort)world.Items.Rules.ItemCatalog.ResolveId("iron_sword");
        found.Add(sword);
        using CodexChangedEvent status = new()
        {
            DiscoveredBiomeMask = biomes,
            Kills = [.. species.Zip(counted, static (id, kills) => new CodexKillWire { ArchetypeId = id, Kills = kills })],
            DiscoveredItemIds = [.. found],
            Drops = [.. owners.Zip(drops, static (owner, item) => new CodexDropWire { ArchetypeId = owner, ItemId = item })],
        };
        CodexOf(session).OnStatus(status);
        state.SelectedCompendiumItemId = sword;
    }

    /// <summary>Gets the session's codex, which a sample fills as the server would.</summary>
    internal static CodexSession CodexOf(MultiplayerSession session) => (CodexSession)session.Codex;
}
