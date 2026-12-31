// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// A run from a seed that changes a grid in every way it can be changed, chunk imports included, and after each hundred
/// changes writes what the grid answers for every tile of the area: roof, light, solid, bridge, connectivity, and the
/// revisions. The number pins those answers; a change of it is a change of behaviour.
/// </summary>
public sealed class GridAnswerRunTests
{
    private const int Side = 40;
    private const int Changes = 5000;
    private const int ChangesBetweenAnswers = 100;

    [Fact]
    public void SeededRun_AnswersOverTheWholeArea_AreStable()
    {
        Run run = new(seed: 302UL);

        run.Execute();

        run.Rooms.Should().BePositive("a run that roofs nothing pins nothing about roofs");
        run.Lit.Should().BePositive("a run that lights nothing pins nothing about lights");
        run.Bridged.Should().BePositive("a run without a deck pins nothing about bridges");
        run.Fingerprint.Should().Be(2253420867323221530UL);
    }

    private sealed class Run
    {
        private static readonly StructureKind[] s_kinds =
        [
            StructureKind.WoodWall, StructureKind.StoneWall, StructureKind.WoodDoor, StructureKind.WoodFloor,
            StructureKind.RoofPillar, StructureKind.Campfire, StructureKind.StandingTorch, StructureKind.Furnace,
            StructureKind.SpikeTrap, StructureKind.WoodChest, StructureKind.WoodBridge, StructureKind.WoodFence,
            StructureKind.None,
        ];

        private readonly List<(int X, int Y)> _beside = [];
        private readonly BuildingGrid _grid;
        private readonly ChunkBuildingImport _import;
        private DeterministicRandom _random;

        public Run(ulong seed)
        {
            _random = new DeterministicRandom(seed);
            _grid = new BuildingGrid(TestStructures.Shipped, new PieceListeners(
                Changed: (x, y, tile) => this.Add($"changed {x},{y} {Describe(tile)} {_grid!.Revision}"),
                Joined: (x, y, mask) => this.Add($"connected {x},{y} {(int)mask}"),
                NoRoofChanged: (x, y, noRoof) => this.Add($"noRoof {x},{y} {noRoof} {_grid!.Revision}")));
            _import = new ChunkBuildingImport(_grid, new SiteBook(), new RecordBook());
        }

        public ulong Fingerprint { get; private set; } = 14695981039346656037UL;

        public int Rooms { get; private set; }

        public int Lit { get; private set; }

        public int Bridged { get; private set; }

        public void Execute()
        {
            for (int change = 1; change <= Changes; change++)
            {
                this.Change();
                if (change % ChangesBetweenAnswers == 0)
                {
                    this.Answer();
                }
            }
        }

        private void Change()
        {
            int x = _random.NextInt(0, Side);
            int y = _random.NextInt(0, Side);
            StructureKind kind = s_kinds[_random.NextInt(0, s_kinds.Length)];
            StructureTile tile;
            switch (_random.NextInt(0, 100))
            {
                case < 22:
                    _grid.ForcePlaceStructure(x, y, kind);
                    break;
                case < 30:
                    tile = TestStructures.Blueprint(kind).ApplyDamage(_random.NextInt(0, 600));
                    _grid.PlaceStructure(x, y, in tile);
                    break;
                case < 36:
                    this.RaiseRoom(x, y);
                    break;
                case < 50:
                    this.Add($"damage {_grid.ApplyDamage(x, y, _random.NextInt(0, 400), out tile)} {Describe(tile)}");
                    break;
                case < 62:
                    this.Add($"demolish {_grid.TryDemolishStructure(x, y)}");
                    break;
                case < 68:
                    this.Add($"repair {_grid.RepairStructure(x, y, _random.NextInt(0, 100), out tile)} {Describe(tile)}");
                    break;
                case < 76:
                    this.Add($"door {_grid.SetDoorState(x, y, this.Chance(2) ? DoorState.Open : DoorState.Closed, out _)}");
                    break;
                case < 82:
                    this.Add($"lit {_grid.SetFurnaceLit(x, y, this.Chance(2), out _)}");
                    break;
                case < 90:
                    this.Add($"mark {_grid.SetNoRoof(x, y, this.Chance(3))}");
                    break;
                case < 95:
                    _grid.Bridges.NoteBeneath(x, y, this.Chance(2) ? StructureKind.WoodBridge : StructureKind.None);
                    break;
                case < 99:
                    this.Import();
                    break;
                default:
                    this.ImportMarks();
                    break;
            }
        }

