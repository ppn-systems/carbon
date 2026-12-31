// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu.ModPacks;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Opens the HUD window named by <c>CARBON_CAPTURE_MODAL</c> before a headless capture (ADR-023 D8):
/// <c>settings</c>, <c>options</c>, <c>controls</c>, <c>inventory</c>, <c>character</c>, <c>skills</c>, <c>crafting</c>, <c>map</c> (the World Map), <c>build</c> (the Architect build palette), <c>pets</c>, <c>quests</c> (the quest book) or
/// <c>elder</c> (the quest book opened by talking to the Elder), <c>creative</c>, and the windows of
/// <see cref="CaptureWindowSamples"/>.
/// </summary>
internal static class CaptureModalOpener
{
    private const ushort ElderArchetypeId = 215;

    /// <summary>Opens <paramref name="modal"/> on <paramref name="hud"/>; unknown names open the Settings window.</summary>
    /// <param name="hud">The HUD renderer.</param>
    /// <param name="world">The world read model (player-window tabs check class skills).</param>
    /// <param name="modal">The knob value.</param>
    /// <param name="words">The tool's own words.</param>
    /// <param name="modsDirectory">The scenario\'s mods folder, for the <c>mods</c> window.</param>
    public static void Open(HudOverlayRenderer hud, IWorldReadModel world, string modal, ToolWords words, string? modsDirectory)
    {
        ArgumentNullException.ThrowIfNull(hud);
        ArgumentNullException.ThrowIfNull(world);
        if (string.Equals(modal, "map", StringComparison.Ordinal))
        {
            hud.Input.OpenWorldMapModal(world);
            return;
        }

        if (string.Equals(modal, "pets", StringComparison.Ordinal))
        {
            hud.Input.OpenPetModal(world);
            return;
        }

        if (string.Equals(modal, "quests", StringComparison.Ordinal))
        {
            hud.QuestWindow.Open(0UL);
            return;
        }

        if (string.Equals(modal, "elder", StringComparison.Ordinal))
        {
            // Without the Elder in view the book stays shut, so the scenario fails.
            ulong elder = FindElder(world);
            if (elder != 0UL)
            {
                hud.QuestWindow.Open(elder);
            }

            return;
        }

        if (modal == "repair")
        {
            hud.RepairWindow.OpenBest(world);
            return;
        }

        if (modal is "craft_bench" or "craft_cook" or "craft_brew")
        {
            hud.PlayerWindow.OpenCraftingAt(
                world, modal == "craft_bench" ? CraftingStation.Workbench : modal == "craft_cook" ? CraftingStation.Stove : CraftingStation.Alchemy);
            return;
        }

        if (CaptureWindowSamples.TryOpen(hud, world, modal))
        {
            return;
        }

        // The catalogue is the inventory of a player the server holds in creative mode, so the server is asked first; the
        // scenario's server names the account an owner.
        if (string.Equals(modal, "creative", StringComparison.Ordinal) && world is IGameplayController controller)
        {
            _ = controller.Chat.TrySendCommand("/gamemode creative");
        }

        PlayerModalTab? tab = modal switch
        {
            "inventory" or "creative" => PlayerModalTab.Inventory,
            "character" => PlayerModalTab.Character,
            "skills" => PlayerModalTab.Skills,
            "crafting" => PlayerModalTab.Crafting,
            _ => null,
        };

        if (modal is "build" or "build_station" or "build_furniture")
        {
            // The Architect build palette docked over the hotbar (ADR-046).
            hud.State.BuildPalette.IsOpen = true;
            if (modal != "build")
            {
                hud.State.BuildPalette.SelectCategory(modal == "build_station" ? StructureCategory.Station : StructureCategory.Furniture);
            }

            return;
        }

        if (tab is { } playerTab)
        {
            _ = hud.PlayerWindow.OpenOrToggle(world, playerTab);

            // A capture cannot type, so the recipe search is filled here; the widget then selects the first match.
            if (playerTab == PlayerModalTab.Crafting && words.CraftingSearch is { Length: > 0 } search)
            {
                hud.CraftingTab.Search.SetText(search);
            }

            // The same by item code, so one scenario shows the same recipe in every language.
            if (playerTab == PlayerModalTab.Crafting &&
                words.CraftingItem is { Length: > 0 } code &&
                world.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? item))
            {
                hud.CraftingTab.Search.SetText(world.Items.GetDisplayName(item.Id));
            }

            return;
        }

        // The pause menu reads the packs when Esc opens it, which a capture does not press.
        if (string.Equals(modal, "mods", StringComparison.Ordinal) && modsDirectory is { Length: > 0 } mods)
        {
            CaptureListSamples.Packs(mods);
            hud.SettingsWindow.Widget.Mods.Choice.Load(ModChoiceStore.Scan(mods, serverMods: [], isConnected: true));
        }

        hud.OpenSettings(
            string.Equals(modal, "controls", StringComparison.Ordinal) ? SettingsPage.Controls
            : string.Equals(modal, "audio", StringComparison.Ordinal) ? SettingsPage.Audio
            : string.Equals(modal, "options", StringComparison.Ordinal) ? SettingsPage.Options
            : string.Equals(modal, "mods", StringComparison.Ordinal) ? SettingsPage.Mods
            : SettingsPage.Menu);
    }

    private static ulong FindElder(IWorldReadModel world)
    {
        foreach (RemoteEntityView entity in world.RemoteEntities)
        {
            if (entity.Kind == EntityKind.Npc && entity.ArchetypeId == ElderArchetypeId)
            {
                return entity.NetworkId;
            }
        }

        return 0UL;
    }
}
