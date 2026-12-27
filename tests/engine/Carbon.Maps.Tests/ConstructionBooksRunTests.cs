// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// A run from a seed over sites and records: put, changed, removed, taken from a server and imported with whole chunks,
/// across chunk borders and with changing owners. After each change it writes what the callbacks heard and what is
/// answered about the changed tile, and every so often about every tile and owner. The number pins those answers.
/// </summary>
public sealed class ConstructionBooksRunTests
{
    [Fact]
    public void SeededRun_AnswersAndCallbacksOfSitesAndRecords_AreStable()
    {
        Run run = new(seed: 332UL);

        run.Execute(steps: 6000);

        run.Found.Should().BePositive("a run that never finds an owner's piece pins nothing about the owner index");
        run.Covered.Should().BePositive("a run that never finds a site pins nothing about reservations");
        run.Fingerprint.Should().Be(10059394011506904653UL);
    }

    private sealed class Run
    {
        // Tiles 16 to 47 lie in four chunks of 32.
        private const int Low = 16;
        private const int High = 48;

        private static readonly ulong[] s_owners = [0UL, 1UL, 2UL, 3UL, StructureOwners.Village];
        private static readonly StructureKind[] s_kinds = [StructureKind.WoodWall, StructureKind.Campfire, StructureKind.WoodChest, StructureKind.None];

        private readonly BuildingGrid _grid = new(TestStructures.Shipped, PieceListeners.None);
        private readonly SiteBook _sites;
        private readonly RecordBook _records;
        private readonly List<(int TileX, int TileY)> _anchors = [];
        private DeterministicRandom _random;

        public Run(ulong seed)
        {
            _random = new DeterministicRandom(seed);
            _sites = new SiteBook((x, y, site) => this.Write("site", x, y, Describe(site), this.Reserved(x, y)));
            _records = new RecordBook(
                (x, y, record) => this.Write("record", x, y, record?.ToString() ?? "-", _records!.Count),
                (x, y, floor) => this.Write("floor", x, y, floor));
        }

        public ulong Fingerprint { get; private set; } = 14695981039346656037UL;

        public int Found { get; private set; }

        public int Covered { get; private set; }

        public void Execute(int steps)
        {
            for (int step = 0; step < steps; step++)
            {
                int x = _random.NextInt(Low, High);
                int y = _random.NextInt(Low, High);
                this.Act(_random.NextInt(0, 12), x, y);
                this.Observe(x, y);
                if (step % 200 == 0)
                {
                    this.ObserveEverything();
                }
            }

            this.ObserveEverything();
        }

        private void Act(int action, int x, int y)
        {
            switch (action)
            {
                case 0:
                case 1:
                    _sites.AddSite(this.NextSite(x, y));
                    break;
                case 2:
                    if (_sites.TryGetSiteAt(x, y, out int ax, out int ay, out ConstructionSite there))
                    {
                        there.WorkDone += 1f;
                        _sites.NotifySiteChanged(ax, ay, there);
                    }

                    break;
                case 3:
                    this.Write("removeSite", _sites.RemoveSite(x, y));
                    break;
                case 4:
                case 5:
                    _records.SetRecord(x, y, this.NextRecord());
                    _grid.ForcePlaceStructure(x, y, s_kinds[_random.NextInt(0, s_kinds.Length)]);
                    break;
                case 6:
                    _records.RemoveRecord(x, y);
                    break;
                case 7:
                    _sites.ImportSite(
                        StructureKind.WoodWall, StructureRotation.East, this.NextFootprint(x, y),
                        _random.NextInt(0, 2) == 0 ? ConstructionStage.Blueprint : ConstructionStage.Frame, _random.NextInt(0, 9));
                    break;
                case 8:
                    this.Write("forgetSite", _sites.ForgetSite(x, y));
                    break;
                case 9:
                    if (_random.NextInt(0, 6) == 0)
                    {
                        this.ImportChunk(x / Chunk2D.Size, y / Chunk2D.Size);
                    }

                    break;
                case 10:
                    _records.RemoveRecord(x, y);
                    _ = _grid.TryDemolishStructure(x, y);
                    break;
                default:
                    _records.SetRecord(x, y, this.NextRecord() with { AnchorOffsetX = 0, AnchorOffsetY = 0 });
                    _grid.ForcePlaceStructure(x, y, StructureKind.WoodChest);
                    break;
            }
        }