        private bool Chance(int oneIn) => _random.NextInt(0, oneIn) == 0;

        // A closed rectangle of walls with a door in it, so the run has rooms to roof.
        private void RaiseRoom(int left, int top)
        {
            int width = _random.NextInt(3, 8);
            int height = _random.NextInt(3, 8);
            int door = _random.NextInt(1, width - 1);
            for (int y = top; y < top + height; y++)
            {
                for (int x = left; x < left + width; x++)
                {
                    bool edge = x == left || y == top || x == left + width - 1 || y == top + height - 1;
                    if (edge)
                    {
                        _grid.ForcePlaceStructure(x, y, y == top && x == left + door ? StructureKind.WoodDoor : StructureKind.StoneWall);
                    }
                }
            }
        }

        private void Import()
        {
            int chunkX = _random.NextInt(0, 2);
            int chunkY = _random.NextInt(0, 2);
            Dictionary<int, StructureTile> structures = [];
            int pieces = this.Chance(4) ? 0 : _random.NextInt(1, 160);
            for (int i = 0; i < pieces; i++)
            {
                int local = _random.NextInt(0, Chunk2D.Size * Chunk2D.Size);
                structures[local] = TestStructures.Blueprint(s_kinds[_random.NextInt(0, s_kinds.Length)]);
            }

            _import.ApplyPieces(chunkX, chunkY, structures);
        }

        private void ImportMarks()
        {
            int chunkX = _random.NextInt(0, 2);
            int chunkY = _random.NextInt(0, 2);
            int[] marks = new int[_random.NextInt(0, 40)];
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i] = _random.NextInt(0, Chunk2D.Size * Chunk2D.Size);
            }

            _import.ApplyMarks(chunkX, chunkY, marks);
        }

        private void Answer()
        {
            this.Add($"grid {_grid.StructureCount} {_grid.Revision} {_grid.Layout.Revision} {_grid.FiresAndTraps.HasActiveTraps}");
            this.Add($"layout {_grid.Layout.StampOfCells(-1, -1, 4, 4)} {_grid.Layout.StampOfCells(0, 0, 0, 0)}");
            for (int y = -2; y < Side + 2; y++)
            {
                for (int x = -2; x < Side + 2; x++)
                {
                    bool roofed = _grid.Roofs.IsRoofedAt(x, y);
                    bool lit = _grid.Lights.IsInLight(x, y);
                    bool bridge = _grid.Bridges.IsBridgeAt(x, y);
                    bool there = _grid.TryGetStructure(x, y, out StructureTile tile);
                    this.Rooms += roofed ? 1 : 0;
                    this.Lit += lit ? 1 : 0;
                    this.Bridged += bridge ? 1 : 0;
                    this.Add(string.Create(
                        CultureInfo.InvariantCulture,
                        $"{x},{y} {roofed} {lit} {bridge} {_grid.IsSolidAt(x, y)} {_grid.Roofs.IsNoRoofAt(x, y)} {_grid.FiresAndTraps.IsNearCampfire(x, y, 3)} {_grid.IsRoomBoundaryAt(x, y)} {_grid.Roofs.SupportsRoofAt(x, y)} {there} {Describe(tile)}"));
                }
            }

            _beside.Clear();
            _grid.Roofs.CollectRoomsBeside(_random.NextInt(0, Side), _random.NextInt(0, Side), _beside);
            this.Add($"rooms {string.Join(' ', _beside.Order())}");
            this.Add($"placed {string.Join(' ', _grid.PlacedStructures.OrderBy(p => p.Key).Select(p => $"{p.Key}={Describe(p.Value)}"))}");
        }

        private static string Describe(in StructureTile tile) => string.Create(
            CultureInfo.InvariantCulture,
            $"{tile.Type}:{(int)tile.Connectivity}:{tile.DoorState}:{tile.CurrentDurability}");

        private void Add(string answer)
        {
            foreach (char c in answer)
            {
                this.Fingerprint = unchecked((this.Fingerprint ^ c) * 1099511628211UL);
            }
        }
    }
}
