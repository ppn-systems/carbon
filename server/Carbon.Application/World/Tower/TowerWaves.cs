// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Monsters;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
using Carbon.Maps.Tower;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Tower;

/// <summary>The monsters of a floor: raised into an arena and swept out of it. Call under the tower world's lock.</summary>
internal sealed class TowerWaves(ArenaMonsters monsters, MonsterBirths births, GameplayEntropy entropy, WorldTicks ticks)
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
        TowerBand band = table.GetBand(floor);
        int level = table.GetLevel(floor);
        bool hasBoss = TowerRules.IsBossFloor(floor);
        DeterministicRandom random = TowerWaveRoller.CreateRandom(entropy.KeyAt(ticks.Now), ticks.Now, ++_ordinal, (ulong)floor);

        int ordinal = 0;
        if (hasBoss)
        {
            this.Spawn(run.Arena, ordinal++, band.Boss, level, MonsterRank.Boss, band.HealthScale);
        }

        int count = hasBoss ? band.BossEscort : band.Count;
        for (int i = 0; i < count; i++)
        {
            string id = band.Monsters[random.NextInt(0, band.Monsters.Count)];
            this.Spawn(run.Arena, ordinal++, id, level, MonsterRank.Normal);
        }

        births.BindSpawned();
        run.Floor = floor;
        run.Phase = TowerPhase.Fighting;
        run.DeadlineTick = ticks.Now + ticks.Of(table.FloorSeconds);
        run.MonstersLeft = ordinal;
        run.SentSecondsLeft = -1;
    }

    private void Spawn(int arena, int ordinal, string monsterId, int level, MonsterRank rank, float healthScale = 1f)
    {
        (int x, int y) = TowerArenaLayout.GetOrigin(arena);
        monsters.SpawnMonster(new WaveMonster(monsterId, level, rank), x, y, ordinal, healthScale);
    }
}
