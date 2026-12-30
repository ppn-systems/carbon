// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Monsters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>The monsters of a zone: raised room by room and swept out. Call under the rift world's lock.</summary>
internal sealed class RiftWaves(ArenaMonsters monsters, MonsterBirths births, GameplayEntropy entropy, WorldTicks ticks, RiftModifierEffects effects)
{
    private ulong _ordinal;

    /// <summary>Gets or sets how many rooms of a run empty themselves (<c>CARBON_DEBUG_RIFT_CLEAR</c>, screenshot tool).</summary>
    public byte DebugClearRooms { get; set; }

    public void Clear(int zone)
    {
        for (int room = 0; room < RiftArenaLayout.RoomsPerZone; room++)
        {
            (int x, int y) = RiftArenaLayout.GetOrigin(zone, room);
            monsters.ClearSquare(x, y, RiftArenaLayout.RoomSize);
        }
    }

    /// <summary>The screenshot tool's rooms empty themselves after a few seconds.</summary>
    public void DebugClear(RiftRun run)
    {
        if (run.Room < this.DebugClearRooms && run.MonstersLeft > 0 && ticks.IsEvery(3))
        {
            this.Clear(run.Zone);
        }
    }

    /// <summary>Raises the monsters of the run's room.</summary>
    public void Start(RiftRun run, RiftTable table)
    {
        this.Clear(run.Zone);
        RiftBandEntry band = table.GetBand(run.Tier);
        int level = RiftRules.LevelOf(run.Tier);
        bool boss = run.Room + 1 >= RiftRules.Rooms;
        DeterministicRandom random = entropy.KeyAt(ticks.Now).CreateRandom(GameplayDomain.Rift, ticks.Now, ++_ordinal);
        int members = run.ActiveCount;

        int ordinal = 0;
        if (boss)
        {
            this.Spawn(run, ordinal++, band.Boss, level, MonsterRank.Boss, members, band.HealthScale);
            for (int i = 0; i < effects.Bodyguards(run); i++)
            {
                this.Spawn(run, ordinal++, band.Monsters[random.NextInt(0, band.Monsters.Count)], level, MonsterRank.Elite, members);
            }
        }

        int count = effects.RoomCount(run, boss ? band.BossEscort : band.Count);
        for (int i = 0; i < count; i++)
        {
            this.Spawn(run, ordinal++, band.Monsters[random.NextInt(0, band.Monsters.Count)], level, MonsterRank.Normal, members);
        }

        births.BindSpawned();
        run.MonstersLeft = ordinal;
    }

    private void Spawn(RiftRun run, int ordinal, string monsterId, int level, MonsterRank rank, int members, float bandHealth = 1f)
    {
        (int x, int y) = RiftArenaLayout.GetOrigin(run.Zone, run.Room);
        (float health, float damage, float speed) = effects.MonsterScales(run);
        monsters.SpawnMonster(
            monsterId,
            level,
            rank,
            x,
            y,
            ordinal,
            healthScale: bandHealth * RiftRules.HealthFor(members) * health,
            damageScale: damage * RiftRules.DamageFor(members),
            speedScale: speed);
    }
}
