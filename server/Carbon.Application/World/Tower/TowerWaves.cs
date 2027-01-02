// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Monsters;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
using Carbon.Maps.Tower;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Tower;

/// <summary>The monsters of a floor: raised into an arena and swept out of it. Call under the tower world's lock.</summary>
internal sealed class TowerWaves(
    ArenaMonsters monsters, MonsterCatalog catalog, StatCurvesConfig curves, MonsterBirths births, GameplayEntropy entropy, WorldTicks ticks)
{
    private ulong _ordinal;

    public void Clear(int arena)
    {
        (int x, int y) = TowerArenaLayout.GetOrigin(arena);
        monsters.ClearSquare(x, y, TowerArenaLayout.ArenaSize);
    }

    /// <summary>Raises the wave of <paramref name="floor"/> and starts its timer.</summary>
    public void Start(TowerRun run, TowerTable table, int floor)
    {
        this.Clear(run.Arena);
        TowerBand band = table.BandOf(floor);
        TowerHeight height = table.HeightOf(floor);
        bool hasBoss = TowerRules.IsBossFloor(floor);
        DeterministicRandom random = TowerWaveRoller.CreateRandom(entropy.KeyAt(ticks.Now), ticks.Now, ++_ordinal, (ulong)floor);

        int ordinal = 0;
        if (hasBoss)
        {
            this.Spawn(run.Arena, ordinal++, band.Boss, table, floor, MonsterRank.Boss);
        }

        int count = hasBoss ? height.Escort : height.Monsters;
        for (int i = 0; i < count; i++)
        {
            string id = band.Monsters[random.NextInt(0, band.Monsters.Count)];
            this.Spawn(run.Arena, ordinal++, id, table, floor, MonsterRank.Normal);
        }

        births.BindSpawned();
        run.Floor = floor;
        run.Phase = TowerPhase.Fighting;
        run.DeadlineTick = ticks.Now + ticks.Of(table.FloorSeconds);
        run.MonstersLeft = ordinal;
        run.SentSecondsLeft = -1;
    }

    // Every monster of a floor is as strong as the next, whatever its species, so no floor is easier than the one before.
    private void Spawn(int arena, int ordinal, string monsterId, TowerTable table, int floor, MonsterRank rank)
    {
        if (!catalog.TryGetIndex(monsterId, out ushort index))
        {
            return;
        }

        MonsterDefinition def = catalog.GetDefinition(index);
        TowerStrength strength = rank == MonsterRank.Boss ? table.Boss : table.Monster;
        int level = TowerRules.LevelOf(floor);
        (float health, float damage) = ScalesOf(table, curves, def, strength, floor);
        (int x, int y) = TowerArenaLayout.GetOrigin(arena);
        monsters.SpawnMonster(new WaveMonster(monsterId, level, rank), x, y, ordinal, health, damage);
    }

    /// <summary>Gets what the spawner is to multiply a species' health and damage by on a floor.</summary>
    internal static (float Health, float Damage) ScalesOf(
        TowerTable table, StatCurvesConfig curves, MonsterDefinition def, TowerStrength strength, int floor)
    {
        int level = TowerRules.LevelOf(floor);
        int curveLevel = table.CurveLevelOf(floor);
        return (
            table.ScaleOf(floor, strength.Health, def.Stats.Hp, curves.Hp.Evaluate(curveLevel), curves.Hp.Evaluate(level)),
            table.ScaleOf(floor, strength.Damage, def.Stats.Damage, curves.Damage.Evaluate(curveLevel), curves.Damage.Evaluate(level)));
    }
}
