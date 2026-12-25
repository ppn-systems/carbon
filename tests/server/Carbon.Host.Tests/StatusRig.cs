// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Config;

namespace Carbon.Host.Tests;

/// <summary>One player in a simulation with the status rules wired as the world wires them.</summary>
internal sealed class StatusRig
{
    private const ushort TickRate = 30;

    public StatusRig(ulong entropyLabel, StatusEffectCatalog? catalog = null, bool spawnBuffer = true)
    {
        this.Saved = new StatusSaveCodec(() => this.Service!.Catalog, TickRate);
        this.Service = new StatusEffectService(this.Simulation, TickRate, catalog, this.Saved);
        this.Hits = new MonsterHitStatuses(this.Service, this.Monsters, TestGameplayEntropy.Create(entropyLabel));
        this.FromNeeds = new NeedsStatusEffects(this.Simulation, () => this.Service.Catalog);
        this.OwnerList = new OwnerStatusList(this.Service, this.FromNeeds, TickRate);
        this.Player = this.Simulation.SpawnEntity(Vector2.Zero, radius: 8f);
        this.Simulation.Entities.SetComponent(this.Player, NeedsComponent.CreateFull(this.Needs));
        if (spawnBuffer)
        {
            _ = this.Service.Attach(this.Player);
        }
    }

    public WorldSimulation Simulation { get; } = new(tickRate: TickRate);

    public NeedsConfig Needs { get; } = new();

    public MonsterCatalog Monsters { get; } = CreatureContent.LoadDefault().Catalog;

    public StatusSaveCodec Saved { get; }

    public StatusEffectService Service { get; }

    public MonsterHitStatuses Hits { get; }

    public NeedsStatusEffects FromNeeds { get; }

    public OwnerStatusList OwnerList { get; }

    public Entity Player { get; }

    public StatusEffectBuffer Buffer =>
        this.Service.TryGetBuffer(this.Player, out StatusEffectBuffer buffer) ? buffer : throw new InvalidOperationException("no buffer");

    /// <summary>The saved text of the player's effects.</summary>
    public string SavedText() => this.Saved.Write(this.Buffer.ActiveEffects);
}
