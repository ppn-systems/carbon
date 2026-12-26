// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// What happens to pieces that stand: containers and a farm torn down, blows of the owner, a stranger, a walled-in player
/// and monsters, a raid over a locked ruin and its rebuilding, creative building and clearing, and doors.
/// </summary>
internal sealed class UpkeepScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Owner = 3101UL;
    private const ulong Stranger = 3102UL;
    private const ulong Maker = 3103UL;
    private const int Width = 34;
    private const int Height = 10;

    private readonly BuildYard _yard = new(text, clock, economy, scene: 8);
    private CharacterRecord _owner = null!;
    private int _x;
    private int _y;

    public async Task PlayAsync(ICollection<string> marks)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        await _yard.OpenAsync(stores).ConfigureAwait(false);
        _owner = await _yard.CreateAsync(
            "Keeper", creative: false,
            ("war_horn", 2), ("iron_axe", 1), ("wood_hammer", 1), ("wood_log", 60), ("stone_chunk", 40), ("iron_ingot", 10),
            ("rope", 4), ("wheat_seed", 5), ("hoe", 1)).ConfigureAwait(false);
        CharacterRecord stranger = await _yard.CreateAsync("Intruder", creative: false, ("iron_axe", 1)).ConfigureAwait(false);
        CharacterRecord maker = await _yard.CreateAsync("Creator", creative: true).ConfigureAwait(false);

        (int sx, int sy) = _yard.Spawn();
        (_x, _y) = _yard.Open(sx - 8, sy + 12, Width, Height);
        await _yard.EnterAsync(Owner, _owner).ConfigureAwait(false);
        await _yard.EnterAsync(Stranger, stranger).ConfigureAwait(false);
        await _yard.EnterAsync(Maker, maker).ConfigureAwait(false);
        _yard.Stand(Stranger, _x + 1, _y + 8);
        _yard.Stand(Maker, _x + 2, _y + 8);
        _yard.Plain(_x, _y, Width, Height);

        this.TearDownContainers();
        await this.TearDownTheFarmAsync().ConfigureAwait(false);
        this.Blows();
        this.HeldPrisoner();
        this.Creative();
        this.Doors();
        this.Raid();
        this.State("end of upkeep");
        await _yard.WriteStoreAsync().ConfigureAwait(false);

        foreach (string mark in (string[])["yard ground", "yard plot", "yard tile", "Phase=Won", "upkeep locked", "upkeep door"])
        {
            marks.Add(mark);
        }
    }

    private void State(string label)
    {
        _yard.Tiles(label, _x, _y, Width, Height);
        _yard.Bags(Owner, Stranger, Maker);
        _yard.Ground(label);
    }

    private void Fill(int x, int y)
    {
        _yard.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta);
        ChestState chest = new();
        chest.SetSlot(0, new StoredItemSlot((ushort)economy.ItemRules.ItemCatalog.ResolveId("wood_log"), 9));
        delta!.Contents.SetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), chest);
    }

    private void Light(int x, int y)
    {
        _yard.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta);
        FurnaceState furnace = new()
        {
            InputItemId = (ushort)economy.ItemRules.ItemCatalog.ResolveId("copper_ore"),
            InputCount = 6,
            FuelItemId = (ushort)economy.ItemRules.ItemCatalog.ResolveId("coal"),
            FuelCount = 3,
        };
        delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in furnace);
        _yard.World.FurnaceRebuild.RebuildLocked();
    }

    private void TearDownContainers()
    {
        int x = _x + 3;
        int y = _y + 3;
        _yard.Stand(Owner, x, y);
        _yard.Own(_owner, x + 1, y, StructureKind.WoodChest);
        _yard.Own(_owner, x - 1, y, StructureKind.Furnace);
        this.Fill(x + 1, y);
        this.Light(x - 1, y);
        _yard.Pass(7);
        this.State("containers stand");
        text.Note("upkeep take down chest", _yard.World.TryDemolishStructure(Owner, x + 1, y));
        _yard.Pass(3);
        text.Note("upkeep take down furnace", _yard.World.TryDemolishStructure(Owner, x - 1, y));
        _yard.Pass(3);
        this.State("containers gone");
    }

    private async Task TearDownTheFarmAsync()
    {
        int x = _x + 8;
        int y = _y + 3;
        _yard.Stand(Owner, x, y);
        _yard.Own(_owner, x + 1, y, StructureKind.FarmPlot);
        _yard.Own(_owner, x + 2, y, StructureKind.Sprinkler);
        text.Note("upkeep seed", _yard.World.TrySelectHotbarSlot(Owner, 7));
        _yard.Pass(1);
        text.Note("upkeep plant", _yard.World.TryFarmAction(Owner, Carbon.Contracts.Maps.FarmActionKind.Plant, x + 1, y));
        _yard.Pass(2);
        this.State("farm stands");
        await _yard.WritePlotsAsync("farm stands").ConfigureAwait(false);
        text.Note("upkeep take down sprinkler", _yard.World.TryDemolishStructure(Owner, x + 2, y));
        _yard.Pass(2);
        text.Note("upkeep take down plot", _yard.World.TryDemolishStructure(Owner, x + 1, y));
        _yard.Pass(2);
        this.State("farm gone");
        await _yard.WritePlotsAsync("farm gone").ConfigureAwait(false);
    }

    private void Blows()
    {
        int x = _x + 13;
        int y = _y + 3;
        _yard.Stand(Owner, x, y);
        _yard.Stand(Stranger, x, y + 1);
        _yard.Own(_owner, x + 1, y, StructureKind.WoodFloor);
        _yard.Own(_owner, x + 1, y, StructureKind.WoodWall);
        _yard.Own(_owner, x + 1, y + 1, StructureKind.SpikeTrap);
        _yard.Own(_owner, x - 1, y, StructureKind.StoneWall);
        text.Note("upkeep axe", _yard.World.TrySelectHotbarSlot(Stranger, 0), _yard.World.TrySelectHotbarSlot(Owner, 1));
        _yard.Pass(1);
        _yard.Swing(Stranger, 0, x + 1, y);
        _yard.Swing(Owner, 1, x + 1, y);
        text.Note("repair", _yard.World.TryRepairStructure(Owner, x + 1, y));
        _yard.Pass(3);
        _yard.Swing(Owner, 1, x - 1, y);
        text.Note("upkeep monster", _yard.World.Building.DamageStructureFromMonster(x - 1, y, 120f));
        text.Note("upkeep monster", _yard.World.Building.DamageStructureFromMonster(x + 1, y + 1, 20f));
        _yard.Pass(1);
        for (int i = 0; i < 12 && _yard.World.Chunks.Construction.TryGetRecord(x + 1, y, out StructureRecord record) && record.FloorBeneath != StructureKind.None; i++)
        {
            _yard.Swing(Owner, 1, x + 1, y);
        }

        for (int i = 0; i < 6; i++)
        {
            text.Note("upkeep monster", _yard.World.Building.DamageStructureFromMonster(x - 1, y, 90f));
        }

        text.Note("upkeep monster", _yard.World.Building.DamageStructureFromMonster(x + 1, y + 1, 500f));
        _yard.Pass(2);
        this.State("blows");
    }

    // The stranger stands inside a ring of the owner's walls and may break the ring, not what stands beyond it.
    private void HeldPrisoner()
    {
        int x = _x + 18;
        int y = _y + 4;
        _yard.Stand(Stranger, x, y);
        for (int dx = -1; dx <= 1; dx++)
        {
            _yard.Own(_owner, x + dx, y - 1, StructureKind.WoodWall);
            _yard.Own(_owner, x + dx, y + 1, StructureKind.WoodWall);
        }

        _yard.Own(_owner, x - 1, y, StructureKind.WoodWall);
        _yard.Own(_owner, x + 1, y, StructureKind.WoodWall);
        _yard.Own(_owner, x + 3, y, StructureKind.WoodWall);
        _yard.Swing(Stranger, 0, x + 1, y);
        _yard.Stand(Stranger, x + 2, y);
        _yard.Swing(Stranger, 0, x + 3, y);
        _yard.Stand(Owner, x + 2, y + 2);
        text.Note("upkeep no roof", _yard.World.TryToggleNoRoof(Stranger, x + 1, y, noRoof: true));
        text.Note("upkeep no roof", _yard.World.TryToggleNoRoof(Owner, x + 1, y, noRoof: true));
        text.Note("upkeep no roof", _yard.World.TryToggleNoRoof(Owner, x + 2, y + 1, noRoof: true));
        _yard.Pass(1);
        this.State("walled in");
        _yard.Stand(Stranger, _x + 1, _y + 8);
    }

    private void Creative()
    {
        int x = _x + 25;
        int y = _y + 3;
        _yard.Stand(Maker, x, y);
        _yard.Stand(Owner, x - 1, y + 1);
        text.Note("creative place", _yard.World.TryPlaceStructure(Maker, x + 1, y, StructureKind.StoneWall));
        text.Note("creative place", _yard.World.TryPlaceStructure(Maker, x + 1, y, StructureKind.StoneWall));
        text.Note("creative place", _yard.World.TryPlaceStructure(Maker, x + 2, y, StructureKind.FarmPlot));
        text.Note("creative drag", _yard.World.TryPlaceStructureBatch(Maker, [(x + 1, y + 1), (x + 2, y + 1)], StructureKind.WoodFloor));
        _yard.Pass(1);
        text.Note("creative repair", _yard.World.TryRepairStructure(Maker, x + 1, y));
        text.Note("creative clear", _yard.World.TryDemolishStructure(Maker, x + 1, y));
        text.Note("creative clear", _yard.World.TryDemolishStructure(Maker, x + 2, y));
        text.Note("creative frame", _yard.World.TryPlaceStructure(Owner, x, y + 2, StructureKind.RoofPillar));
        _yard.Stage.Step(3);
        text.Note("creative clear", _yard.World.TryDemolishStructure(Maker, x, y + 2));
        _yard.Pass(1);
        this.State("creative");
    }

    private void Doors()
    {
        int x = _x + 29;
        int y = _y + 4;
        _yard.Stand(Owner, x - 3, y);
        _yard.Own(_owner, x, y - 1, StructureKind.WoodWall);
        _yard.Own(_owner, x, y + 1, StructureKind.WoodWall);
        _yard.Own(_owner, x, y, StructureKind.WoodDoor, StructureRotation.East);
        _yard.Stand(Owner, x - 1, y);
        _yard.Pass(1);
        this.State("upkeep door open by itself");
        _yard.Stand(Owner, x - 3, y);
        _yard.Pass(5);
        this.State("upkeep door closed by itself");
        _yard.Stand(Stranger, x + 1, y);
        text.Note("upkeep door", _yard.World.TryToggleDoor(Stranger, x, y));
        _yard.Stand(Stranger, _x + 1, _y + 8);
        text.Note("upkeep door", _yard.World.TryToggleDoor(Owner, x, y));
        _yard.Pass(5);
        this.State("upkeep door held open");
        _yard.Stand(Owner, x - 1, y);
        text.Note("upkeep door", _yard.World.TryToggleDoor(Owner, x, y));
        _yard.Pass(1);
        this.State("upkeep door closed by hand");
        _yard.Pass(4);
        this.State("upkeep door after the pause");
    }

    // A horn over a plot with a chest, a wall on a floor and a torch; the broken wall is locked until the raid ends.
    private void Raid()
    {
        int x = _x + 8;
        int y = _y + 7;
        _yard.Stand(Owner, x - 2, y);
        _yard.Own(_owner, x, y, StructureKind.GuardPost);
        _yard.Own(_owner, x + 1, y, StructureKind.WoodChest);
        _yard.Own(_owner, x - 2, y - 1, StructureKind.WoodFloor);
        _yard.Own(_owner, x - 2, y - 1, StructureKind.WoodWall);
        _yard.Own(_owner, x - 1, y + 1, StructureKind.Furnace);
        this.Fill(x + 1, y);
        this.Light(x - 1, y + 1);
        text.Note("upkeep horn", _yard.World.TrySelectHotbarSlot(Owner, 0));
        _yard.Pass(2);
        text.Note("upkeep horn", _yard.World.EnqueueAttackInput(Owner, 0UL, _yard.World.DefaultSpawnWorldPosition, 0));
        _yard.Stage.Step(2);
        foreach ((int bx, int by) in (System.ValueTuple<int, int>[])[(x - 2, y - 1), (x - 1, y + 1), (x + 1, y)])
        {
            text.Note("upkeep break", bx - x, by - y, _yard.World.Building.DamageStructureFromMonster(bx, by, 1_000_000f));
        }

        _yard.Stage.Step(2);
        this.State("raid broken");
        text.Note("upkeep axe", _yard.World.TrySelectHotbarSlot(Owner, 1));
        _yard.Pass(1);
        text.Note("upkeep locked place", _yard.World.TryPlaceStructure(Owner, x - 2, y - 1, StructureKind.WoodWall));
        text.Note("upkeep locked drag", _yard.World.TryPlaceStructureBatch(Owner, [(x - 2, y - 1)], StructureKind.WoodWall));
        text.Note("upkeep locked demolish", _yard.World.TryDemolishStructure(Owner, x - 2, y - 1));
        text.Note("upkeep locked repair", _yard.World.TryRepairStructure(Owner, x - 2, y - 1));
        text.Note("upkeep locked uninstall", _yard.World.TryUninstallStructure(Owner, x - 2, y - 1));
        _yard.Swing(Owner, 1, x - 2, y - 1);
        text.Note("upkeep locked monster", _yard.World.Building.DamageStructureFromMonster(x - 2, y - 1, 10f));
        for (int second = 0; second < 60 && _yard.World.Defence.Battles.Count > 0; second++)
        {
            _yard.World.SlayBattleMonsters(Owner);
            _yard.Pass(1);
        }

        _yard.Pass(2);
        this.State("raid rebuilt");
    }
}
