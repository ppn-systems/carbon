// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Progression;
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
        MultiplayerSession session = new(new DesktopOptions());
        await using ConfiguredAsyncDisposable sessionScope = session.ConfigureAwait(false);

        session.ComputePredictedMovementAndMana(out float baselineMove, out float baselineMana);
        baselineMove.Should().Be(1f);
        baselineMana.Should().Be(6f);

        string json = await File.ReadAllTextAsync(RepositoryPaths.ConfigFile("progression.json")).ConfigureAwait(true);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        session.ApplyConfigCatalog(new ConfigCatalog(1, [new ConfigCatalogEntry(ProgressionConfig.DocumentName, ConfigContentHash.Compute(bytes), 1, bytes)]));

        LocalPlayerState local = (LocalPlayerState)typeof(MultiplayerSession).GetField("_local", Private)!.GetValue(session)!;
        local.Progression.AddAttribute(PrimaryAttributeId.Agility, 10);
        local.Progression.AddAttribute(PrimaryAttributeId.Wisdom, 10);

        session.ComputePredictedMovementAndMana(out float scaledMove, out float scaledMana);
        scaledMove.Should().BeGreaterThan(1f, "agility points increase client move speed prediction to match the server");
        scaledMana.Should().BeGreaterThan(6f, "wisdom points increase client mana regen prediction to match the server");
    }

    [Fact]
    public async Task GetLocalStatusMoveScale_AppliesSlowAndStunFromSyncedEffects()
    {
        MultiplayerSession session = new(new DesktopOptions());
        await using ConfiguredAsyncDisposable sessionScope = session.ConfigureAwait(false);

        string json = await File.ReadAllTextAsync(RepositoryPaths.ConfigFile("status_effects.json")).ConfigureAwait(true);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        session.ApplyConfigCatalog(new ConfigCatalog(1, [new ConfigCatalogEntry(StatusEffectCatalog.DocumentName, ConfigContentHash.Compute(bytes), 1, bytes)]));

        StatusEffectCatalog catalog = StatusEffectCatalog.LoadFromJson(json);
        catalog.TryGetByKey("slowed", out StatusEffectDefinition slow).Should().BeTrue();
        catalog.TryGetByKey("stunned", out StatusEffectDefinition stun).Should().BeTrue();

        MethodInfo onSync = typeof(MultiplayerSession).GetMethod("OnStatusEffectSync", Private)!;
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
            _ = onSync.Invoke(session, [slowedPkt]);
        }

        session.GetLocalStatusMoveScale().Should().BeApproximately(slow.MoveSpeedMultiplierAt(2), 1e-4f);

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
            _ = onSync.Invoke(session, [stunnedPkt]);
        }

        session.GetLocalStatusMoveScale().Should().Be(0f, "stun stops client predicted movement just like the server");
    }
}
