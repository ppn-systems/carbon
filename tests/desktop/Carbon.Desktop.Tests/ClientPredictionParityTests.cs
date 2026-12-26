// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Physics.Obstacles;
using Carbon.Prediction.Reconciliation;
using Carbon.Progression.Config;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Audit DUP-4: client predicted move speed and mana regen derive from synced progression and status effects.</summary>
public sealed class ClientPredictionParityTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public async Task ComputePredictedMovementAndMana_UsesSyncedProgressionAndAllocations()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable sessionScope = session.ConfigureAwait(false);

        Forecast(session).FromStats(out float baselineMove, out float baselineMana);
        baselineMove.Should().Be(1f);
        baselineMana.Should().Be(0f, "before the server syncs progression there is no number to predict with");

        string json = await File.ReadAllTextAsync(RepositoryPaths.ConfigFile("progression.json")).ConfigureAwait(true);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        session.Feature<GameConfigSession>().Apply(new ConfigCatalog(1, [new ConfigCatalogEntry(ProgressionConfig.DocumentName, ConfigContentHash.Compute(bytes), 1, bytes)]));

        LocalPlayerState local = (LocalPlayerState)typeof(MultiplayerSession).GetField("_local", Private)!.GetValue(session)!;
        local.Growth.Progression.AddAttribute(PrimaryAttributeId.MaxHealth, 10);
        local.Growth.Progression.AddAttribute(PrimaryAttributeId.MaxMana, 10);

        Forecast(session).FromStats(out float scaledMove, out float scaledMana);
        scaledMove.Should().BeGreaterThanOrEqualTo(1f, "client move speed prediction matches server");
        scaledMana.Should().BeGreaterThan(6f, "client mana regen prediction matches server");
    }

    [Fact]
    public async Task GetLocalStatusMoveScale_AppliesSlowAndStunFromSyncedEffects()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable sessionScope = session.ConfigureAwait(false);

        string json = await File.ReadAllTextAsync(RepositoryPaths.ConfigFile("status_effects.json")).ConfigureAwait(true);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        session.Feature<GameConfigSession>().Apply(new ConfigCatalog(1, [new ConfigCatalogEntry(StatusEffectCatalog.DocumentName, ConfigContentHash.Compute(bytes), 1, bytes)]));

        StatusEffectCatalog catalog = StatusEffectLoader.FromJson(json);
        catalog.TryGetByKey("slowed", out StatusEffectDefinition slow).Should().BeTrue();
        catalog.TryGetByKey("stunned", out StatusEffectDefinition stun).Should().BeTrue();

        using (StatusEffectSync slowedPkt = new()
        {
            EffectIds = new ushort[] { slow.Id },
            Stacks = new byte[] { 1 },
            RemainingMs = new uint[] { 2000U },
            DurationMs = new uint[] { 2000U },
            Magnitudes = new float[] { slow.MoveSpeedMultiplier },
            SourceKinds = new byte[] { 0 },
            SourceIds = new ushort[] { 0 },
            Levels = new byte[] { 2 },
        })
        {
            session.Feature<StatusEffectSession>().OnStatusEffectSync(slowedPkt);
        }

        MoveScale(session).Should().BeApproximately(slow.MoveSpeedMultiplierAt(2), 1e-4f);

        using (StatusEffectSync stunnedPkt = new()
        {
            EffectIds = new ushort[] { stun.Id },
            Stacks = new byte[] { 1 },
            RemainingMs = new uint[] { 1000U },
            DurationMs = new uint[] { 1000U },
            Magnitudes = new float[] { 0f },
            SourceKinds = new byte[] { 0 },
            SourceIds = new ushort[] { 0 },
            Levels = new byte[] { 1 },
        })
        {
            session.Feature<StatusEffectSession>().OnStatusEffectSync(stunnedPkt);
        }

        MoveScale(session).Should().Be(0f, "stun stops client predicted movement just like the server");
    }

    [Fact]
    public async Task MultiplayerSession_UpdateAt60Hz_PreservesPendingJumpAcrossZeroTickFrames()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable sessionScope = session.ConfigureAwait(false);

        WorldSimulation sim = new(tickRate: 30);
        Entity player = sim.SpawnEntity(new System.Numerics.Vector2(57f, 48f), radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f));

        ReplicatedWorld world = (ReplicatedWorld)typeof(MultiplayerSession).GetField("_world", Private)!.GetValue(session)!;
        world.Simulation = sim;
        ((LocalAvatar)typeof(MultiplayerSession).GetField("_avatar", Private)!.GetValue(session)!).Entity = player;
        world.ChunkWorld = new Carbon.Maps.Streaming.ChunkWorld2D(
            new Carbon.Maps.Generators.ProceduralWorldGenerator(1337UL),
            tileSize: 32f);

        // Frame 1 (60 Hz = 16.67ms): accumulator hasn't reached 33.3ms (0 ticks), so jump must stay latched.
        session.Update(1.0 / 60.0, System.Numerics.Vector2.UnitX, sprint: false, jump: true);
        PredictionReconciler reconciler = Part<CorrectionReplay>(Movement(session), "_replay").Reconciler;
        reconciler.BufferedTickCount.Should().Be(0);
        TerrainMask.IsJumping(sim.Entities.GetCollider(player).Mask).Should().BeFalse();

        // Frame 2 (60 Hz = 16.67ms): tick executes -> latched jump starts, moves player, and records predicted jump tick.
        session.Update(1.0 / 60.0, System.Numerics.Vector2.UnitX, sprint: false, jump: false);
        reconciler.BufferedTickCount.Should().Be(1);
        TerrainMask.IsJumping(sim.Entities.GetCollider(player).Mask).Should().BeTrue();
        sim.Entities.GetComponent<JumpComponent>(player).IsAirborne.Should().BeTrue();
    }

    private static MovementSession Movement(MultiplayerSession session) => Part<MovementSession>(session, "_movement");

    private static PaceForecast Forecast(MultiplayerSession session) => Part<PaceForecast>(Movement(session), "_forecast");

    private static T Part<T>(object of, string field) => (T)of.GetType().GetField(field, Private)!.GetValue(of)!;

    private static float MoveScale(MultiplayerSession session) =>
        ((StatusEffectState)typeof(MultiplayerSession).GetField("_statusEffects", Private)!.GetValue(session)!).MoveScale();
}
