// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>A world with Alice, Bob and Carol side by side, for the order in which a trade and a duel refuse.</summary>
internal sealed class AgreementFixture
{
    public const ulong Alice = 701UL;
    public const ulong Bob = 702UL;
    public const ulong Carol = 703UL;
    public const ulong Dave = 704UL;
    public const ulong Nobody = 999_999_999UL;
    public const int Second = TestWorld.TickRate;

    public AgreementFixture(WorldKind kind = WorldKind.Overworld)
    {
        this.World = TestWorld.Create(new RecordingOutboundSink(), d => d with
        {
            WorldSeed = 0UL,
            WorldKind = kind,
            GeneratorKind = kind == WorldKind.TownHub ? "skyhaven" : "overworld",
            Creatures = TestCreatures.WithoutWanderers(),
        });
        this.World.Notices = this.Blocks;
        this.Enter(Alice, "Alice");
        this.Enter(Bob, "Bob");
        this.Enter(Carol, "Carol");
    }

    public AuthoritativeWorld World { get; }

    public BlockList Blocks { get; } = new();

    public PlayerState Player(ulong connection)
    {
        this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public ulong NetworkId(ulong connection) => this.Player(connection).Session.PlayerNetworkId;

    /// <summary>Puts a player <paramref name="tiles"/> tiles east of Alice.</summary>
    public void Place(ulong connection, float tiles)
    {
        Vector2 alice = this.World.Simulation.Entities.GetTransform(this.Player(Alice).Entity).Position;
        this.World.Simulation.Entities.SetTransform(this.Player(connection).Entity, new Transform2D(alice + new Vector2(tiles * 32f, 0f)));
    }

    public void Fight(ulong connection) => this.Player(connection).LastCombatDamageTick = this.World.CurrentTick;

    /// <summary>Puts a player in a bout that is no duel, as a guild war does.</summary>
    public void Enlist(ulong connection)
    {
        PlayerState state = this.Player(connection);
        state.Bout = new WarBout(state);
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    /// <summary>Steps until the world is at <paramref name="tick"/>.</summary>
    public void StepTo(ulong tick)
    {
        while (this.World.CurrentTick < tick)
        {
            this.World.StepFixedTick();
        }

        this.World.CurrentTick.Should().Be(tick);
    }

    public void Enter(ulong connection, string name)
    {
        CharacterRecord record = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            1,
            default,
            this.World.DefaultSpawnWorldPosition.X,
            this.World.DefaultSpawnWorldPosition.Y,
            100f,
            100f,
            0,
            [],
            DateTimeOffset.UtcNow);
        this.World.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        this.Step(2);
    }

    internal sealed class BlockList : ISystemNoticeService, IChatBlockList
    {
        public HashSet<(ulong Connection, string Name)> Blocked { get; } = [];

        public bool IsBlocking(ulong connectionId, string name) => this.Blocked.Contains((connectionId, name));

        public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args)
        {
        }

        public void Announce(string text)
        {
        }

        public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args) => 1U;
    }

    private sealed class WarBout(PlayerState state) : BoutFighter(state)
    {
        public override bool IsFighting => false;

        public override bool IsImmobile => false;

        public override uint BoutId => 1U;

        public override int OpponentCount => 0;

        public override PlayerState OpponentAt(int index) => throw new ArgumentOutOfRangeException(nameof(index));

        public override CharacterRecord ApplyHeld(CharacterRecord record, StatusSaveCodec savedStatuses) => record;
    }
}
