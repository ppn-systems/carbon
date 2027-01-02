// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Carbon.Maps.Biomes;
using Carbon.Combat.Statuses.Config;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Economy.Trading;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Codex.Places;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Networking.Economy;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Codex.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Traders;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The fullest contents a window has to tell (prompt 240): <c>codex_boss</c> is a boss with twelve drops,
/// <c>codex_new</c> and <c>codex_atlas</c> the walls of a new hero and of a land, <c>codex_balloon</c>, <c>codex_mine</c>, <c>codex_outpost</c>,
/// <c>codex_unseen</c>, <c>codex_longest</c>, <c>codex_shaft</c>,
/// <c>codex_underworld</c> and <c>codex_ascent</c> pages of the places, <c>codex_glowcap</c>, <c>codex_shore</c>,
/// <c>codex_crystal</c> and <c>codex_fire</c> pages of the lands below, <c>codex_deep_atlas</c> the atlas on a land below, <c>codex_poisoned</c>, <c>codex_blessing</c> and <c>codex_hungry</c> of the effects, <c>codex_recipe</c> an item of ten materials, <c>scroll_shop</c> a merchant that takes Diamonds with a cart the player
/// cannot pay, and <c>sealed_chest</c> what a crypt chest says while its warden lives.
/// </summary>
internal static class CaptureCompletenessSamples
{
    private const ushort CrimsonOverlord = 115;

    private static readonly string[] s_overlordDrops =
    [
        "overlord_bloodblade", "overlord_horn", "demon_ember", "rough_gem", "demon_horn", "small_health_potion", "forge_ward_scroll",
        "scroll_shadow_dash", "scroll_flame_burst", "enchant_scroll_greater", "enchant_scroll_ancient", "marrow_cleansing_elixir",
    ];

    private static readonly string[] s_scrolls =
    [
        "scroll_whirlwind", "scroll_arcane_nova", "scroll_vital_surge", "scroll_venom_volley", "scroll_iron_aegis", "scroll_shadow_dash",
        "scroll_earthshatter", "scroll_flame_burst",
    ];

    /// <summary>Opens the sample <paramref name="modal"/> names; <see langword="false"/> when it is none of these.</summary>
    public static bool TryOpen(HudOverlay hud, IWorldReadModel world, string modal)
    {
        switch (modal)
        {
            case "codex_boss":
                hud.Input.OpenCodexModal();
                Hunt(world);
                hud.CodexWindow.State.ShowMonster(CrimsonOverlord);
                return true;
            case "codex_new":
                // A hero who has hunted nothing: every creature is a shape.
                hud.Input.OpenCodexModal();
                return true;
            case "codex_atlas":
                hud.Input.OpenCodexModal();
                CaptureCodexSample.Fill(world, hud.CodexWindow.State);
                hud.CodexWindow.State.ActiveTab = CodexModalTab.Biomes;
                return true;
            case "codex_balloon":
                OpenPlace(hud, world, "balloon");
                return true;
            case "codex_mine":
                OpenPlace(hud, world, "frost_mine");
                return true;
            case "codex_outpost":
                OpenPlace(hud, world, "gnoll_camp");
                return true;
            case "codex_deep_atlas":
                hud.Input.OpenCodexModal();
                CaptureCodexSample.Fill(world, hud.CodexWindow.State, 0x000F_FFFFU);
                hud.CodexWindow.State.ActiveTab = CodexModalTab.Biomes;
                hud.CodexWindow.State.SelectedBiomeIndex = (int)BiomeKind.SeaOfFire;
                return true;
            case "codex_glowcap":
                OpenDeepLand(hud, world, BiomeKind.GlowcapForest);
                return true;
            case "codex_shore":
                OpenDeepLand(hud, world, BiomeKind.SunlessShore);
                return true;
            case "codex_crystal":
                OpenDeepLand(hud, world, BiomeKind.CrystalForest);
                return true;
            case "codex_fire":
                OpenDeepLand(hud, world, BiomeKind.SeaOfFire);
                return true;
            case "codex_shaft":
                OpenPlace(hud, world, "deep_shaft");
                return true;
            case "codex_underworld":
                OpenPlace(hud, world, "underworld");
                return true;
            case "codex_ascent":
                OpenPlace(hud, world, "deep_ascent");
                return true;
            case "codex_unseen":
                OpenPlace(hud, world, "lighthouse");
                return true;
            case "codex_longest":
                OpenPlace(hud, world, Longest());
                return true;
            case "codex_poisoned":
                OpenEffect(hud, world, "poisoned");
                return true;
            case "codex_blessing":
                OpenEffect(hud, world, "shrine_vigor");
                return true;
            case "codex_hungry":
                OpenEffect(hud, world, "hungry");
                return true;
            case "codex_recipe":
                hud.Input.OpenCodexModal();
                hud.CodexWindow.State.ActiveTab = CodexModalTab.Compendium;
                Hunt(world);
                hud.CodexWindow.State.SelectedCompendiumItemId = (ushort)world.Items.Rules.ItemCatalog.ResolveId("wildhide_hood");
                return true;
            case "scroll_shop":
                OpenScrollShop(world);
                return true;
            case "sealed_chest":
                hud.Toasts.Push(GameText.Get("chest.locked_by_boss"));
                return true;
            default:
                return false;
        }
    }

