// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// A seeded run over the props of a world: struck, felled, planted, grown, held back by a piece, a site, something in the
/// way and a watcher, told by the server, built upon, and read again after the chunks were put out and loaded. The answers,
/// their order and the stored bytes of the changes are recorded.
/// </summary>
public sealed class PropEditRecordedRunTests
{
    private const ulong Seed = 1337UL;
    private const float TileSize = 32f;
    private const int TickRate = 30;
    private const int Operations = 6000;

    private static readonly PropRegrowthRules s_rules = PropRegrowthRules.LoadEmbedded();

    [Fact]
    public void Edits_OverARecordedRun_KeepEveryAnswerAndEveryStoredByte()
    {
        Run run = new(new ChunkWorld2D(new ProceduralWorldGenerator(Seed, structures: TestStructures.Shipped), TileSize));

        for (int i = 0; i < Operations; i++)
        {
            run.Next(i);
        }

        run.Store();

        run.Planted.Should().BeGreaterThan(50);
        run.Felled.Should().BeGreaterThan(50);
        run.Regrown.Should().BeGreaterThan(50);
        run.HeldBack.Should().BeGreaterThan(0);
        new[] { $"answers={run.Answers:x16}", $"stored={run.Stored:x16}" }.Should().Equal("answers=c674f09b5b2abc9e", "stored=839fbc9beaf3d103");
    }

    private sealed class Run
    {
        private readonly ChunkWorld2D _world;
        private DeterministicRandom _random = new(505UL);
        private readonly List<(int X, int Y)> _tiles = [];
        private readonly List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> _respawned = [];
        private ulong _tick;

        public Run(ChunkWorld2D world)
        {
            _world = world;

            // The tiles worked on: some with a prop and some without, in the chunks around the spawn.
            (int spawnX, int spawnY) = world.SpawnTile;
            int middleX = Chunk2D.ToChunkCoord(spawnX);
            int middleY = Chunk2D.ToChunkCoord(spawnY);
            for (int chunkY = middleY - 1; chunkY <= middleY + 1; chunkY++)
            {
                for (int chunkX = middleX - 1; chunkX <= middleX + 1; chunkX++)
                {
                    Chunk2D chunk = world.Chunks.GetOrCreate(chunkX, chunkY);
                    int taken = 0;
                    foreach (MapProp prop in chunk.Props)
                    {
                        if (taken++ == 8)
                        {
                            break;
                        }

                        int x = (chunkX * Chunk2D.Size) + prop.LocalTileX;
                        int y = (chunkY * Chunk2D.Size) + prop.LocalTileY;
                        _tiles.Add((x, y));
                        _tiles.Add((x + 1, y));
                    }

                    for (int n = 0; n < 6; n++)
                    {
                        _tiles.Add(((chunkX * Chunk2D.Size) + _random.NextInt(0, Chunk2D.Size), (chunkY * Chunk2D.Size) + _random.NextInt(0, Chunk2D.Size)));
                    }
                }
            }
        }

        public ulong Answers { get; private set; } = Fnv1a64.OffsetBasis;

        public ulong Stored { get; private set; } = Fnv1a64.OffsetBasis;

        public int Planted { get; private set; }

        public int Felled { get; private set; }

        public int Regrown { get; private set; }

        public int HeldBack { get; private set; }

