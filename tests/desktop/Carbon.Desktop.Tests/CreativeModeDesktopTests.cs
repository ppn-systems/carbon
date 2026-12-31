// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Items.Definitions;
using Carbon.Prediction.Reconciliation;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Desktop tests for Creative Mode (`ADR-078`): <see cref="FileLocalWorldStore"/> game mode persistence and cheat-lock,
/// In-Game Settings tile lock, responsive dual-pane catalog layout, and flight no-clip prediction parity.
/// </summary>
[Collection("GameText")]
public sealed class CreativeModeDesktopTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-creative-desktop-{Guid.NewGuid():N}");

    public CreativeModeDesktopTests() => _ = GameText.Initialize("en");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void FileLocalWorldStore_PersistsDefaultGameMode_AndEnforcesCheatLockOnUpdate()
    {
        FileLocalWorldStore store = new(_dir);

        LocalWorldEntry survival = store.Create("Survival World", 101UL, allowCheats: false, defaultGameMode: GameMode.Survival);
        survival.DefaultGameMode.Should().Be(GameMode.Survival);
        survival.AllowCheats.Should().BeFalse();

        // Attempting to change DefaultGameMode to Creative while allowCheats is false must stay Survival.
        LocalWorldEntry lockedUpdate = store.Update(survival.Id, "Survival World", allowCheats: false, defaultGameMode: GameMode.Creative);
        lockedUpdate.DefaultGameMode.Should().Be(GameMode.Survival);

        // Enabling allowCheats allows switching DefaultGameMode to Creative.
        LocalWorldEntry unlockedUpdate = store.Update(survival.Id, "Creative Unlocked", allowCheats: true, defaultGameMode: GameMode.Creative);
        unlockedUpdate.AllowCheats.Should().BeTrue();
        unlockedUpdate.DefaultGameMode.Should().Be(GameMode.Creative);

        // Re-reading from disk preserves DefaultGameMode.
        store.List()[0].DefaultGameMode.Should().Be(GameMode.Creative);
    }

    [Fact]
    public void SettingsOptionsPage_EnforcesCheatLock_OnGameModeTile()
    {
        SettingsDisplayPage page = new(new UiSettingsStore(), static () => 0d);
        const float ox = 100f;
        const float oy = 80f;
        Carbon.Graphics.Batching.Common.RectangleF gameModeRect = SettingsModalLayout.GetLocalGameModeButtonRect(ox, oy);
        Vector2 clickPos = new(gameModeRect.X + 4f, gameModeRect.Y + 4f);

        SettingsModalContext lockedCtx = new(IsOwnWorld: true, LocalCheatsEnabled: false, LocalCheatsUsed: false, ActiveGameMode: GameMode.Survival);
        page.Context = lockedCtx;
        SettingsModalAction lockedAction = page.Click(clickPos, ox, oy);
        lockedAction.Should().Be(SettingsModalAction.LockedGameModeAttempt);

        SettingsModalContext unlockedCtx = new(IsOwnWorld: true, LocalCheatsEnabled: true, LocalCheatsUsed: true, ActiveGameMode: GameMode.Survival);
        page.Context = unlockedCtx;
        SettingsModalAction unlockedAction = page.Click(clickPos, ox, oy);
        unlockedAction.Should().Be(SettingsModalAction.ToggleLocalGameMode);
    }

    [Fact]
    public void PlayerModalTabs_ComputesMinecraftTabbedCreativeInventoryLayout()
    {
        // Standard 1280x720 desktop viewport: centered 632x516 Creative window with 9x5 grid aligned over 1x9 hotbar.
        PlayerModalLayout full = InventoryModalLayout.Compute(1280, 720, showCreativeCatalog: true);
        full.Scale.Should().Be(1.0f);
        full.PanelW.Should().Be(632f);
        full.PanelH.Should().Be(516f);

        // Every column 0..8 of the 9x5 catalog grid must align pixel-for-pixel with Hotbar slots 0..8.
        for (int col = 0; col < 9; col++)
        {
            Carbon.Graphics.Batching.Common.RectangleF catSlot = CreativeCatalogLayout.GetGridSlotRect(in full, col);
            Carbon.Graphics.Batching.Common.RectangleF hotbarSlot = InventoryModalLayout.GetSlotRect(in full, col);
            catSlot.X.Should().Be(hotbarSlot.X);
            catSlot.Width.Should().Be(hotbarSlot.Width);
        }

        // Protruding top tabs must be included in ContainsCreativeModal hit-testing.
        Carbon.Graphics.Batching.Common.RectangleF tab0 = CreativeCatalogLayout.GetTabRect(in full, 0, active: false);
        CreativeCatalogLayout.ContainsCreativeModal(in full, new Vector2(tab0.X + 4f, tab0.Y + 4f), activeTab: 6).Should().BeTrue();

        // The window has one size: it fits a narrow 800x600 viewport, and Survival mode is 568 units wide.
        PlayerModalLayout narrow = InventoryModalLayout.Compute(800, 600, showCreativeCatalog: true);
        narrow.Scale.Should().BeLessThanOrEqualTo(1.0f);
        narrow.PanelW.Should().BeLessThanOrEqualTo(800f - 24f);

        PlayerModalLayout survival = InventoryModalLayout.Compute(1280, 720, showCreativeCatalog: false);
        survival.PanelW.Should().Be(568f);
    }

    [Fact]
    public void CreativeCatalogState_RoutesScrollsIntoSpecialTabRatherThanFood()
    {
        ItemCatalogEntry scrollEntry = new()
        {
            Id = 9001U,
            Code = "enchant_scroll_greater",
            Name = "Greater Enchant Scroll",
            Category = ItemCategory.Consumable,
        };
        ItemCatalogEntry foodEntry = new()
        {
            Id = 9002U,
            Code = "roasted_meat",
            Name = "Roasted Meat",
            Category = ItemCategory.Consumable,
        };

        CreativeCatalogState.MatchesCategory(scrollEntry, CreativeCatalogCategory.FoodAndAlchemy).Should().BeFalse();
        CreativeCatalogState.MatchesCategory(scrollEntry, CreativeCatalogCategory.TomesAndSpecial).Should().BeTrue();
        CreativeCatalogState.MatchesCategory(foodEntry, CreativeCatalogCategory.FoodAndAlchemy).Should().BeTrue();
        CreativeCatalogState.MatchesCategory(foodEntry, CreativeCatalogCategory.TomesAndSpecial).Should().BeFalse();
    }

    [Fact]
    public void CreativeFlightNoClip_ReplaysCleanlyInPredictionReconciler()
    {
        WorldSimulation sim = new(tickRate: 30);
        Entity player = sim.SpawnEntity(new Vector2(50f, 48f), radius: 8f);
        sim.Entities.GetCollider(player) = CreativeColliders.AsNoClip(sim.Entities.GetCollider(player));
        sim.Entities.SetVelocity(player, new Velocity2D(200f, 0f));

        PredictionReconciler reconciler = new();
        reconciler.RecordPredictedTick(new PredictedTickRecord(1, Vector2.UnitX, 200f, new Vector2(56.66f, 48f), new Vector2(200f, 0f), PreColliderMask: 0U));
        reconciler.RecordPredictedTick(new PredictedTickRecord(2, Vector2.UnitX, 200f, new Vector2(63.33f, 48f), new Vector2(200f, 0f), PreColliderMask: 0U));

        ReconciliationOutcome res = reconciler.Reconcile(1, new Vector2(60f, 48f), new Vector2(200f, 0f), sim, player);

        res.WasCorrected.Should().BeTrue();
        res.CorrectedPosition.X.Should().BeApproximately(60f + (200f / 30f), 0.05f);
        sim.Entities.GetCollider(player).Mask.Should().Be(0U);
    }

    [Fact]
    public void CreativeFlightHeight_RemainsSteadyAcrossInterpolationAlphas()
    {
        WorldSimulation sim = new(tickRate: 30);
        Entity player = sim.SpawnEntity(Vector2.Zero, radius: 8f);
        sim.Entities.SetComponent(player, new JumpComponent
        {
            PreviousVisualHeight = CreativeColliders.FlightVisualHeight,
            VisualHeight = CreativeColliders.FlightVisualHeight,
        });

        sim.History.GetInterpolatedJumpHeight(player, 0.0f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.History.GetInterpolatedJumpHeight(player, 0.25f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.History.GetInterpolatedJumpHeight(player, 0.5f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.History.GetInterpolatedJumpHeight(player, 0.75f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.History.GetInterpolatedJumpHeight(player, 1.0f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);

        // Normal landing settle tick (PreviousVisualHeight -> 0) still interpolates linearly down to 0.
        sim.Entities.SetComponent(player, new JumpComponent
        {
            PreviousVisualHeight = 10f,
            VisualHeight = 0f,
        });
        sim.History.GetInterpolatedJumpHeight(player, 0.5f).Should().BeApproximately(5f, 0.001f);
        sim.History.GetInterpolatedJumpHeight(player, 1.0f).Should().BeApproximately(0f, 0.001f);
    }
}