    // The biomes tab on one land of the underworld, every land discovered.
    private static void OpenDeepLand(HudOverlay hud, IWorldReadModel world, BiomeKind land)
    {
        hud.Input.OpenCodexModal();
        if (world is MultiplayerSession session)
        {
            using CodexChangedEvent status = new() { DiscoveredBiomeMask = (1U << BiomeLand.Count) - 1U };
            CaptureCodexSample.CodexOf(session).OnStatus(status);
        }

        hud.CodexWindow.State.ActiveTab = CodexModalTab.Biomes;
        hud.CodexWindow.State.SelectedBiomeIndex = (int)land;
    }

    // The places tab on one place, with a village, a balloon and both deep ways already on the explored map.
    private static void OpenPlace(HudOverlay hud, IWorldReadModel world, string id)
    {
        hud.Input.OpenCodexModal();
        CaptureCodexSample.Fill(world, hud.CodexWindow.State);
        ExploredChunks explored = hud.Map.Exploration.Map.Chunks;
        _ = explored.Mark(3, 3, MapLandmarkKind.RiverVillage);
        _ = explored.Mark(40, 3, MapLandmarkKind.Balloon);
        _ = explored.Mark(3, 40, MapLandmarkKind.DeepShaft);
        _ = explored.Mark(40, 40, MapLandmarkKind.DeepAscent);
        hud.CodexWindow.State.ActiveTab = CodexModalTab.Places;
        hud.CodexWindow.State.SelectedPlaceIndex = Array.FindIndex(CodexPlaces.All, place => place.Id == id);
    }

    // The effects tab on one effect, its wall scrolled to it, with the items and monsters found.
    private static void OpenEffect(HudOverlay hud, IWorldReadModel world, string key)
    {
        hud.Input.OpenCodexModal();
        CaptureCodexSample.Fill(world, hud.CodexWindow.State);
        Hunt(world);
        hud.CodexWindow.State.ActiveTab = CodexModalTab.Effects;
        hud.CodexWindow.State.SelectedEffectId = world.StatusEffectDefinitions.TryGetByKey(key, out StatusEffectDefinition effect) ? effect.Id : (ushort)0;
    }

    // The place with the most letters to its words in the language shown.
    private static string Longest()
    {
        string[] parts = ["about", "where", "do", "get", "beware"];
        return CodexPlaces.All.MaxBy(place => parts.Sum(part => GameText.Format(place.Key + "." + part, place.Numbers).Length))!.Id;
    }

    // The overlord hunted often with all it can drop seen, and every item of the catalogue found.
    private static void Hunt(IWorldReadModel world)
    {
        if (world is not MultiplayerSession session)
        {
            return;
        }

        ItemCatalog catalog = world.Items.Rules.ItemCatalog;
        ReadOnlySpan<ItemCatalogEntry> all = catalog.All;
        List<ushort> found = [];
        for (int i = 0; i < all.Length; i++)
        {
            found.Add((ushort)all[i].Id);
        }

        List<ushort> owners = [];
        List<ushort> drops = [];
        foreach (string code in s_overlordDrops)
        {
            owners.Add(CrimsonOverlord);
            drops.Add((ushort)catalog.ResolveId(code));
        }

        using CodexChangedEvent status = new()
        {
            DiscoveredBiomeMask = ushort.MaxValue,
            Kills = [new CodexKillWire { ArchetypeId = CrimsonOverlord, Kills = 200U }],
            DiscoveredItemIds = [.. found],
            Drops = [.. owners.Zip(drops, static (owner, item) => new CodexDropWire { ArchetypeId = owner, ItemId = item })],
        };
        CaptureCodexSample.CodexOf(session).OnStatus(status);
    }

    // The shop of the person in view, as the scroll merchant would push it. Nothing is asked of the server.
    private static void OpenScrollShop(IWorldReadModel world)
    {
        if (world is not MultiplayerSession { Trading: TraderSession trading })
        {
            return;
        }

        ulong keeper = 0UL;
        float best = float.MaxValue;
        foreach (RemoteEntityView entity in world.RemoteEntities)
        {
            float distance = System.Numerics.Vector2.DistanceSquared(entity.Position, world.LocalPlayerInterpolatedPosition);
            if (entity.Kind == EntityKind.Npc && distance < best)
            {
                best = distance;
                keeper = entity.NetworkId;
            }
        }

        if (keeper == 0UL)
        {
            return;
        }

        ItemCatalog catalog = world.Items.Rules.ItemCatalog;
        ushort[] items = Array.ConvertAll(s_scrolls, code => (ushort)catalog.ResolveId(code));
        int[] prices = [12, 25, 18, 20, 30, 15, 40, 22];
        ushort[] units = [5, 8, 3, 12, 6, 9, 4, 7];
        TraderOfferWire[] offers =
        [
            .. items.Select((item, i) => new TraderOfferWire { ItemId = item, UnitPrice = prices[i], Remaining = units[i] }),
        ];
        ActiveTraderOf(trading) = new TraderView(keeper, TraderKind.ScrollMerchant, 1L, DateTimeOffset.UtcNow.AddMinutes(25), offers, [], false, true);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_activeTrader")]
    private static extern ref TraderView? ActiveTraderOf(TraderSession session);
}
