// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Voices.World;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Desktop.Tests.Voices;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The second word of a wind-up, its locked aim, moves the zone and nothing else (ADR-158).</summary>
public sealed class SecondWordTests : IAsyncDisposable
{
    private const ulong Caster = 700UL;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteVfxLibrary _library;
    private readonly SpriteVfxLayer _layer = new();
    private readonly MultiplayerSession _session = new(new ServerOptions(), new PathOptions());
    private readonly VoiceStage _stage = new();
    private readonly ActorVoices _voices;

    public SecondWordTests()
    {
        _library = SpriteVfxLibrary.Load(_device);
        _voices = new ActorVoices(_stage.Audio);
        _session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);

        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = Caster,
            Kind = EntityKind.Monster,
            ArchetypeId = 101,
            Name = "elite",
            PositionX = 100f,
            PositionY = 100f,
            Radius = 8f,
            CurrentHealth = 50f,
            MaxHealth = 50f,
            MonsterRank = MonsterRank.Elite,
        };
        _session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
        this.Frame(0.016f);
    }

    public async ValueTask DisposeAsync()
    {
        _library.Dispose();
        _device.Dispose();
        await _session.DisposeAsync().ConfigureAwait(false);
    }

    [Fact]
    public void A_second_word_about_the_aim_keeps_the_clock_and_starts_no_sheet_or_voice()
    {
        this.Say(targetX: 200f, directionX: 1f, progress: 0f);
        this.Frame(0.4f);
        _layer.ActiveCount.Should().Be(2, "the warning sign and the charge ring");
        _stage.Heard().Should().ContainSingle("the voice of the wind-up");
        float clock = this.State().Attack.View().PhaseProgress;

        this.Say(targetX: 100f, directionX: 0f, progress: 0.4f);
        this.Frame(0.001f);

        RemoteEntityState state = this.State();
        state.Attack.View().Target.Should().Be(new Vector2(100f, 100f));
        state.Attack.View().Direction.Should().Be(Vector2.UnitY);
        state.Attack.View().PhaseProgress.Should().BeApproximately(clock, 0.01f, "the warning runs on");
        state.Motion.FacingDir.Should().Be(Vector2.UnitY);
        _layer.ActiveCount.Should().Be(2, "no second warning");
        _stage.Heard().Should().BeEmpty("no second voice");
    }

    private RemoteEntityState State()
    {
        _session.ReplicatedWorld.Entities.TryGet(Caster, out RemoteEntityState? state).Should().BeTrue();
        return state!;
    }

    private void Say(float targetX, float directionX, float progress)
    {
        using EntityAttackPhaseEvent word = new()
        {
            NetworkId = Caster,
            AttackKind = AttackKind.Spell,
            Phase = AttackPhase.Windup,
            TargetX = targetX,
            TargetY = 100f,
            DirectionX = directionX,
            DirectionY = 1f - directionX,
            AreaRadius = 48f,
            PhaseDurationTicks = 36,
            Progress = progress,
        };
        _session.Feature<OtherActsSession>().OnEntityAttackPhaseEvent(word);
    }

    private void Frame(float seconds)
    {
        _layer.Update(_session, _session.Events, _library, seconds);
        RemoteEntityState state = this.State();
        state.Attack.Advance(seconds);
        _voices.Look();
        RemoteEntityView seen = new(Caster, EntityKind.Monster, "elite", state.Motion.Position, Vector2.Zero, 8f, 50f, 50f, ArchetypeId: 101, Attack: state.Attack.View());
        _voices.Observe(in seen);
    }
}