        private void ImportChunk(int chunkX, int chunkY)
        {
            Dictionary<int, ConstructionSite> sites = new();
            Dictionary<int, StructureRecord> records = new();
            int count = _random.NextInt(0, 3) * 6;
            for (int i = 0; i < count; i++)
            {
                int lx = _random.NextInt(0, Chunk2D.Size);
                int ly = _random.NextInt(0, Chunk2D.Size);
                if (i % 2 == 0)
                {
                    sites[(ly * Chunk2D.Size) + lx] = this.NextSite((chunkX * Chunk2D.Size) + lx, (chunkY * Chunk2D.Size) + ly);
                }
                else
                {
                    records[(ly * Chunk2D.Size) + lx] = this.NextRecord();
                }
            }

            _sites.ApplyChunk(chunkX, chunkY, sites);
            _records.ApplyChunk(chunkX, chunkY, records);
            this.Write("imported", chunkX, chunkY, sites.Count, records.Count);
        }

        private ConstructionSite NextSite(int x, int y) => new(
            StructureKind.WoodWall, StructureRotation.North, s_owners[_random.NextInt(0, s_owners.Length)], this.NextFootprint(x, y));

        private Footprint NextFootprint(int x, int y) => new(x, y, _random.NextInt(1, 4), _random.NextInt(1, 3));

        private StructureRecord NextRecord() => new(
            s_owners[_random.NextInt(0, s_owners.Length)],
            (byte)(_random.NextInt(0, 4) == 0 ? 1 : 0),
            (byte)(_random.NextInt(0, 4) == 0 ? 1 : 0),
            StructureRotation.North,
            _random.NextInt(0, 3) == 0 ? StructureKind.WoodBridge : StructureKind.None);

        private bool Reserved(int x, int y) => _sites.IsReserved(x, y);

        private void Observe(int x, int y)
        {
            string site = "-";
            if (_sites.TryGetSiteAt(x, y, out int ax, out int ay, out ConstructionSite there))
            {
                this.Covered++;
                site = $"{ax},{ay} {Describe(there)}";
            }

            string record = _records.TryGetRecord(x, y, out StructureRecord found) ? found.ToString() : "-";
            this.Write("observe", x, y, site, this.Reserved(x, y), record, _records.IsOwnedBy(x, y, 1UL), _sites.Count, _records.Count);
        }

        private void ObserveEverything()
        {
            for (int y = Low; y < High; y++)
            {
                for (int x = Low; x < High; x++)
                {
                    this.Observe(x, y);
                }
            }

            foreach (ulong owner in s_owners)
            {
                this.Write("unpaid", owner, _sites.CountUnpaidSites(owner));
                foreach (StructureKind kind in s_kinds)
                {
                    bool any = _records.TryFindLowestOwnedAnchor(owner, _grid, kind, out int lx, out int ly);
                    _anchors.Clear();
                    _records.CollectOwnedAnchors(owner, _grid, kind, _anchors);
                    this.Found += _anchors.Count;
                    this.Write("owned", owner, kind, any, lx, ly, string.Join(' ', _anchors.Select(a => $"{a.TileX},{a.TileY}")));
                }
            }
        }

        private static string Describe(ConstructionSite? site) => site is null
            ? "-"
            : $"{site.Type}:{site.Rotation}:{site.OwnerId}:{site.Footprint}:{site.Stage}:{site.WorkDone.ToString(CultureInfo.InvariantCulture)}";

        private void Write(params object[] values)
        {
            foreach (char c in string.Join('|', values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture))))
            {
                this.Fingerprint = unchecked((this.Fingerprint ^ c) * 1099511628211UL);
            }
        }
    }
}
