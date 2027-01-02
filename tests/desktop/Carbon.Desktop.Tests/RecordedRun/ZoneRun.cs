// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Chunks.C2S;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Contracts.Maps.Harvesting.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>A hero who entered a zone over a scripted link, the server's side of their chunks, and what was seen, as text.</summary>
internal sealed class ZoneRun : IAsyncDisposable
{
    private const ulong Seed = 50501UL;
    private const int Ring = 25;
    private static readonly Guid s_hero = new("11111111-1111-1111-1111-111111111111");

    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-zone-run-{Guid.NewGuid():N}");
    private readonly StringBuilder _text = new();
    private readonly List<(int X, int Y)> _watched = [];
    private readonly List<FetchMapChunk> _unanswered = [];
    private readonly ScriptedMap _map = new();
    private readonly MultiplayerSession _session;
    private readonly JoinRunFeatures _features;
    private ScriptedWorldServer _server = null!;
    private string _world = "overworld";
    private ulong _serverTick = 900UL;
    private int _ringLeft;

    public ZoneRun()
    {
        _session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache }, new ManualClock());
        _features = new JoinRunFeatures(_session);
    }

    /// <summary>Gets the ground the session draws.</summary>
    public object Ground => _session.ChunkWorld;

    public override string ToString() => _text.ToString();

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        if (_server is not null)
        {
            await _server.DisposeAsync().ConfigureAwait(false);
        }

        _features.Dispose();
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    public async Task EnterAsync()
    {
        _server = await ScriptedWorldServer.StartAsync().ConfigureAwait(false);
        _server.KeepsChunkRequests = true;
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["structures", "status_effects", "items", "recipes", "enhancement", "repair", "food", "needs"])
        {
            byte[] utf8 = await File.ReadAllBytesAsync(RepositoryPaths.ConfigFile(name + ".json")).ConfigureAwait(false);
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1U, utf8));
        }

        _features.SignIn(_server.Client, new ConfigCatalog(1U, [.. entries]));
        Task<(bool Succeeded, string Message)> entering = _session.EnterWorldAsync(s_hero);
        SelectCharacter select = await _server.ExpectAsync<SelectCharacter>().ConfigureAwait(false);
        await _server.AnswerAsync<SelectCharacterReply>(select, this.World).ConfigureAwait(false);
        ListInventory bag = await _server.ExpectAsync<ListInventory>().ConfigureAwait(false);
        await this.SendBagAsync(bag).ConfigureAwait(false);

        // The entry waits for the ring, so that its loading screen stays until the changes around the hero are here.
        await this.FirstAskedAsync("a ring around the hero, four at a time").ConfigureAwait(false);
        this.Line($"the entry is over before the answers: {entering.IsCompleted}");
        await this.AnswerEverythingAsync(revision: 7U).ConfigureAwait(false);
        (bool succeeded, string message) = await Eventually.CompletesAsync(entering, "the world entry ends").ConfigureAwait(false);
        this.Line($"entered {succeeded} {message}");
        _ = _session.DrainAll();
    }

    public void Frame() => _session.Update(1.0 / 30.0, Vector2.Zero, sprint: false);

    public void Line(string text) => _ = _text.Append(text).Append('\n');

    public void Watch(int x, int y) => _watched.Add((x, y));

    /// <summary>Gets a tree far enough from the hero that its blows are not theirs.</summary>
    public (int X, int Y) Tree() => _map.Find(static p => MapProp.IsTree(p.Type) && p.Destructibility.IsDestructible);

    public (int X, int Y) BareGround()
    {
        for (int x = 8; ; x++)
        {
            if (!_session.ChunkWorld.Props.TryGetPropAt(x, 20, out _))
            {
                return (x, 20);
            }
        }
    }

    public void Prop(int x, int y, float durability)
    {
        using MapPropChangedEvent packet = new() { TileX = x, TileY = y, Durability = durability };
        _features.Take(packet);
    }

    public void Piece(int x, int y, bool built, bool damaged = false)
    {
        using MapStructureChangedEvent packet = new()
        {
            TileX = x,
            TileY = y,
            StructureType = (byte)(built ? StructureKind.WoodWall : StructureKind.None),
            IsDamaged = damaged,
        };
        _features.Take(packet);
        if (built)
        {
            _map.Place(x, y, StructureKind.WoodWall);
        }
    }

    public void Travel(string world)
    {
        _world = world;
        using WorldZoneTransferredEvent transfer = new()
        {
            PlayerNetworkId = JoinRunPushes.Own,
            WorldId = world,
            WorldKind = WorldKind.Overworld,
            GeneratorKind = "procedural",
            WorldSeed = Seed,
            Frequency = ProceduralWorldGenerator.DefaultFrequency,
            PositionX = 16f,
            PositionY = 16f,
            ServerTick = ++_serverTick,
        };
        _features.Take(transfer);
    }

    /// <summary>Loses the link and rejoins <paramref name="world"/> over it.</summary>
    public async Task ReturnAsync(string world)
    {
        _world = world;
        _features.LoseTheConnection();
        Task<bool> returning = _features.RejoinAsync(_server.Client);
        SelectCharacter select = await _server.ExpectAsync<SelectCharacter>().ConfigureAwait(false);
        await _server.AnswerAsync<SelectCharacterReply>(select, this.World).ConfigureAwait(false);
        ListInventory bag = await _server.ExpectAsync<ListInventory>().ConfigureAwait(false);
        await this.SendBagAsync(bag).ConfigureAwait(false);
        this.Line($"returned {await Eventually.CompletesAsync(returning, "the return ends").ConfigureAwait(false)}");
    }

    /// <summary>Waits for the first four requests of a ring and writes them, and any that came beside them.</summary>
    public async Task<List<FetchMapChunk>> FirstAskedAsync(string step)
    {
        List<FetchMapChunk> asked = await this.AskedAsync(step, 4).ConfigureAwait(false);
        _ringLeft = Ring - asked.Count;
        return asked;
    }

    /// <summary>Waits for <paramref name="count"/> requests, then writes all that were sent up to now.</summary>
    public async Task<List<FetchMapChunk>> AskedAsync(string step, int count)
    {
        List<FetchMapChunk> asked = [];
        while (asked.Count < count)
        {
            asked.Add(await _server.ExpectChunkAsync().ConfigureAwait(false));
        }

        await this.SentinelAsync().ConfigureAwait(false);
        asked.AddRange(_server.TakeChunks());
        _unanswered.AddRange(asked);
        this.Line("== " + step);
        foreach (FetchMapChunk request in asked.OrderBy(static r => (r.ChunkY, r.ChunkX)))
        {
            this.Line(Name(request));
        }

        return asked;
    }

    /// <summary>Answers what is waiting and, one by one, every request that an answer lets through.</summary>
    public async Task AnswerEverythingAsync(uint revision)
    {
        FetchMapChunk[] first = [.. _unanswered.Where(r => _ringLeft > 0).TakeLast(4)];
        _unanswered.Clear();
        foreach (FetchMapChunk request in first)
        {
            await this.ReplyAsync(request, revision, wall: false).ConfigureAwait(false);
            if (_ringLeft > 0)
            {
                _ringLeft--;
                FetchMapChunk next = await _server.ExpectChunkAsync().ConfigureAwait(false);
                this.Line("then " + Name(next));
                _unanswered.Add(next);
            }
        }

        while (_unanswered.Count > 0)
        {
            FetchMapChunk request = _unanswered[0];
            _unanswered.RemoveAt(0);
            await this.ReplyAsync(request, revision, wall: false).ConfigureAwait(false);
            if (_ringLeft > 0)
            {
                _ringLeft--;
                FetchMapChunk next = await _server.ExpectChunkAsync().ConfigureAwait(false);
                this.Line("then " + Name(next));
                _unanswered.Add(next);
            }
        }

        await this.SettleAsync().ConfigureAwait(false);
    }

    /// <summary>Answers the one request waiting.</summary>
    public async Task AnswerAsync(uint revision)
    {
        foreach (FetchMapChunk request in _unanswered)
        {
            await this.ReplyAsync(request, revision, wall: false).ConfigureAwait(false);
        }

        _unanswered.Clear();
        await this.SettleAsync().ConfigureAwait(false);
    }

    /// <summary>Sends a chunk's pieces and the end of its stream.</summary>
    public async Task ReplyAsync(FetchMapChunk request, uint revision, bool wall)
    {
        ChunkDelta delta = _map.Delta(request.ChunkX, request.ChunkY);
        if (wall)
        {
            _map.Place((request.ChunkX * 32) + 1, (request.ChunkY * 32) + 1, StructureKind.WoodWall);
            delta = _map.Delta(request.ChunkX, request.ChunkY);
            _map.Remove((request.ChunkX * 32) + 1, (request.ChunkY * 32) + 1);
        }

        if (!delta.Buildings.IsEmpty)
        {
            delta.RestoreRevision(revision);
            await _server.AnswerAsync<FetchMapChunkReply>(request, packet => ChunkDeltaPacketMapper.PopulatePacket(delta, packet, isEndOfStream: false))
                .ConfigureAwait(false);
        }

        await _server.AnswerAsync<FetchMapChunkReply>(request, static packet =>
        {
            packet.IsEndOfStream = true;
            packet.IsTerminator = true;
        }).ConfigureAwait(false);
    }

    /// <summary>Runs the frame that applies the answers, and writes what the watched tiles and the drains say.</summary>
    public void Seen(string step)
    {
        this.Frame();
        this.Line("== " + step);
        ChunkWorld2D world = _session.ChunkWorld;
        foreach ((int x, int y) in _watched.Distinct())
        {
            if (!world.Chunks.TryGet(x >> 5, y >> 5, out _))
            {
                this.Line($"tile {x} {y}: not loaded");
                continue;
            }

            string tile = world.Buildings.TryGetStructure(x, y, out StructureTile s) && s.IsOccupied ? $"{s.Type}" : "bare";
            string prop = world.Props.TryGetPropAt(x, y, out MapProp p) && p.Type != MapPropKind.None
                ? string.Create(CultureInfo.InvariantCulture, $" prop {p.Type} {p.Destructibility.CurrentDurability:0.##}")
                : string.Empty;
            this.Line($"tile {x} {y}: {tile}{prop}");
        }

        foreach (string line in _session.DrainAll())
        {
            this.Line(line);
        }
    }

    private static string Name(FetchMapChunk request) => $"asks {request.ChunkX},{request.ChunkY} after {request.KnownRevision}";

    // A request is done once its answers are in the inbox.
    private Task SettleAsync() => Eventually.UntilAsync(() => _features.ChunkRequestsAreDone, "every chunk request ends");

    // A last packet of our own, so that everything sent before it has arrived.
    private async Task SentinelAsync()
    {
        using (PacketScope<SelectTitle> lease = PacketFactory<SelectTitle>.Acquire())
        {
            lease.Value.TitleId = "sentinel";
            await _server.Client.SendAsync(lease.Value, false, CancellationToken.None).ConfigureAwait(false);
        }

        while ((await _server.ExpectAsync<SelectTitle>().ConfigureAwait(false)).TitleId != "sentinel")
        {
        }
    }

    private async Task SendBagAsync(ListInventory request) =>
        await _server.AnswerAsync<ListInventoryReply>(request, static line =>
        {
            line.IsEndOfStream = true;
            line.IsTerminator = true;
        }).ConfigureAwait(false);

    private void World(SelectCharacterReply enter)
    {
        enter.Status = OpStatus.Ok;
        enter.PlayerNetworkId = JoinRunPushes.Own;
        enter.WorldSeed = Seed;
        enter.TileSize = 32f;
        enter.Frequency = ProceduralWorldGenerator.DefaultFrequency;
        enter.PositionX = 16f;
        enter.PositionY = 16f;
        enter.ServerTick = 300UL;
        enter.TickRate = 30;
        enter.Power = 800UL;
        enter.CurrentHealth = 90f;
        enter.MaxHealth = 120f;
        enter.WorldId = _world;
        enter.WorldKind = WorldKind.Overworld;
        enter.GeneratorKind = "procedural";
    }
}
