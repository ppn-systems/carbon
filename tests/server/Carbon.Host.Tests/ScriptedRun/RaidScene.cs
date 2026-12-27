// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// Base defence from every side (ADR-096): each refusal of a horn, a raid fought to its reward over a chest, a stocked
/// furnace, a door and a trap, a raid won after its blower left, the two ways a raid is lost, nine plots at once, and a
/// restart mid-raid with the horn owed to a full bag. The plot's tiles and the chunk rows are written too.
/// </summary>
internal sealed class RaidScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Keeper = 6001UL;
    private const ulong Guard = 6002UL;
    private const ulong Passer = 6003UL;
    private const ulong Crowd = 6010UL;
    private const ulong Relief = 6004UL;
    private const int Rate = TestWorld.TickRate;


    private readonly RaidGround _ground = new(text, clock, economy);

    public async Task PlayAsync(ICollection<string> marks)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        await _ground.OpenAsync(stores).ConfigureAwait(false);
        CharacterRecord keeper = await _ground.CreateAsync("Holder", 12).ConfigureAwait(false);
        CharacterRecord guard = await _ground.CreateAsync("Warden", 2).ConfigureAwait(false);
        CharacterRecord passer = await _ground.CreateAsync("Outsider", 5).ConfigureAwait(false);
        _ground.Grant(keeper, guard);
        _ground.Enter(Keeper, keeper);
        _ground.Enter(Guard, guard);
        _ground.Enter(Passer, passer);
        (int x, int y) = _ground.Post(0);

        this.Refuse(keeper, passer, x, y);
        this.FightToTheReward(keeper, x, y);
        await this.WriteStateAsync(stores, "after the reward", x, y).ConfigureAwait(false);
        await this.WinWithTheBlowerGoneAsync(keeper).ConfigureAwait(false);
        this.Lose(keeper);
        await this.FillTheWorldAsync().ConfigureAwait(false);
        await this.RestartAsync(stores, keeper, passer).ConfigureAwait(false);
        this.OutsideTheOverworld(passer);

        foreach (string mark in (string[])
            [
                "Phase=NoPost", "Phase=NoRights", "Phase=Forbidden", "Phase=Cancelled", "Phase=BagLocked", "Phase=Busy",
                "Phase=Cooldown", "Phase=WorldFull", "Phase=HornOwed", "Phase=Active", "Phase=Won", "Phase=PostFallen",
                "Phase=Abandoned", "raid tile",
            ])
        {
            marks.Add(mark);
        }
    }

    // Every refusal that needs no battle before it.
    private void Refuse(CharacterRecord keeper, CharacterRecord passer, int x, int y)
    {
        AuthoritativeWorld world = _ground.World;
        _ground.Stand(Keeper, x - 2, y);
        _ground.Stand(Passer, x - 2, y + 1);
        _ground.Blow(Keeper, "no post");

        _ground.Place(passer, x, y, StructureKind.GuardPost);
        _ground.Blow(Keeper, "another's post");
        _ground.Break(x, y);
        _ground.Stage.Step(2);

        _ground.Place(keeper, x, y, StructureKind.GuardPost);
        world.Chunks.Records.TryGetRecord(x, y, out StructureRecord record);
        world.Chunks.Records.SetRecord(x, y, record with { OwnerId = StructureOwners.Village });
        _ground.Blow(Keeper, "faction post");
        world.Chunks.Records.SetRecord(x, y, record);

        world.Doors.IsClosed = true;
        _ground.Blow(Keeper, "closing");
        world.Doors.IsClosed = false;

        world.HoldSaves(keeper.Id, hold: true);
        _ground.Blow(Keeper, "held bag");
        world.HoldSaves(keeper.Id, hold: false);

        Vector2 back = ScriptStage.Position(world, Keeper);
        ScriptStage.Move(world, Keeper, _ground.NearAVillage());
        _ground.Stage.Step(2);
        _ground.Blow(Keeper, "near a village");
        ScriptStage.Move(world, Keeper, back);
        _ground.Stage.Step(2);
    }

    // A horn, a siege that breaks a wall, a door, a trap and a furnace and spares a chest, five waves and the reward.
    private void FightToTheReward(CharacterRecord keeper, int x, int y)
    {
        AuthoritativeWorld world = _ground.World;
        _ground.Place(keeper, x, y + 3, StructureKind.WoodFloor);
        _ground.Place(keeper, x, y + 3, StructureKind.WoodWall);
        _ground.Place(keeper, x + 2, y + 3, StructureKind.Furnace);
        _ground.Place(keeper, x + 3, y + 2, StructureKind.WoodWall);
        _ground.Place(keeper, x + 3, y + 4, StructureKind.WoodWall);
        _ground.Place(keeper, x + 3, y + 3, StructureKind.WoodDoor, StructureRotation.East);
        _ground.Place(keeper, x + 4, y + 3, StructureKind.SpikeTrap);
        _ground.Place(keeper, x + 6, y + 3, StructureKind.WoodChest);
        _ground.Place(keeper, x - 3, y, StructureKind.WoodWall);
        FurnaceState stocked = new()
        {
            InputItemId = (ushort)_ground.Id("copper_ore"),
            InputCount = 7,
            FuelItemId = (ushort)_ground.Id("coal"),
            FuelCount = 2,
        };
        _ground.SetFurnace(x + 2, y + 3, in stocked);
        _ground.Stage.Step(2 * Rate);

        _ground.Blow(Keeper, "first");
        _ground.Blow(Keeper, "while it runs");
        _ground.Withdraw(Keeper, x, y);
        _ground.HoldMonsters(x - 4, y, 4);
        _ground.HoldMonsters(x + 4, y + 3, 2);
        _ground.HoldMonsters(x, y + 1, 3);
        _ground.NoteTiles("struck", x, y);
        foreach ((int bx, int by) in (System.ValueTuple<int, int>[])[(x, y + 3), (x + 2, y + 3), (x + 3, y + 3), (x + 4, y + 3), (x + 6, y + 3)])
        {
            _ground.Break(bx, by);
        }

        _ground.Stage.Step(2);
        _ground.NoteTiles("broken", x, y);

        // The first wave is left alive until its time is up.
        _ground.KeepThePost(x, y, 92);
        _ground.Win(Keeper);
        ScriptNotes.Bag(text, world, Keeper);
        _ground.Stand(Keeper, x - 2, y);
        _ground.Blow(Keeper, "again at once");
    }

    // The blower leaves; the defender who stays takes the reward.
    private async Task WinWithTheBlowerGoneAsync(CharacterRecord keeper)
    {
        (int x, int y) = _ground.Open(Keeper, _ground.Post(1));
        CharacterRecord relief = await _ground.CreateAsync("Reliever", 2).ConfigureAwait(false);
        _ground.Grant(keeper, relief);
        _ground.Enter(Relief, relief);
        _ground.Withdraw(Relief, x, y);
        _ground.Place(keeper, x, y, StructureKind.GuardPost);
        _ground.Blow(Keeper, "gone");
        text.Note("leave", _ground.World.LeaveWorld(Keeper));
        _ground.Stage.Step(3 * Rate);
        _ground.Win(Relief);
        ScriptNotes.Bag(text, _ground.World, Relief);
        await _ground.ReenterAsync(Keeper, keeper).ConfigureAwait(false);
    }

    // One post falls; at the next one nobody stays.
    private void Lose(CharacterRecord keeper)
    {
        (int x, int y) = _ground.Open(Keeper, _ground.Post(2));
        _ground.Place(keeper, x, y, StructureKind.GuardPost);
        _ground.Blow(Keeper, "falling");
        _ground.Break(x, y);
        _ground.Stage.Step(2 * Rate);

        (x, y) = _ground.Open(Keeper, _ground.Post(3));
        _ground.Place(keeper, x, y, StructureKind.GuardPost);
        _ground.Blow(Keeper, "abandoned");
        _ground.Stand(Keeper, x - 2, y + 200);
        _ground.Stage.Step(32 * Rate);
    }

    // Eight plots under attack and a ninth horn.
    private async Task FillTheWorldAsync()
    {
        List<(int X, int Y)> posts = [];
        for (ulong i = 0; i < 9; i++)
        {
            (int x, int y) = _ground.Post(4);
            x += (int)(i % 3) * 10;
            y += (int)(i / 3) * 10;
            CharacterRecord one = await _ground.CreateAsync($"Crowd{i}", 1).ConfigureAwait(false);
            _ground.Enter(Crowd + i, one);
            (x, y) = _ground.Open(Crowd + i, (x, y));
            _ground.Place(one, x, y, StructureKind.GuardPost);
            posts.Add((x, y));
        }

        _ground.Stage.Step(Rate);
        for (ulong i = 0; i < 9; i++)
        {
            _ground.World.EnqueueAttackInput(Crowd + i, 0UL, _ground.World.DefaultSpawnWorldPosition, 0);
        }

        _ground.Stage.Step(1);
        foreach ((int x, int y) in posts)
        {
            _ground.Break(x, y);
        }

        _ground.Stage.Step(2);
        for (ulong i = 0; i < 9; i++)
        {
            text.Note("leave", _ground.World.LeaveWorld(Crowd + i));
        }
    }

    // A restart in the middle of a raid: the base comes back, the horn waits for a bag that has room and is not held.
    private async Task RestartAsync(PersistenceStores stores, CharacterRecord keeper, CharacterRecord passer)
    {
        (int x, int y) = _ground.Open(Keeper, _ground.Post(5));
        _ground.Place(keeper, x, y, StructureKind.GuardPost);
        _ground.Place(keeper, x, y + 3, StructureKind.WoodWall);
        _ground.Place(keeper, x + 2, y + 3, StructureKind.Furnace);
        FurnaceState stocked = new() { InputItemId = (ushort)_ground.Id("copper_ore"), InputCount = 3 };
        _ground.SetFurnace(x + 2, y + 3, in stocked);
        _ground.Blow(Keeper, "before the restart");
        _ground.Break(x, y + 3);
        _ground.Break(x + 2, y + 3);
        _ground.Stage.Step(2);
        text.Note("leave", _ground.World.LeaveWorld(Keeper), _ground.World.LeaveWorld(Guard), _ground.World.LeaveWorld(Passer));
        _ground.Stage.Step(2);
        await _ground.World.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        await ScriptNotes.RowsAsync(text, stores).ConfigureAwait(false);

        await _ground.RestartAsync().ConfigureAwait(false);
        _ground.Grant(keeper, passer);
        _ground.NoteTiles("restarted", x, y);
        _ground.Break(x, y);
        _ground.Enter(Passer, passer);
        _ground.Stand(Passer, x - 2, y);
        _ground.Place(passer, x, y, StructureKind.GuardPost);
        _ground.Blow(Passer, "on an owed post");

        InventoryContainer full = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            full.SetSlot(i, new ItemSlot(_ground.Id("wood_sword"), 1));
        }

        await _ground.ReenterAsync(Keeper, keeper, full).ConfigureAwait(false);
        _ground.Stage.Step(2 * Rate);
        ScriptNotes.Bag(text, _ground.World, Keeper);
        text.Note("leave", _ground.World.LeaveWorld(Keeper));

        InventoryContainer empty = new(PlayerInventoryLayout.TotalCapacity);
        await _ground.ReenterAsync(Keeper, keeper, empty, held: true).ConfigureAwait(false);
        _ground.Stage.Step(2 * Rate);
        ScriptNotes.Bag(text, _ground.World, Keeper);
        _ground.World.HoldSaves(keeper.Id, hold: false);
        _ground.Stage.Step(2 * Rate);
        ScriptNotes.Bag(text, _ground.World, Keeper);
        await this.WriteStateAsync(stores, "after the horn", x, y).ConfigureAwait(false);
    }

    private void OutsideTheOverworld(CharacterRecord passer)
    {
        AuthoritativeWorld cavern = _ground.CreateWorld(WorldKind.Dungeon);
        ScriptStage stage = new(clock, cavern.StepFixedTick);
        text.Note("enter", cavern.TryEnterWorld(Passer, passer));
        stage.Step(Rate);
        cavern.EnqueueAttackInput(Passer, 0UL, cavern.DefaultSpawnWorldPosition, 0);
        stage.Step(1);
    }

    private async Task WriteStateAsync(PersistenceStores stores, string label, int x, int y)
    {
        _ground.NoteTiles(label, x, y);
        await _ground.World.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        await ScriptNotes.RowsAsync(text, stores).ConfigureAwait(false);
    }
}
