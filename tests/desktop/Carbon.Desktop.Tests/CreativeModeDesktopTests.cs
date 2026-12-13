// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Settings;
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
        UiSettings uiSettings = new();
        LocalCheatsConfirmDialog confirmDialog = new();
        const float ox = 100f;
        const float oy = 80f;
        Carbon.Graphics.Batching.Common.RectangleF gameModeRect = SettingsModalLayout.GetLocalGameModeButtonRect(ox, oy);
        Vector2 clickPos = new(gameModeRect.X + 4f, gameModeRect.Y + 4f);

        SettingsModalContext lockedCtx = new(IsSingleplayer: true, LocalCheatsEnabled: false, LocalCheatsUsed: false, ActiveGameMode: GameMode.Survival);
        SettingsModalAction lockedAction = SettingsOptionsPage.HandleClick(clickPos, uiSettings, ox, oy, lockedCtx, confirmDialog);
        lockedAction.Should().Be(SettingsModalAction.LockedGameModeAttempt);

        SettingsModalContext unlockedCtx = new(IsSingleplayer: true, LocalCheatsEnabled: true, LocalCheatsUsed: true, ActiveGameMode: GameMode.Survival);
        SettingsModalAction unlockedAction = SettingsOptionsPage.HandleClick(clickPos, uiSettings, ox, oy, unlockedCtx, confirmDialog);
        unlockedAction.Should().Be(SettingsModalAction.ToggleLocalGameMode);
    }

    [Fact]
    public void PlayerModalTabs_ComputesResponsiveDualPaneInventoryLayout()
    {
        // Standard 1280x720 desktop viewport: full 994x504 unscaled dual-pane layout.
        PlayerModalLayout full = PlayerModalTabs.ComputeInventoryLayout(1280, 720, showCreativeCatalog: true);
        full.Scale.Should().Be(1.0f);
        full.PanelW.Should().Be(998f);
        full.PanelH.Should().Be(504f);

        // Narrow 800x600 viewport (< 1026px): auto-scales down cleanly to fit viewport width.
        PlayerModalLayout narrow = PlayerModalTabs.ComputeInventoryLayout(800, 600, showCreativeCatalog: true);
        narrow.Scale.Should().BeLessThan(1.0f);
        narrow.PanelW.Should().BeLessThanOrEqualTo(800f - 24f);

        // Collapsed creative catalog falls back to the single-pane inventory width.
        PlayerModalLayout collapsed = PlayerModalTabs.ComputeInventoryLayout(1280, 720, showCreativeCatalog: false);
        collapsed.PanelW.Should().BeLessThan(full.PanelW);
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

        sim.GetInterpolatedJumpHeight(player, 0.0f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.GetInterpolatedJumpHeight(player, 0.25f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.GetInterpolatedJumpHeight(player, 0.5f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.GetInterpolatedJumpHeight(player, 0.75f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);
        sim.GetInterpolatedJumpHeight(player, 1.0f).Should().BeApproximately(CreativeColliders.FlightVisualHeight, 0.001f);

        // Normal landing settle tick (PreviousVisualHeight -> 0) still interpolates linearly down to 0.
        sim.Entities.SetComponent(player, new JumpComponent
        {
            PreviousVisualHeight = 10f,
            VisualHeight = 0f,
        });
        sim.GetInterpolatedJumpHeight(player, 0.5f).Should().BeApproximately(5f, 0.001f);
        sim.GetInterpolatedJumpHeight(player, 1.0f).Should().BeApproximately(0f, 0.001f);
    }
}
