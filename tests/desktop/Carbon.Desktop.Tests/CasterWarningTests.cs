// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Replication;
using Carbon.App.Networking.Session;
using Carbon.App.Rendering.Effects.Sheets;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The sheets that warn of an elite's blow belong to the elite: they end with its windup, or with it.</summary>
public sealed class CasterWarningTests : IAsyncDisposable
{
    private const ulong Caster = 700UL;
    private const int TickRate = 30;
    private const float WindupSeconds = 1.2f;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteVfxLibrary _library;
    private readonly SpriteVfxLayer _layer = new();
    private readonly MultiplayerSession _session = new(new ServerOptions(), TestMachine.Paths());

    public CasterWarningTests()
    {
        _library = SpriteVfxLibrary.Load(_device, TestMachine.Resources);
        _session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: TickRate);

        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = Caster,
            Kind = EntityKind.Monster,
            Name = "elite",
            PositionX = 100f,
            PositionY = 100f,
            Radius = 8f,
            CurrentHealth = 50f,
            MaxHealth = 50f,
            MonsterRank = MonsterRank.Elite,
        };
        _session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);

        using EntityAttackPhaseEvent windup = new()
        {
            NetworkId = Caster,
            AttackKind = AttackKind.Spell,
            Phase = AttackPhase.Windup,
            TargetX = 200f,
            TargetY = 100f,
            AreaRadius = 48f,
            PhaseDurationTicks = (ushort)(WindupSeconds * TickRate),
        };
        _session.Feature<OtherActsSession>().OnEntityAttackPhaseEvent(windup);
        this.Frame(0.1f);
        _layer.ActiveCount.Should().Be(2, "the warning sign and the charge ring");
    }

    public async ValueTask DisposeAsync()
    {
        _library.Dispose();
        _device.Dispose();
        await _session.DisposeAsync().ConfigureAwait(false);
    }

    [Fact]
    public void Caster_ThatLeaves_TakesBothSheetsWithIt()
    {
        using EntityLeftViewEvent gone = new() { NetworkId = Caster };
        _session.Feature<RemoteEntitySession>().OnEntityLeftViewEvent(gone);
        this.Frame(0.016f);

        _layer.ActiveCount.Should().Be(0);
    }

    [Fact]
    public void Caster_ThatDies_TakesBothSheetsWithIt()
    {
        using CombatHitEvent kill = new() { AttackerNetworkId = 9UL, DefenderNetworkId = Caster, Damage = 50f, RemainingHealth = 0f, IsKilled = true };
        _session.Feature<CombatHitSession>().OnCombatHitEvent(kill);
        this.Frame(0.016f);

        _layer.ActiveCount.Should().Be(0);
    }

    [Fact]
    public void Caster_ThatLivesPastTheWindup_HasNoSheetLeft()
    {
        this.Frame(WindupSeconds - 0.2f);
        _layer.ActiveCount.Should().Be(2, "the windup still runs");

        this.Frame(0.2f);

        _layer.ActiveCount.Should().Be(0);
    }

    private void Frame(float seconds) => _layer.Update(_session, _session.Events, _library, seconds);
}
