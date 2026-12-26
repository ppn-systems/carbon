// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.RecordedRun;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a parting from a world forgets (prompt 326): nothing of the old world is drawn in the new one, and nothing the
/// server said before it answered is thrown away.
/// </summary>
[Collection("GameText")]
public sealed class WorldPartingTests : IAsyncDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-parting-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;
    private readonly JoinRunFeatures _features;

    public WorldPartingTests()
    {
        _session = new MultiplayerSession(new DesktopOptions { ConfigCacheDirectory = _cache }, new ManualClock());
        _features = new JoinRunFeatures(_session);
    }

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        _features.Dispose();
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public async Task Entry_NoticeAndSkillWaitToldBeforeTheAnswer_AreKept()
    {
        ScriptedWorldServer server = await ScriptedWorldServer.StartAsync().ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            _features.SignIn(server.Client, SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
            Task<(bool Succeeded, string Message)> entering = _session.EnterWorldAsync(Guid.NewGuid());
            CharacterSelect select = await server.ExpectAsync<CharacterSelect>().ConfigureAwait(true);
            _session.Feedback.Notify(HudNotice.Info("told before the answer"));
            using (PlayerStatsSync stats = new()
            {
                MaxHealth = 100f,
                CurrentHealth = 100f,
                MaxMana = 80f,
                MaxStamina = 100f,
                CooldownSkillIds = new ushort[] { 7 },
                CooldownRemainingSeconds = new[] { 9f },
            })
            {
                _features.Take(stats);
            }

            await server.AnswerAsync<CharacterEnterWorld>(select, static enter =>
            {
                enter.Status = OpStatus.Ok;
                enter.PlayerNetworkId = 9UL;
                enter.TickRate = 30;
                enter.TileSize = 32f;
                enter.WorldId = "skyhaven";
                enter.WorldKind = WorldKind.TownHub;
                enter.GeneratorKind = "skyhaven";
                enter.Frequency = 0.02f;
            }).ConfigureAwait(true);
            Task<InventoryRequest> asked = server.ExpectAsync<InventoryRequest>();
            _ = await Task.WhenAny(asked, entering).ConfigureAwait(true);
            if (entering.IsCompleted)
            {
                throw new InvalidOperationException((await entering.ConfigureAwait(true)).Message);
            }

            InventoryRequest bag = await asked.ConfigureAwait(true);
            await server.AnswerAsync<InventorySlotItem>(bag, static line =>
            {
                line.IsEndOfStream = true;
                line.IsTerminator = true;
            }).ConfigureAwait(true);
            (await entering.WaitAsync(Eventually.Limit).ConfigureAwait(true)).Succeeded.Should().BeTrue();

            _session.Feedback.Notices.Select(static n => n.Text).Should().Contain("told before the answer");
            _session.GetSkillCooldown(7).Should().Be(9f);
        }
    }

    [Fact]
    public void Journey_ABlowOfTheNewWorldBeforeTheFrame_IsStillShown()
    {
        _session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        this.Journey();
        using (CombatHit blow = new() { AttackerNetworkId = JoinRunPushes.Own, DefenderNetworkId = 5UL, Damage = 8f })
        {
            _features.Take(blow);
        }

        int waiting = _session.Feedback.StrikeImpacts.Count;
        _session.ReplicatedWorld.Drain(_session);

        waiting.Should().BeGreaterThan(0);
        _session.Feedback.StrikeImpacts.Should().HaveCount(waiting);
    }

    private void Journey()
    {
        using WorldZoneTransfer transfer = new()
        {
            PlayerNetworkId = 10UL,
            WorldId = "cave_1",
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = "cavern",
            WorldSeed = 1337UL,
            Frequency = 0.02f,
        };
        _features.Take(transfer);
    }
}
