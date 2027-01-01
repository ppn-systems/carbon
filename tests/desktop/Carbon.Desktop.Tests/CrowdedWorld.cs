// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Replication;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A session with 200 figures in view, half of the players swinging, and a delta batch for all of them every second
/// frame. Every packet is built once, so that a frame's own bytes are what is measured.
/// </summary>
internal sealed class CrowdedWorld : IDisposable
{
    public const int Figures = 200;
    private const int Monsters = 100;
    private const int Players = 60;
    private const int Villagers = 30;
    private const ulong FirstId = 1000UL;

    private readonly string _cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-crowd-{Guid.NewGuid():N}");
    private readonly EntityDeltaBatchEvent _batch;
    private readonly List<PlayerActedEvent> _swings = [];
    private int _frame;

    public CrowdedWorld()
    {
        this.Session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cacheDir });
        this.Session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        this.Session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "skyhaven",
            worldKind: WorldKind.TownHub,
            generatorKind: "skyhaven",
            worldSeed: 50501UL,
            frequency: 0.02f,
            position: Vector2.Zero));

        ulong[] ids = new ulong[Figures];
        float[] x = new float[Figures];
        float[] y = new float[Figures];
        float[] velocity = new float[Figures];
        float[] health = new float[Figures];
        RemoteEntitySession remotes = this.Session.Feature<RemoteEntitySession>();
        for (int i = 0; i < Figures; i++)
        {
            ids[i] = FirstId + (ulong)i;
            x[i] = 32f + (i % 20 * 24f);
            y[i] = 32f + (i / 20 * 24f);
            health[i] = 50f;
            EntityKind kind = i < Monsters ? EntityKind.Monster
                : i < Monsters + Players ? EntityKind.Player
                : i < Monsters + Players + Villagers ? EntityKind.Npc
                : EntityKind.Pet;
            using EntityEnteredViewEvent spawn = new()
            {
                NetworkId = ids[i],
                Kind = kind,
                ArchetypeId = kind == EntityKind.Monster ? (ushort)101 : (ushort)1,
                Name = "figure",
                PositionX = x[i],
                PositionY = y[i],
                Radius = 7f,
                CurrentHealth = 50f,
                MaxHealth = 50f,
                Level = 1,
            };
            remotes.OnEntityEnteredViewEvent(spawn);
            if (kind == EntityKind.Player && i % 2 == 0)
            {
                _swings.Add(new PlayerActedEvent { NetworkId = ids[i], Act = PlayerAct.Swing, AimX = x[i] + 40f, AimY = y[i] });
            }
        }

        _batch = new EntityDeltaBatchEvent
        {
            ServerTick = 100UL,
            NetworkIds = ids,
            PositionsX = x,
            PositionsY = y,
            VelocitiesX = velocity,
            VelocitiesY = velocity,
            CurrentHealths = health,
        };
    }

    public MultiplayerSession Session { get; }

    /// <summary>Takes one frame and gets how many figures it shows.</summary>
    public int Frame()
    {
        RemoteEntitySession remotes = this.Session.Feature<RemoteEntitySession>();
        if ((_frame & 1) == 0)
        {
            _batch.ServerTick += 2UL;
            remotes.OnEntityDeltaBatchEvent(_batch);
        }

        if (_frame % 30 == 0)
        {
            for (int i = 0; i < _swings.Count; i++)
            {
                this.Session.Feature<OtherActsSession>().OnPlayerActedEvent(_swings[i]);
            }
        }

        _frame++;
        this.Session.Update(1.0 / 60.0, Vector2.Zero, sprint: false);
        return this.Session.RemoteEntities.Count;
    }

    public void Dispose()
    {
        _batch.Dispose();
        foreach (PlayerActedEvent swing in _swings)
        {
            swing.Dispose();
        }

        if (Directory.Exists(_cacheDir))
        {
            Directory.Delete(_cacheDir, recursive: true);
        }
    }
}
