// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Player.Inventory;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// One scripted stream of what the server says of the map: pieces, props, markers and chunks sent again, and what the
/// session shows after each step, held against a recording (prompt 315). A change of the recording is a change of what
/// the player sees.
/// </summary>
[Collection("GameText")]
public sealed class MapRecordedRunTests : IAsyncDisposable
{
    private const ulong Seed = 50501UL;

    private readonly StringBuilder _text = new();
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-map-run-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;
    private readonly ScriptedMap _server;
    private readonly List<(int X, int Y)> _watched = [];

    public MapRecordedRunTests()
    {
        _session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache });
        _server = new ScriptedMap();
    }

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    private IWorldInboxSink Sink => _session.Parts.Scene.Inbox;

    [Fact]
    public async Task TheRecordedMap_ShowsWhatItShowed()
    {
        _session.Feature<GameConfigSession>().Apply(Catalog());
        this.Markers();
        this.Pieces();
        this.Props();
        this.Refreshes();
        this.Requests();

        string recording = Path.Combine(
            RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "RecordedRun", "MapRecording.txt");
        string seen = _text.ToString();
        string recorded = File.Exists(recording) ? (await File.ReadAllTextAsync(recording).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (seen != recorded)
        {
            string actual = Path.Combine(Path.GetTempPath(), "carbon-map-run.actual.txt");
            await File.WriteAllTextAsync(actual, seen).ConfigureAwait(true);
            string[] then = recorded.Split('\n');
            string[] now = seen.Split('\n');
            int line = 0;
            while (line < then.Length && line < now.Length && then[line] == now[line])
            {
                line++;
            }

            seen.Should().Be(recorded, $"line {line + 1} is the first that differs; what was seen is in {actual}");
        }
    }

    // Every stage of a marker, a deconstruction, and a piece that comes where a frame stood.
    private void Markers()
    {
        this.Enter(new Vector2(16.5f, 16.5f));
        this.Watch(40, 5);
        this.Marker(40, 5, StructureKind.WoodWall, ConstructionStage.Blueprint, 0f);
        this.Seen("a blueprint");
        this.Preview(40, 5);
        this.Preview(41, 5);
        this.Preview(16, 16);
        this.Marker(40, 5, StructureKind.WoodWall, ConstructionStage.Frame, 0.5f);
        this.Seen("a frame");
        this.Marker(40, 5, StructureKind.WoodWall, ConstructionStage.Frame, 0.75f);
        this.Seen("a frame with more work");
        this.Piece(40, 5, StructureKind.WoodWall);
        this.Seen("a piece placed over the frame");
        this.Marker(40, 5, StructureKind.WoodWall, ConstructionStage.Removed, 0f);
        this.Seen("its site is gone");
        this.Marker(40, 5, StructureKind.WoodWall, ConstructionStage.Complete, 0.4f, deconstruction: true);
        this.Seen("it is being taken down");
        this.Marker(40, 5, StructureKind.WoodWall, ConstructionStage.Removed, 0f, deconstruction: true);
        this.Piece(40, 5, StructureKind.None);
        this.Seen("it is gone");
        this.Marker(63, 31, StructureKind.StoneWall, ConstructionStage.Blueprint, 0f);
        this.Seen("a wall's site at the corner of a chunk");
        this.Marker(63, 31, StructureKind.StoneWall, ConstructionStage.None, 0f);
        this.Seen("told that no site stands there");
        this.Marker(44, 8, StructureKind.Campfire, ConstructionStage.Blueprint, 0f);
        this.Seen("a site no wall turns towards");
    }

    // A piece placed, hit, repaired, opened, marked and gone: in the middle, at an edge and at the corner of a chunk.
    private void Pieces()
    {
        foreach ((string where, int x, int y) in new[] { ("in the middle", 48, 16), ("at an edge", 64, 16), ("at a corner", 95, 31) })
        {
            this.Watch(x, y);
            this.Piece(x, y, StructureKind.WoodDoor);
            this.Seen($"a door placed {where}");
            this.Piece(x, y, StructureKind.WoodDoor, damaged: true);
            this.Seen($"the door hit {where}");
            this.Piece(x, y, StructureKind.WoodDoor);
            this.Seen($"the door repaired {where}");
            this.Piece(x, y, StructureKind.WoodDoor, door: DoorState.Open);
            this.Seen($"the door opened {where}");
            this.Piece(x, y, StructureKind.WoodDoor, door: DoorState.Open, noRoof: true);
            this.Seen($"the tile marked open to the sky {where}");
            this.Piece(x, y, StructureKind.None, noRoof: true);
            this.Seen($"the door gone {where}, the mark stays");
            this.Piece(x, y, StructureKind.None);
            this.Seen($"the mark gone {where}");
        }

        this.Watch(52, 20);
        this.Piece(52, 20, StructureKind.RoofPillar);
        this.Seen("a support of a roof");
        this.Piece(52, 20, StructureKind.RoofPillar, damaged: true);
        this.Seen("the support hit");
        this.Piece(52, 20, StructureKind.None, damaged: true);
        this.Seen("the support destroyed");
    }

    // A tree hit, felled and grown again; a stone hit with too weak a tool, near and far.
    private void Props()
    {
        (int treeX, int treeY) = _server.Find(static p => MapProp.IsTree(p.Type) && p.HasCanopy && p.Destructibility.IsDestructible);
        (int stoneX, int stoneY) = _server.Find(static p => p.Category == PropCategory.Mineral && p.Destructibility.HarvestTier >= 2);
        this.Enter(new Vector2(treeX + 1.5f, treeY + 0.5f));
        this.Watch(treeX, treeY);
        this.Hold("wood_sword");
        float full = this.Durability(treeX, treeY);
        this.Prop(treeX, treeY, full - 5f, destroyed: false, TreeGrowthStage.Mature);
        this.Seen("a tree hit with a sword");
        this.Prop(treeX, treeY, 0f, destroyed: false, TreeGrowthStage.Stump);
        this.Seen("the tree felled");
        this.Prop(treeX, treeY, full, destroyed: false, TreeGrowthStage.Sapling);
        this.Seen("a sapling");
        this.Prop(treeX, treeY, full, destroyed: false, TreeGrowthStage.Mature);
        this.Seen("the tree grown again");

        this.Hold("wood_pickaxe");
        this.Enter(new Vector2(stoneX + 1.5f, stoneY + 0.5f));
        this.Watch(stoneX, stoneY);
        float stone = this.Durability(stoneX, stoneY);
        this.Prop(stoneX, stoneY, stone, destroyed: false, TreeGrowthStage.Mature);
        this.Seen("a stone hit with a weak tool, near");
        this.Enter(new Vector2(stoneX + 40.5f, stoneY + 0.5f));
        this.Prop(stoneX, stoneY, stone, destroyed: false, TreeGrowthStage.Mature);
        this.Seen("the same, far");
        this.Prop(stoneX, stoneY, 0f, destroyed: true, TreeGrowthStage.Mature);
        this.Seen("the stone broken");
    }

    // Chunks sent again: a site removed, a room opened, a long bridge and a chest.
    private void Refreshes()
    {
        this.Enter(new Vector2(5.5f, 70.5f));
        for (int x = 4; x <= 6; x++)
        {
            for (int y = 69; y <= 71; y++)
            {
                if (x != 5 || y != 70)
                {
                    _server.Place(x, y, StructureKind.WoodWall);
                    this.Watch(x, y);
                }
            }
        }

        _server.Place(5, 70, StructureKind.Campfire);
        this.Watch(5, 70);
        _server.Site(20, 70, StructureKind.WoodWall);
        this.Watch(20, 70);
        this.Refresh(0, 2);
        this.Seen("a room and a site come with their chunk");
        _server.Remove(6, 70);
        _server.RemoveSite(20, 70);
        this.Refresh(0, 2);
        this.Seen("the room is opened and the site is gone");
        _server.Place(6, 70, StructureKind.WoodWall);
        this.Refresh(0, 2);
        this.Seen("the room is closed again");
        for (int x = 28; x < 36; x++)
        {
            _server.Place(x, 80, StructureKind.WoodBridge);
        }

        this.Watch(31, 80);
        this.Watch(32, 80);
        this.Refresh(0, 2);
        this.Refresh(1, 2);
        this.Seen("a long bridge across two chunks");
        _server.Place(31, 95, StructureKind.WoodChest);
        this.Watch(31, 95);
        this.Refresh(0, 2);
        this.Seen("a chest at a corner");
        this.Refresh(0, 2);
        this.Seen("the same chunk once more");
    }

    // With no link the client asks for nothing.
    private void Requests()
    {
        this.Enter(new Vector2(48.5f, 17.5f));
        this.Watch(48, 16);
        this.Piece(48, 16, StructureKind.WoodWall);
        _ = _session.DrainAll();
        Vector2 aim = new(48.5f * _server.TileSize, 16.5f * _server.TileSize);
        this.Line($"demolish {_session.Building.TryDemolishStructure(aim)}");
        this.Line($"place {_session.Building.TryPlaceStructure(48, 18, StructureKind.WoodWall)}");
        this.Line($"batch {_session.Building.TryPlaceStructureBatch([(48, 18), (49, 18)], StructureKind.WoodWall)}");
        this.Line($"door {_session.Building.TryToggleDoor(48, 16)}");
        this.Line($"repair {_session.Building.TryRepairStructure(48, 16)}");
        this.Line($"uninstall {_session.Building.TryUninstallStructure(48, 16)}");
        this.Line($"roof {_session.Building.TryToggleNoRoof(48, 16, noRoof: true)}");
        this.Line($"trust {_session.Building.TryUpdateBuildPermission("bea", allow: true)}");
        this.Seen("every request without a link");
    }

    private void Enter(Vector2 tile)
    {
        this.Sink.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "overworld",
            worldKind: WorldKind.Overworld,
            generatorKind: "procedural",
            worldSeed: Seed,
            frequency: ProceduralWorldGenerator.DefaultFrequency,
            position: tile * _server.TileSize));
        _ = _session.DrainAll();
        _watched.Clear();
    }

    private void Watch(int x, int y) => _watched.Add((x, y));

    private void Marker(int x, int y, StructureKind kind, ConstructionStage stage, float progress, bool deconstruction = false) =>
        this.Sink.ApplyConstructionMarker(new ConstructionMarker(x, y, 1, 1, kind, StructureRotation.North, stage, progress, deconstruction));

    private void Piece(int x, int y, StructureKind kind, DoorState door = default, bool damaged = false, bool noRoof = false) =>
        this.Sink.ApplyMapStructureChanged(WorldInboxEvent.ForStructureChanged(x, y, (byte)kind, (byte)door, damaged, noRoof));

    private void Prop(int x, int y, float durability, bool destroyed, TreeGrowthStage stage) =>
        this.Sink.ApplyMapPropChanged(WorldInboxEvent.ForPropChanged(x, y, durability, destroyed, stage));

    private void Preview(int x, int y)
    {
        BuildOutcomeCode code = _session.PreviewPlacement(x, y, StructureKind.WoodWall, StructureRotation.North, out int width, out int height);
        this.Line(string.Create(CultureInfo.InvariantCulture, $"preview {x} {y}: {code} {width}x{height}"));
    }

    private float Durability(int x, int y)
    {
        _session.ChunkWorld.Props.TryGetPropAt(x, y, out MapProp prop).Should().BeTrue("the generator put a prop here");
        return prop.Destructibility.CurrentDurability;
    }

    private void Hold(string code)
    {
        using InventorySlotChangedEvent packet = new()
        {
            Slot = new ItemSlotWire
            {
                SlotIndex = 0,
                Stack = new ItemStackWire { ItemId = (ushort)_session.Items.Rules.ItemCatalog.ResolveId(code), Quantity = 1, Durability = 100f },
            },
        };
        _session.Feature<InventorySession>().OnSlotChanged(packet);
    }

    private void Refresh(int chunkX, int chunkY) => this.Sink.ImportRefreshedChunkLocked(_server.Delta(chunkX, chunkY));

    private void Line(string text) => _ = _text.Append(text).Append('\n');

    private void Seen(string step)
    {
        this.Line("== " + step);
        List<ConstructionMarker> markers = [];
        _session.CopyConstructionMarkers(markers);
        foreach (ConstructionMarker m in markers.OrderBy(static m => (m.AnchorY, m.AnchorX, m.IsDeconstruction)))
        {
            this.Line(string.Create(CultureInfo.InvariantCulture,
                $"marker {m.AnchorX} {m.AnchorY} {m.Type} {m.Stage} {m.Progress:0.##}{(m.IsDeconstruction ? " down" : string.Empty)}"));
        }

        ChunkWorld2D world = _session.ChunkWorld;
        foreach ((int x, int y) in _watched.Distinct())
        {
            string tile = world.Buildings.TryGetStructure(x, y, out StructureTile s) && s.IsOccupied ? $"{s.Type} {s.DoorState}" : "bare";
            string site = world.SiteBook.TryGetSiteAt(x, y, out _, out _, out ConstructionSite? there) ? $" site {there.Type} {there.Stage}" : string.Empty;
            string prop = world.Props.TryGetPropAt(x, y, out MapProp p) && p.Type != MapPropKind.None
                ? string.Create(CultureInfo.InvariantCulture, $" prop {p.Type} {p.Destructibility.CurrentDurability:0.##} {p.GrowthStage}")
                : string.Empty;
            this.Line($"tile {x} {y}: {tile}{(world.Buildings.Roofs.IsNoRoofAt(x, y) ? " open to sky" : string.Empty)}{site}{prop}");
        }

        this.Line($"cosiness {_session.LocalPlayerCosinessLevel}");
        foreach (string line in _session.DrainAll())
        {
            this.Line(line);
        }
    }

    private static ConfigCatalog Catalog()
    {
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["structures", "status_effects", "items", "recipes", "enhancement", "repair", "food", "needs"])
        {
            byte[] utf8 = File.ReadAllBytes(RepositoryPaths.ConfigFile(name + ".json"));
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1U, utf8));
        }

        return new ConfigCatalog(1U, [.. entries]);
    }
}