        public void Next(int operation)
        {
            (int x, int y) = _tiles[_random.NextInt(0, _tiles.Count)];
            switch (_random.NextInt(0, 20))
            {
                case 0:
                case 1:
                case 2:
                case 3:
                    this.Strike(x, y);
                    break;
                case 4:
                case 5:
                case 6:
                    PlantOutcome outcome = _world.PropEdits.Trees.TryPlantTree(x, y, s_rules, _tick, TickRate, out MapProp planted);
                    this.Planted += outcome == PlantOutcome.Planted ? 1 : 0;
                    this.Note((int)outcome);
                    this.Note(planted);
                    break;
                case 7:
                    TreeGrowthStage stage = (TreeGrowthStage)_random.NextInt(0, 4);
                    PropDestructibility state = PropDestructibility.Create(10f + _random.NextInt(0, 50), 0);
                    this.Note(_world.PropEdits.Trees.TrySetTreeStageAt(x, y, stage, state, _tick + 100UL, out MapProp staged) ? 1 : 0);
                    this.Note(staged);
                    break;
                case 8:
                    bool set = _world.PropEdits.Received.TrySetPropStateAt(
                        x, y, _random.NextInt(0, 80), _random.NextInt(0, 5) == 0, (TreeGrowthStage)_random.NextInt(0, 4), out MapProp previous, out MapProp updated);
                    this.Note(set ? 1 : 0);
                    this.Note(previous);
                    this.Note(updated);
                    break;
                case 9:
                case 10:
                case 11:
                    this.Regrow();
                    break;
                case 12:
                    _world.Buildings.ForcePlaceStructure(x, y, _random.NextInt(0, 2) == 0 ? StructureKind.WoodFloor : StructureKind.WoodWall);
                    break;
                case 13:
                    this.Note(_world.Buildings.TryDemolishStructure(x, y) ? 1 : 0);
                    break;
                case 14:
                    if (_random.NextInt(0, 2) == 0)
                    {
                        _world.SiteBook.ImportSite(StructureKind.WoodWall, default, Footprint.Tile(x, y), ConstructionStage.Blueprint, 0f);
                    }
                    else
                    {
                        this.Note(_world.SiteBook.ForgetSite(x, y) ? 1 : 0);
                    }

                    break;
                case 15:
                    if (operation % 5 == 0)
                    {
                        // Far away and back: the chunks are recycled and built again from the changes.
                        _world.UpdateAroundPosition(new Vector2(4000f * TileSize, 4000f * TileSize), chunkRadius: 0, evictionRadius: 1);
                        this.Note(_world.Chunks.ActiveCount);
                    }

                    break;
                default:
                    this.Read(x, y);
                    break;
            }

            if (operation % 500 == 499)
            {
                this.Store();
            }
        }

        public void Store()
        {
            foreach (ChunkDelta delta in _world.Deltas)
            {
                foreach (byte b in delta.Serialize(_tick))
                {
                    this.Stored = unchecked((this.Stored ^ b) * Fnv1a64.Prime);
                }
            }
        }

        private void Strike(int x, int y)
        {
            float damage = 5f + _random.NextInt(0, 90);
            byte tier = (byte)_random.NextInt(0, 4);
            bool struck = _world.PropEdits.Strikes.TryDamagePropAt(x, y, damage, tier, _tick + (ulong)_random.NextInt(1, 2000), out MapProp updated);
            this.Felled += struck && updated.Destructibility.IsDestroyed ? 1 : 0;
            this.Note(struck ? 1 : 0);
            this.Note(updated);
        }

        private void Regrow()
        {
            _tick += (ulong)_random.NextInt(1, 40000);
            _respawned.Clear();
            int held = 0;
            int count = _world.PropEdits.Regrowth.ProcessPropRespawns(
                _tick,
                s_rules,
                TickRate,
                (x, y) =>
                {
                    held += (x + y) % 7 == 0 ? 1 : 0;
                    this.Note((x * 31) + y);
                    return (x + y) % 7 == 0;
                },
                (x, y, _) =>
                {
                    held += ((x * 3) + y) % 5 == 0 ? 1 : 0;
                    this.Note((x * 37) + y);
                    return ((x * 3) + y) % 5 == 0;
                },
                _respawned);

            this.Regrown += count;
            this.HeldBack += held;
            this.Note(count);
            foreach ((int tx, int ty, uint revision, float durability, TreeGrowthStage stage) in _respawned)
            {
                this.Note(tx);
                this.Note(ty);
                this.Note((int)revision);
                this.Note(BitConverter.SingleToInt32Bits(durability));
                this.Note((int)stage);
            }
        }

        private void Read(int x, int y)
        {
            this.Note(_world.Props.TryPeekPropAt(x, y, out MapProp peeked) ? 1 : 0);
            this.Note(peeked);
            this.Note(_world.Props.TryGetPropAt(x, y, out MapProp got) ? 1 : 0);
            this.Note(got);
            this.Note(_world.Props.HasSolidPropAt(x, y) ? 1 : 0);
            this.Note(_world.Props.HasActivePropAt(x, y) ? 1 : 0);
            this.Note(_world.Props.HasGrowingTreeAt(x, y) ? 1 : 0);
        }

        private void Note(in MapProp prop)
        {
            this.Note((int)prop.Type);
            this.Note((prop.LocalTileX * 100) + prop.LocalTileY);
            this.Note(BitConverter.SingleToInt32Bits(prop.Destructibility.CurrentDurability));
            this.Note(prop.Destructibility.IsDestroyed ? 1 : 0);
            this.Note((int)prop.GrowthStage);
        }

        private void Note(int value)
        {
            uint bits = unchecked((uint)value);
            for (int i = 0; i < 4; i++)
            {
                this.Answers = unchecked((this.Answers ^ ((bits >> (i * 8)) & 0xFFU)) * Fnv1a64.Prime);
            }
        }
    }
}
