// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// A run from a seed that places, replaces, damages, repairs, opens and removes structures, and records every answer,
/// every callback and what the grid says at the moment of the callback. The number pins the order a structure is put
/// down in; a change of it is a change of behaviour.
/// </summary>
public sealed class BuildingGridTests
{
    private const int Side = 24;

    private static readonly StructureKind[] s_kinds =
    [
        StructureKind.WoodWall, StructureKind.StoneWall, StructureKind.WoodDoor, StructureKind.WoodFloor,
        StructureKind.RoofPillar, StructureKind.Campfire, StructureKind.StandingTorch, StructureKind.Furnace,
        StructureKind.SpikeTrap, StructureKind.WoodChest, StructureKind.None,
    ];

    [Fact]
    public void SeededRun_AnswersAndCallbacks_AreStable()
    {
        Recorder run = new(seed: 197UL);

        run.Execute(steps: 6000);

        run.Fingerprint.Should().Be(6347571084519597587UL);
    }

    private sealed class Recorder
    {
        private readonly BuildingGrid _grid;
        private DeterministicRandom _random;

        public Recorder(ulong seed)
        {
            _random = new DeterministicRandom(seed);
            _grid = new BuildingGrid(TestStructures.Shipped, new PieceListeners(
                Changed: (x, y, tile) => this.Write("changed", x, y, this.Describe(tile), this.State(x, y)),
                Joined: (x, y, mask) => this.Write("connected", x, y, (int)mask, _grid!.Revision),
                NoRoofChanged: (x, y, noRoof) => this.Write("noRoof", x, y, noRoof, _grid!.Revision)));
        }

        public ulong Fingerprint { get; private set; } = 14695981039346656037UL;

        public void Execute(int steps)
        {
            for (int step = 0; step < steps; step++)
            {
                int x = _random.NextInt(0, Side);
                int y = _random.NextInt(0, Side);
                this.Act(_random.NextInt(0, 12), x, y);
                if (step % 16 == 0)
                {
                    this.Observe(x, y);
                }
            }

            foreach (KeyValuePair<(int X, int Y), StructureTile> pair in _grid.PlacedStructures.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X))
            {
                this.Write("final", pair.Key.X, pair.Key.Y, this.Describe(pair.Value));
            }
        }

        private void Act(int action, int x, int y)
        {
            StructureKind kind = s_kinds[_random.NextInt(0, s_kinds.Length)];
            switch (action)
            {
                case 0:
                case 1:
                case 2:
                    _grid.ForcePlaceStructure(x, y, kind);
                    break;
                case 3:
                case 4:
                    StructureTile tile = TestStructures.Shipped.TryGet(kind, out StructureDefinition definition)
                        ? definition.CreateTile()
                        : StructureTile.Empty;
                    _grid.PlaceStructure(x, y, in tile);
                    break;
                case 5:
                    this.Write("damage", _grid.ApplyDamage(x, y, _random.NextInt(0, 400), out StructureTile hurt), this.Describe(hurt));
                    break;
                case 6:
                    this.Write("demolish", _grid.TryDemolishStructure(x, y));
                    break;
                case 7:
                    this.Write("repair", _grid.RepairStructure(x, y, _random.NextInt(0, 100), out StructureTile repaired), this.Describe(repaired));
                    break;
                case 8:
                    this.Write("door", _grid.SetDoorState(x, y, _random.NextInt(0, 2) == 0 ? DoorState.Open : DoorState.Closed, out StructureTile door), this.Describe(door));
                    break;
                case 9:
                    this.Write("lit", _grid.SetFurnaceLit(x, y, _random.NextInt(0, 2) == 0, out StructureTile furnace), this.Describe(furnace));
                    break;
                case 10:
                    this.Write("setNoRoof", _grid.SetNoRoof(x, y, _random.NextInt(0, 3) == 0));
                    break;
                default:
                    Vector2 position = new((x * 32) + _random.NextInt(0, 32), (y * 32) + _random.NextInt(0, 32));
                    bool hit = new BuildingCollision(_grid.Pieces, 32f).Push(ref position, 10f, out Vector2 normal);
                    this.Write("push", hit, position.X, position.Y, normal.X, normal.Y);
                    break;
            }
        }

        private void Observe(int x, int y)
        {
            this.Write(
                "observe", _grid.StructureCount, _grid.Revision, _grid.FiresAndTraps.HasActiveTraps, _grid.Roofs.IsRoofedAt(x, y),
                _grid.IsSolidAt(x, y), _grid.Lights.IsInLight(x, y), _grid.FiresAndTraps.IsNearCampfire(x, y, 3), _grid.HasStructuresInCell(x >> 4, y >> 4));
        }

        private string State(int x, int y) => string.Join(
            ':',
            _grid.StructureCount, _grid.Revision, _grid.FiresAndTraps.HasActiveTraps, _grid.Roofs.IsRoofedAt(x, y), _grid.Lights.IsInLight(x, y),
            _grid.FiresAndTraps.IsNearCampfire(x, y, 3), _grid.HasStructuresInCell(x >> 4, y >> 4));

        private string Describe(in StructureTile tile) => string.Join(
            ':',
            tile.Type, tile.Connectivity, tile.DoorState, tile.CurrentDurability.ToString(CultureInfo.InvariantCulture));

        private void Write(params object[] values)
        {
            foreach (char c in string.Join('|', values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture))))
            {
                this.Fingerprint = unchecked((this.Fingerprint ^ c) * 1099511628211UL);
            }
        }
    }
}
