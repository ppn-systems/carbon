// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using NSubstitute;

namespace Carbon.Host.Tests;

/// <summary>A real Overworld with a short world boss period and a clock the test turns (ADR-102).</summary>
internal sealed class WorldBossFixture
{
    public const int TickRate = 30;
    public const int Period = 7200;

    private readonly Dictionary<ulong, CharacterRecord> _characters = [];

    public WorldBossFixture(
        Action<JsonObject>? tune = null,
        WorldKind kind = WorldKind.Overworld,
        ulong secret = 5UL,
        DateTimeOffset? now = null,
        ulong seed = 1337UL,
        int players = 1,
        int bagItems = 0,
        CharacterTraits traits = CharacterTraits.StarterLoadoutGranted)
    {
        this.Clock = new TurnClock(now ?? DateTimeOffset.UnixEpoch.AddSeconds((1000L * Period) - 660));
        string directory = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        string Read(string file) => File.ReadAllText(Path.Combine(directory, file));
        JsonObject boss = JsonNode.Parse(Read("world_boss.json"))!.AsObject();
        tune?.Invoke(boss);
        this.Economy = GameEconomy.Load(
            Read("items.json"), Read("recipes.json"), Read("economy.json"), Read("crafting_fees.json"), Read("loot.json"), Read("enhancement.json"), Read("repair.json"),
            worldBossJson: boss.ToJsonString());

        this.World = new AuthoritativeWorld(new AuthoritativeWorldDependencies
        {
            WorldSeed = seed,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = TickRate,
            WorldKind = kind,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = this.Sink,
            Economy = this.Economy,
            Entropy = TestGameplayEntropy.Create(secret),
            Time = this.Clock,
        })
        {
            Notices = this.Notices,
        };

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        uint wood = this.Economy.ItemRules.ItemCatalog.ResolveId("wood_log");
        for (int i = 0; i < bagItems; i++)
        {
            bag.SetSlot(i, new ItemSlot(wood, this.Economy.ItemRules.GetMaxStackSize(wood)));
        }

        for (ulong connection = 1; connection <= (ulong)players; connection++)
        {
            Vector2 at = this.World.DefaultSpawnWorldPosition;
            CharacterRecord record = new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                $"Boss{connection}",
                Power: 100UL,
                Look: default,
                PositionX: at.X,
                PositionY: at.Y,
                CurrentHealth: 100f,
                MaxHealth: 100f,
                SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                UpdatedAtUtc: DateTimeOffset.UnixEpoch,
                Flags: traits);
            _characters[connection] = record;
            this.Enter(connection);
        }
    }

    public TurnClock Clock { get; }

    public GameEconomy Economy { get; }

    public AuthoritativeWorld World { get; }

    public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Sink { get; } = new();

    public ISystemNoticeService Notices { get; } = Substitute.For<ISystemNoticeService>();

    public float BossHealth => this.World.Simulation.Entities.GetHealth(this.World.WorldBoss.WorldBossEntity).Current;

    public float BossMaxHealth => this.World.Simulation.Entities.GetHealth(this.World.WorldBoss.WorldBossEntity).Max;

    public Vector2 BossPosition => this.World.Simulation.Entities.GetTransform(this.World.WorldBoss.WorldBossEntity).Position;

    public void Enter(ulong connection) => this.World.TryEnterWorld(connection, _characters[connection]).Status.Should().Be(OpStatus.Ok);

    public PlayerState Player(ulong connection)
    {
        this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public void Move(ulong connection, Vector2 to)
    {
        ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(this.Player(connection).Entity);
        transform.Position = to;
    }

    public void Step(int ticks = TickRate)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    /// <summary>Turns the clock to <paramref name="secondsFromAppearance"/> of turn 1000 and steps one second.</summary>
    public void At(int secondsFromAppearance, long turn = 1000L)
    {
        this.Clock.Now = DateTimeOffset.UnixEpoch.AddSeconds((turn * Period) + secondsFromAppearance);
        this.Step();
        this.Settle();
    }

    /// <summary>Steps until a running spot search has ended and, inside the window, the turn was announced.</summary>
    public void Settle()
    {
        while (this.World.WorldBoss.WorldBossSearching)
        {
            this.Step(1);
        }

        this.Step();
    }

    /// <summary>Announces and raises the boss of turn 1000, and keeps every player unharmed.</summary>
    public void Raise()
    {
        this.At(-600);
        this.At(0);
        this.World.WorldBoss.WorldBossPhase.Should().Be(Carbon.Contracts.Maps.WorldBossPhase.Active);
        this.Protect();
    }

    public void Protect()
    {
        foreach (ulong connection in _characters.Keys)
        {
            if (this.World.Players.TryGetByConnection(connection, out PlayerState? state))
            {
                state.IsGodMode = true;
            }
        }
    }

    public WorldBossStatusSnapshot LastStatus(ulong connection = 1UL) =>
        this.Sink.WorldBossStatuses.FindLast(s => s.ConnectionId == connection).Status;

    public sealed class TurnClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => this.Now;
    }
}
