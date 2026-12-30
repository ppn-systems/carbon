// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Grounds;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>The world of the raid scene and what its players, their bases and the monsters do there.</summary>
internal sealed class RaidGround(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const int Rate = TestWorld.TickRate;

    private readonly ScriptCast _cast = new(clock, economy, scene: 6);
    private PersistenceStores _stores = null!;

    public AuthoritativeWorld World { get; private set; } = null!;

    public ScriptStage Stage { get; private set; } = null!;

    public uint Id(string code) => _cast.Id(code);

    public async Task OpenAsync(PersistenceStores stores)
    {
        _stores = stores;
        await this.RestartAsync().ConfigureAwait(false);
    }

    /// <summary>Starts the next world on the store, as the host does after a stop.</summary>
    public async Task RestartAsync()
    {
        this.World = this.CreateWorld(WorldKind.Overworld);
        await this.World.InitializeFromStoreAsync().ConfigureAwait(false);
        this.Stage = new ScriptStage(clock, this.World.StepFixedTick);
    }

    public AuthoritativeWorld CreateWorld(WorldKind kind) => TestWorld.Create(text, d => d with
    {
        WorldKind = kind,
        Economy = economy,
        ChunkDeltaStore = _stores.ChunkDeltas,
        CharacterStore = _stores.Characters,
        WorldRows = new InMemoryWorldRowsStore(characters: _stores.Characters, chunks: _stores.ChunkDeltas),
        Creatures = TestCreatures.WithoutWanderers(),
        Entropy = TestGameplayEntropy.Create(286UL),
        Time = clock,
    });

    /// <summary>A character with war horns in the first hotbar slot.</summary>
    public async Task<CharacterRecord> CreateAsync(string name, int horns)
    {
        CharacterRecord record = _cast.Character(name, "overworld", this.World.DefaultSpawnWorldPosition, 0L, (0, _cast.Item("war_horn", horns)));
        (await _stores.Accounts.TryCreateAsync(new AccountRecord(record.AccountId, name, name, new PasswordVerifier(string.Empty), clock.Now, false))
            .ConfigureAwait(false)).Should().BeTrue();
        (await _stores.Characters.TryCreateAsync(record).ConfigureAwait(false)).Should().BeTrue();
        return record;
    }

    public void Grant(CharacterRecord owner, CharacterRecord guest) =>
        this.World.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner.Id), StructureOwners.OwnerIdOf(guest.Id))]);

    public void Enter(ulong who, CharacterRecord record, bool held = false)
    {
        EnterWorldOutcome entered = this.World.TryEnterWorld(who, record);
        entered.Status.Should().Be(OpStatus.Ok, entered.ToString());
        text.Note("enter", entered);
        if (held)
        {
            this.World.HoldSaves(record.Id, hold: true); // before a tick can give anything
        }

        this.Stage.Step(2);
    }

    /// <summary>Enters a character who left this world, as the store holds them, with another bag if one is given.</summary>
    public async Task ReenterAsync(ulong who, CharacterRecord record, InventoryContainer? bag = null, bool held = false)
    {
        await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        CharacterRecord? saved = await _stores.Characters.FindByIdAsync(record.Id).ConfigureAwait(false);
        this.Enter(who, bag is null ? saved! : saved! with { InventoryBlob = InventoryBinaryCodec.Serialize(bag) }, held);
    }

    /// <summary>Gets the tile of the n-th plot of the scene.</summary>
    public (int X, int Y) Post(int n)
    {
        Vector2 spawn = this.World.DefaultSpawnWorldPosition;
        // Farther apart than two plot radii, so that no plot's battle or cooldown answers for another.
        return ((int)MathF.Floor(spawn.X / 32f) + 2 + (n * 60), (int)MathF.Floor(spawn.Y / 32f));
    }

    /// <summary>Puts a player on a tile of laid plain and lets the chunks around them arrive.</summary>
    public void Stand(ulong who, int x, int y)
    {
        for (int ty = y - 6; ty <= y + 6; ty++)
        {
            for (int tx = x - 6; tx <= x + 10; tx++)
            {
                if (!this.World.Chunks.Buildings.TryGetStructure(tx, ty, out _))
                {
                    this.World.Chunks.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }
        }

        ScriptStage.Move(this.World, who, ScriptStage.Centre(x, y));
        this.Stage.Step(2);
    }

    /// <summary>
    /// Puts a player beside the first tile at or south of the n-th plot's that has no tree or rock where the scene builds,
    /// and returns the tile the guard post goes on.
    /// </summary>
    public (int X, int Y) Open(ulong who, (int X, int Y) at)
    {
        for (int tries = 0; tries < 40; tries++, at.Y++)
        {
            this.Stand(who, at.X - 2, at.Y);
            if (this.IsOpen(at.X, at.Y))
            {
                return at;
            }
        }

        throw new InvalidOperationException($"no open ground south of ({at.X},{at.Y})");
    }

    public void Place(CharacterRecord owner, int x, int y, StructureKind kind, StructureRotation rotation = StructureRotation.North) =>
        this.World.PlaceOwnedStructure(owner.Id, x, y, kind, rotation).Should().Be(BuildOutcomeCode.Ok, $"{kind} fits at ({x},{y})");

    public void Break(int x, int y) => text.Note("break", x, y, this.World.DamageStructureFromMonster(x, y, 1_000_000f));

    public void SetFurnace(int x, int y, in FurnaceState furnace)
    {
        this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in furnace);
        this.World.FurnaceRebuild.RebuildLocked();
    }

    /// <summary>Uses the horn in the hotbar once the wait of an earlier, perhaps refused, use has run out.</summary>
    public void Blow(ulong who, string label)
    {
        this.Stage.Step(2 * Rate);
        text.Note("blow", label, who);
        this.World.EnqueueAttackInput(who, 0UL, this.World.DefaultSpawnWorldPosition, 0);
        this.Stage.Step(1);
        ScriptNotes.Bag(text, this.World, who);
    }

    /// <summary>Moves a defender out of the monsters' sight but still near enough to hold the plot.</summary>
    public void Withdraw(ulong who, int x, int y) => this.Stand(who, x - 36, y);

    /// <summary>Keeps every battle monster on a tile, so that the siege and the traps reach what stands there.</summary>
    public void HoldMonsters(int x, int y, int seconds)
    {
        for (int tick = 0; tick < seconds * Rate; tick++)
        {
            foreach (DefenceBattle battle in this.World.Defence.Battles)
            {
                foreach (Entity monster in battle.Monsters)
                {
                    if (this.World.Simulation.Entities.IsAlive(monster))
                    {
                        this.World.Simulation.Entities.GetTransform(monster).Position = ScriptStage.Centre(x, y);
                    }
                }
            }

            this.Stage.Step(1);
        }
    }

    /// <summary>Lets time pass while the guard post is made whole each second, so that only the clock counts.</summary>
    public void KeepThePost(int x, int y, int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.GuardPost);
            this.Stage.Step(Rate);
        }
    }

    /// <summary>Kills each wave as it appears until the battle ends.</summary>
    public void Win(ulong who)
    {
        for (int second = 0; second < 60 && this.World.Defence.Battles.Count > 0; second++)
        {
            this.World.SlayBattleMonsters(who);
            this.Stage.Step(Rate);
        }

        this.World.Defence.Battles.Should().BeEmpty("five slain waves end the battle");
    }

    // The post itself, and where the plot of the restart puts its wall and furnace.
    private bool IsOpen(int x, int y) =>
        !this.World.Chunks.Props.TryGetPropAt(x, y, out _) && !this.World.Chunks.Props.TryGetPropAt(x, y + 3, out _) &&
        !this.World.Chunks.Props.TryGetPropAt(x + 2, y + 3, out _) && !this.World.Chunks.Props.TryGetPropAt(x + 3, y + 3, out _);

    public void NoteTiles(string label, int x, int y)
    {
        for (int ty = y - 1; ty <= y + 5; ty++)
        {
            for (int tx = x - 3; tx <= x + 7; tx++)
            {
                if (!this.World.Chunks.Buildings.TryGetStructure(tx, ty, out StructureTile tile))
                {
                    continue;
                }

                _ = this.World.Chunks.Records.TryGetRecord(tx, ty, out StructureRecord record);
                FurnaceState furnace = default;
                if (this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty), out ChunkDelta? delta) && delta is not null)
                {
                    _ = delta.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(tx), Chunk2D.ToLocalCoord(ty), out furnace);
                }

                text.Note("raid tile", label, tx, ty, tile.Type, tile.CurrentDurability, record, furnace);
            }
        }
    }

    public Vector2 NearAVillage()
    {
        PointOfInterestResolver landmarks = this.World.Chunks.Generator.Landmarks!;
        (int sx, int sy) = this.Post(0);
        for (int radius = 0; radius < 4_000; radius += 8)
        {
            for (int step = -radius; step <= radius; step += 8)
            {
                foreach ((int x, int y) in (ValueTuple<int, int>[])[(sx + step, sy - radius), (sx + step, sy + radius), (sx - radius, sy + step), (sx + radius, sy + step)])
                {
                    if (landmarks.IsNearAny(x, y, 0))
                    {
                        return ScriptStage.Centre(x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException("the script's seed has no village within reach");
    }
}
