// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// Placing and finishing pieces: every refusal a request can give, one order, a drag and from the hand; full queues;
/// frames left, taken up again, held up and repriced; an upgrade by a guest; kits; a piece over four chunks.
/// </summary>
internal sealed class BuildScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Mason = 3001UL;
    private const ulong Guest = 3002UL;
    private const ulong Passer = 3003UL;
    private const ulong Bare = 3004UL;
    private const int Width = 34;
    private const int Height = 14;

    private readonly BuildYard _yard = new(text, clock, economy, scene: 7);
    private CharacterRecord _mason = null!;
    private CharacterRecord _guest = null!;
    private CharacterRecord _passer = null!;
    private int _x;
    private int _y;

    public async Task PlayAsync(ICollection<string> marks)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        await _yard.OpenAsync(stores).ConfigureAwait(false);
        _mason = await _yard.CreateAsync(
            "Mason", creative: false,
            ("wood_hammer", 1), ("wood_log", 99), ("stone_chunk", 99), ("cloth", 20), ("silk_thread", 10), ("snowman", 3), ("christmas_tree", 3))
            .ConfigureAwait(false);
        _guest = await _yard.CreateAsync("Friend", creative: false, ("iron_hammer", 1), ("stone_chunk", 40), ("wood_log", 20)).ConfigureAwait(false);
        _passer = await _yard.CreateAsync("Passing", creative: false, ("wood_hammer", 1), ("wood_log", 20)).ConfigureAwait(false);
        CharacterRecord bare = await _yard.CreateAsync("Empty", creative: false).ConfigureAwait(false);

        (int sx, int sy) = _yard.Spawn();
        (_x, _y) = _yard.Open(sx - 8, sy + 12, Width, Height);
        _yard.Grant(_mason, _guest);
        await _yard.EnterAsync(Mason, _mason).ConfigureAwait(false);
        await _yard.EnterAsync(Guest, _guest).ConfigureAwait(false);
        await _yard.EnterAsync(Passer, _passer).ConfigureAwait(false);
        await _yard.EnterAsync(Bare, bare).ConfigureAwait(false);
        _yard.Stand(Guest, _x + 1, _y + 12);
        _yard.Stand(Passer, _x + 2, _y + 12);
        _yard.Stand(Bare, _x + 3, _y + 12);
        _yard.Plain(_x, _y, Width, Height);

        this.Refusals();
        this.Frames();
        this.HeldWork();
        this.Upgrade();
        this.Kits();
        this.FullQueue();
        await this.RepriceAsync().ConfigureAwait(false);
        this.FourCorners();
        this.State("end of building");
        await _yard.WriteStoreAsync().ConfigureAwait(false);

        foreach (string mark in (string[])["build one", "build drag", "build hand", "yard site", "end of building"])
        {
            marks.Add(mark);
        }
    }

    private void State(string label)
    {
        _yard.Tiles(label, _x, _y, Width, Height);
        _yard.Bags(Mason, Guest);
        _yard.Ground(label);
    }

    private void One(ulong who, int x, int y, StructureKind kind, StructureRotation rotation = StructureRotation.North, bool tool = false) =>
        text.Note("build one", who, x - _x, y - _y, kind, rotation, _yard.World.TryPlaceStructure(who, x, y, kind, rotation, tool));

    private void Drag(ulong who, StructureKind kind, bool tool, params (int X, int Y)[] tiles) =>
        text.Note("build drag", who, kind, tiles.Length, _yard.World.TryPlaceStructureBatch(who, tiles, kind, StructureRotation.North, tool));

    // The primary action with a kit in the selected slot.
    private void Hand(ulong who, byte slot, int x, int y)
    {
        text.Note("build hand select", who, slot, _yard.World.TrySelectHotbarSlot(who, slot));
        _yard.Pass(1);
        _yard.Swing(who, slot, x, y);
        text.Note("build hand", who, x - _x, y - _y);
    }

    // Stands the mason on row 3 and asks for what the rules refuse, each of the three ways.
    private void Refusals()
    {
        int x = _x + 3;
        int y = _y + 3;
        _yard.Stand(Mason, x, y);
        this.One(Mason, x + 1, y, StructureKind.None);
        this.One(9999UL, x + 1, y, StructureKind.WoodWall);
        this.One(Bare, _x + 4, _y + 12, StructureKind.WoodWall, tool: true);
        this.One(Mason, x + 25, y, StructureKind.WoodWall);
        this.One(Mason, x + 6, y, StructureKind.WoodWall);
        this.One(Mason, x + 1, y, StructureKind.CaveExit);
        this.One(Mason, x + 1, y, StructureKind.WoodWall, StructureRotation.East);
        _yard.Lay(x + 1, y - 1, BiomeKind.ShallowWater);
        _yard.Lay(x + 2, y - 1, BiomeKind.LushPlains, height: 1);
        _yard.Lay(x + 3, y - 1, BiomeKind.BeachSand);
        this.One(Mason, x + 1, y - 1, StructureKind.WoodWall);
        this.One(Mason, x + 2, y - 1, StructureKind.WoodWall);
        this.One(Mason, x + 3, y - 1, StructureKind.RoofPillar);
        this.One(Mason, x + 3, y - 1, StructureKind.WoodWall);
        this.One(Mason, x + 2, y, StructureKind.Stove);
        this.One(Mason, x + 2, y, StructureKind.WoodDoor);
        this.One(Guest, x, y, StructureKind.WoodWall);
        this.One(Mason, x, y, StructureKind.WoodWall);
        _yard.World.Chunks.SiteBook.TryGetSiteAt(x + 1, y + 1, out _, out _, out _);
        _yard.Own(_passer, x - 1, y, StructureKind.WoodWall);
        this.One(Mason, x - 1, y, StructureKind.WoodWall);
        this.One(Mason, x - 1, y, StructureKind.StoneWall);
        _yard.Own(_passer, x - 1, y + 1, StructureKind.WoodFloor);
        this.One(Mason, x - 1, y + 1, StructureKind.WoodWall);
        _yard.World.Chunks.Records.TryGetRecord(x - 1, y, out StructureRecord passers);
        _yard.World.Chunks.Records.SetRecord(x - 1, y, passers with { OwnerId = StructureOwners.Village });
        this.One(Mason, x - 1, y, StructureKind.StoneWall);
        _yard.World.Chunks.Records.SetRecord(x - 1, y, passers);
        this.One(Mason, x + 1, y + 1, StructureKind.WoodFloor);
        this.One(Mason, x + 1, y + 1, StructureKind.WoodWall);

        this.Drag(Mason, StructureKind.None, tool: false, (x, y + 2));
        this.Drag(Mason, StructureKind.WoodWall, tool: false);
        this.Drag(Mason, StructureKind.WoodWall, tool: false, [.. Enumerable.Range(0, 33).Select(i => (x + (i % 4), y + 2))]);
        this.Drag(9999UL, StructureKind.WoodWall, tool: false, (x, y + 2));
        this.Drag(Bare, StructureKind.WoodWall, tool: true, (_x + 4, _y + 12), (_x + 5, _y + 12));
        this.Drag(Mason, StructureKind.WoodWall, tool: false, (x + 25, y), (x - 1, y));
        this.Drag(Mason, StructureKind.WoodWall, tool: false, (x - 1, y), (x + 25, y));
        this.Drag(Mason, StructureKind.CaveExit, tool: false, (x + 1, y + 2), (x + 2, y + 2));
        this.Drag(Mason, StructureKind.WoodWall, tool: false, (x + 1, y - 1), (x + 2, y - 1), (x + 3, y + 2), (x + 30, y));

        this.Hand(Mason, 5, x + 25, y);
        this.Hand(Mason, 5, x - 1, y);
        this.Hand(Mason, 6, x + 1, y - 1);
        this.Hand(Passer, 0, x + 1, y + 2);
        _yard.Pass(8);
        this.State("refusals");
    }

    // A frame is left, walked away from and taken up again by the builder and by a guest.
    private void Frames()
    {
        int x = _x + 9;
        int y = _y + 3;
        _yard.Stand(Mason, x, y);
        _yard.Own(_mason, x + 1, y + 1, StructureKind.WoodFloor);
        this.One(Mason, x + 1, y, StructureKind.WoodWall);
        _yard.Stage.Step(10);
        this.One(Mason, x + 1, y + 1, StructureKind.WoodWall);
        _yard.Stage.Step(10);
        _yard.Stand(Mason, x - 6, y);
        _yard.Pass(3);
        this.State("left");
        _yard.Stand(Mason, x, y);
        _yard.Pass(1);
        this.One(Mason, x + 1, y, StructureKind.WoodWall, tool: true);
        _yard.Pass(4);
        this.One(Mason, x - 1, y, StructureKind.WoodWall);
        _yard.Stage.Step(5);
        text.Note("cancel", _yard.World.TryDemolishStructure(Mason, x - 1, y));
        _yard.Pass(1);
        this.State("taken up");
    }

    // Work held by missing material, by a weak tool, by distance and by a body in the frame.
    private void HeldWork()
    {
        int x = _x + 15;
        int y = _y + 3;
        _yard.Stand(Guest, x, y);
        _yard.Stand(Mason, x - 2, y);
        this.One(Mason, x + 1, y, StructureKind.RoofPillar);
        this.One(Mason, x - 1, y + 1, StructureKind.StoneWall);
        _yard.Pass(4);
        this.One(Guest, x + 2, y, StructureKind.MetalWall);
        _yard.Pass(3);
        this.One(Mason, x - 2, y + 1, StructureKind.RoofPillar);
        this.One(Mason, x - 3, y + 1, StructureKind.RoofPillar);
        this.One(Mason, x - 4, y + 1, StructureKind.RoofPillar);
        _yard.Pass(12);
        this.State("held by tool and material");

        _yard.Stand(Mason, x - 2, y);
        this.One(Mason, x - 2, y - 1, StructureKind.WoodWall);
        _yard.Stage.Step(5);
        _yard.Stand(Passer, x - 2, y - 1);
        _yard.Pass(3);
        this.State("held by a body");
        _yard.Stand(Passer, _x + 2, _y + 12);
        _yard.Pass(3);
        _yard.Stand(Guest, _x + 1, _y + 12);
        this.State("body gone");
    }

    private void Upgrade()
    {
        int x = _x + 20;
        int y = _y + 3;
        _yard.Stand(Guest, x, y);
        _yard.Own(_mason, x + 1, y, StructureKind.WoodWall);
        _yard.Own(_mason, x + 1, y + 1, StructureKind.WoodFloor);
        _yard.Own(_mason, x + 1, y + 1, StructureKind.WoodWall);
        this.One(Guest, x + 1, y, StructureKind.StoneWall);
        _yard.Pass(5);
        this.One(Guest, x + 1, y + 1, StructureKind.SandstoneWall);
        _yard.Pass(5);
        this.State("upgraded by a guest");
        _yard.Stand(Guest, _x + 1, _y + 12);
    }

    // A kit put up by hand and by a tool order, and packed up again.
    private void Kits()
    {
        int x = _x + 24;
        int y = _y + 3;
        _yard.Stand(Mason, x, y);
        this.Hand(Mason, 5, x + 1, y);
        _yard.Pass(3);
        this.Hand(Mason, 6, x + 2, y);
        _yard.Pass(4);
        this.State("kits up");
        _yard.Stand(Mason, x, y);
        text.Note("pack up", _yard.World.TryUninstallStructure(Mason, x + 1, y), _yard.World.TryUninstallStructure(Mason, x + 3, y));
        _yard.Pass(1);
        text.Note("pack up", _yard.World.TryUninstallStructure(Mason, x + 2, y), _yard.World.TryUninstallStructure(Mason, x + 2, y));
        _yard.Pass(1);
        this.State("kits packed up");
    }

    // Thirty-two in a drag, then one more and one more, and a second drag into the full queue.
    private void FullQueue()
    {
        int x = _x + 6;
        int y = _y + 9;
        _yard.Stand(Mason, x + 3, y);
        _yard.Own(_mason, x + 3, y + 3, StructureKind.WoodWall);
        this.Drag(Mason, StructureKind.PlankDeck, tool: false, [.. Enumerable.Range(0, 32).Select(i => (x + (i % 8), y - 2 + (i / 8)))]);
        this.One(Mason, x, y + 2, StructureKind.PlankDeck);
        this.One(Mason, x + 1, y + 2, StructureKind.PlankDeck);
        this.Drag(Mason, StructureKind.PlankDeck, tool: false, (x + 2, y + 2), (x + 3, y + 2), (x, y - 2));
        this.Hand(Mason, 5, x + 4, y + 2);
        text.Note("repair against a full queue", _yard.World.TryRepairStructure(Mason, x + 3, y + 3));
        text.Note("demolish against a full queue", _yard.World.TryDemolishStructure(Mason, x + 3, y + 3));
        text.Note("cancel in a full queue", _yard.World.TryDemolishStructure(Mason, x + 7, y + 1));
        this.State("full queue");
        _yard.Pass(20);
        this.State("queue worked off");
    }

    // A frame with a delivery, the world stopped, and the piece costing something else when it starts again.
    private async Task RepriceAsync()
    {
        int x = _x + 27;
        int y = _y + 8;
        _yard.Stand(Mason, x, y);
        this.One(Mason, x + 1, y, StructureKind.WoodBridge);
        this.One(Mason, x + 1, y + 1, StructureKind.RoofPillar);
        _yard.Stage.Step(3);
        await _yard.World.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        foreach (ulong who in (ulong[])[Mason, Guest, Passer, Bare])
        {
            text.Note("leave", who, _yard.World.LeaveWorld(who));
        }

        _yard.Stage.Step(2);
        StructureCatalog shipped = _yard.Catalog;
        _yard.Catalog = Repriced("roof_pillar", "wood_log", 2);
        await _yard.RestartAsync().ConfigureAwait(false);
        this.State("open frames after a restart");
        await _yard.EnterAsync(Mason, _mason).ConfigureAwait(false);
        _yard.Stand(Mason, x, y);
        this.One(Mason, x + 1, y, StructureKind.WoodBridge);
        this.One(Mason, x + 1, y + 1, StructureKind.RoofPillar);
        _yard.Pass(8);
        this.State("repriced");
        _yard.Catalog = shipped;
    }

    // A two by two rug whose tiles lie in four chunks, built, damaged and taken down.
    private void FourCorners()
    {
        const int Size = Chunk2D.Size;
        int cx = ((_x / Size) + 1) * Size;
        int cy = ((_y / Size) + 1) * Size;
        (int sx, int sy) = _yard.Open(cx - 3, cy - 1, 7, 3);
        int top = sy == cy - 1 ? cy - 1 : sy;
        _yard.Stand(Mason, sx, top);
        this.One(Mason, sx + 2, top, StructureKind.RugLarge);
        _yard.Pass(4);
        _yard.Tiles("over four chunks", sx, top, 7, 3);
        _yard.Stand(Mason, sx, top);
        text.Note("pack up", _yard.World.TryUninstallStructure(Mason, sx + 3, top + 1));
        _yard.Pass(1);
        _yard.Tiles("over four chunks packed", sx, top, 7, 3);
        _yard.Bags(Mason);
    }

    // The shipped catalog with one piece costing something else, checked so the scene cannot go back to proving a restart.
    private static StructureCatalog Repriced(string id, string item, int quantity)
    {
        JsonNode config = JsonNode.Parse(ReadCatalog())!;
        JsonNode piece = config["structures"]!.AsArray().Single(one => (string?)one!["id"] == id)!;
        piece["cost"] = new JsonArray(new JsonObject { ["item"] = item, ["qty"] = quantity });
        StructureCatalog repriced = StructureCatalog.Parse(config.ToJsonString());

        StructureKind kind = System.Enum.Parse<StructureKind>((string)piece["type"]!);
        repriced.TryGet(kind, out StructureDefinition changed).Should().BeTrue();
        StructureCatalog.LoadEmbedded().TryGet(kind, out StructureDefinition shipped).Should().BeTrue();
        changed.Cost.Should().NotEqual(shipped.Cost, "the frame must cost something else after the restart");
        return repriced;
    }

    private static string ReadCatalog()
    {
        using System.IO.Stream stream = typeof(StructureCatalog).Assembly.GetManifestResourceStream(
            typeof(StructureCatalog).Assembly.GetManifestResourceNames().Single(n => n.EndsWith("structures.json", System.StringComparison.Ordinal)))!;
        using System.IO.StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
