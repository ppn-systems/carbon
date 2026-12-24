// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Base defence (ADR-096): a war horn beside a guard post calls five waves at the plot. This class owns the waves, the
/// siege, the outcome and the reward; <see cref="DefenceGrounds"/> owns what breaks and comes back. Call under the world
/// lock.
/// </summary>
internal sealed class BaseDefenceService : IBaseDefenders
{
    private const string WarHornCode = "war_horn";

    /// <summary>Gets the doors a stopping server closes; while closed, no battle starts.</summary>
    public ShutdownDoors Doors { get; init; } = new();

    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly ConstructionService _construction;
    private readonly DefenceGrounds _defence;
    private readonly FurnaceService _furnaces;
    private readonly FarmingService _farming;
    private readonly CharacterProgressionService _progressionService;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly EconomyService _commerce;
    private readonly Func<ItemRules> _itemRules;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly WorldKind _worldKind;
    private readonly int _villageSafeMarginTiles;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly IBagLocks _bags;
    private readonly IPlayerDeeds _deeds;

    // Battle marks of guard post tiles by owner, mirroring the chunk deltas so lookups never scan them.
    private readonly Dictionary<(int X, int Y, ulong OwnerId), DefenceMark> _defenceMarks = new();
    private readonly List<(int X, int Y, ulong OwnerId)> _owedHorns = new(4);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _hornSlots = new(4);
    private ItemSlot[] _hornBefore = [];

    public BaseDefenceService(
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CreatureSystems creatures,
        MonsterCatalog creatureCatalog,
        ConstructionService construction,
        DefenceGrounds defence,
        FurnaceService furnaces,
        FarmingService farming,
        CharacterProgressionService progressionService,
        WorldPersistenceFlusher flusher,
        EconomyService commerce,
        Func<ItemRules> itemRules,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        WorldKind worldKind,
        int villageSafeMarginTiles,
        float tileSize,
        ushort tickRate,
        uint monsterLayer,
        uint playerLayer,
        IWorldClock clock,
        ICharacterChanges changes,
        IBagLocks bags,
        IPlayerDeeds deeds)
    {
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _actorsByNetworkId = actorsByNetworkId;
        _creatures = creatures;
        _creatureCatalog = creatureCatalog;
        _construction = construction;
        _defence = defence;
        _furnaces = furnaces;
        _farming = farming;
        _progressionService = progressionService;
        _flusher = flusher;
        _commerce = commerce;
        _itemRules = itemRules;
        _entropy = entropy;
        _outbound = outbound;
        _worldKind = worldKind;
        _villageSafeMarginTiles = villageSafeMarginTiles;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
        _clock = clock;
        _changes = changes;
        _bags = bags;
        _deeds = deeds;
    }

    private DefenceRules DefenceRules => _construction.Catalog.Rules.Defence;

    public bool IsBattleMonsterLocked(Entity entity)
    {
        foreach (DefenceBattle battle in _defence.Battles)
        {
            if (battle.Monsters.Contains(entity))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Starts a battle at the guard post beside the player; a refusal is told to them and costs nothing.</summary>
    public bool TryStartDefenceLocked(PlayerState state)
    {
        if (state.IsDead || !_simulation.Entities.IsAlive(state.Entity) || !_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        int tileX = (int)MathF.Floor(position.X / _tileSize);
        int tileY = (int)MathF.Floor(position.Y / _tileSize);
        ulong connectionId = state.Session.ConnectionId;
        if (this.Doors.IsClosed)
        {
            // The horn stays in the bag, as the client's line for a cancelled battle says.
            return this.RefuseDefenceLocked(connectionId, DefencePhase.Cancelled, tileX, tileY);
        }

        if (_worldKind != WorldKind.Overworld ||
            _chunkWorld.Generator.Landmarks?.IsNearAny(tileX, tileY, _villageSafeMarginTiles) == true)
        {
            return this.RefuseDefenceLocked(connectionId, DefencePhase.Forbidden, tileX, tileY);
        }

        if (!this.TryFindGuardPostLocked(tileX, tileY, out int postX, out int postY))
        {
            return this.RefuseDefenceLocked(connectionId, DefencePhase.NoPost, tileX, tileY);
        }

        if (_construction.IsFactionProtected(postX, postY))
        {
            return this.RefuseDefenceLocked(connectionId, DefencePhase.Forbidden, postX, postY);
        }

        ulong actorId = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
        ulong ownerId = _chunkWorld.Construction.TryGetRecord(postX, postY, out StructureRecord record) ? record.OwnerId : 0UL;
        if (ownerId != actorId)
        {
            return this.RefuseDefenceLocked(connectionId, DefencePhase.NoRights, postX, postY);
        }

        if (_bags.IsBagLocked(connectionId))
        {
            return this.RefuseDefenceLocked(connectionId, DefencePhase.BagLocked, postX, postY);
        }

        foreach ((int x, int y, ulong _) in _owedHorns)
        {
            if (x == postX && y == postY)
            {
                return this.RefuseDefenceLocked(connectionId, DefencePhase.HornOwed, postX, postY);
            }
        }

        int samePlot = this.DefenceRules.PlotRadiusTiles * 2;
        foreach (DefenceBattle running in _defence.Battles)
        {
            if (_defence.AreLinked(running.OwnerId, ownerId) && Math.Abs(running.PostX - postX) <= samePlot && Math.Abs(running.PostY - postY) <= samePlot)
            {
                return this.RefuseDefenceLocked(connectionId, DefencePhase.Busy, postX, postY);
            }
        }

        foreach (KeyValuePair<(int X, int Y, ulong OwnerId), DefenceMark> mark in _defenceMarks)
        {
            if (mark.Value.CooldownUntilTick > _clock.CurrentTick && _defence.AreLinked(mark.Key.OwnerId, ownerId) &&
                Math.Abs(mark.Key.X - postX) <= samePlot && Math.Abs(mark.Key.Y - postY) <= samePlot)
            {
                ulong seconds = (mark.Value.CooldownUntilTick - _clock.CurrentTick) / _tickRate;
                return this.RefuseDefenceLocked(connectionId, DefencePhase.Cooldown, postX, postY, (ushort)Math.Min(seconds, ushort.MaxValue));
            }
        }

        if (_defence.Battles.Count >= this.DefenceRules.MaxBattles)
        {
            return this.RefuseDefenceLocked(connectionId, DefencePhase.WorldFull, postX, postY);
        }

        // ADR-096 D5: the highest stage among the entitled players near decides the monster level.
        int level = _progressionService.Config.GetEquivalentStage(state.Power);
        foreach (KeyValuePair<ulong, PlayerState> entry in _players)
        {
            if (this.IsDefenderNearLocked(entry.Value, ownerId, postX, postY))
            {
                level = Math.Max(level, _progressionService.Config.GetEquivalentStage(entry.Value.Power));
            }
        }

        DefenceBattle battle = new(postX, postY, ownerId, state.SourceCharacter.Id, level);
        _defence.Battles.Add(battle);
        this.SetDefenceMarkLocked(postX, postY, new DefenceMark(ownerId, state.SourceCharacter.Id, IsActive: true, IsHornOwed: false, 0UL));
        _changes.MarkExchanged(state); // the horn leaves the bag for the mark, so both are saved together
        this.SpawnWaveLocked(battle, 0);
        this.PushDefenceStatusLocked(battle, DefencePhase.Active);
        return true;
    }

    private bool RefuseDefenceLocked(ulong connectionId, DefencePhase phase, int tileX, int tileY, ushort seconds = 0)
    {
        _outbound.Pending.DefenceStatuses.Add(new(connectionId, new DefenceSnapshot(phase, tileX, tileY, 0, 0, 0, 0f, seconds)));
        return false;
    }

    private bool TryFindGuardPostLocked(int tileX, int tileY, out int postX, out int postY)
    {
        int reach = this.DefenceRules.HornReachTiles;
        for (int ring = 0; ring <= reach; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == ring && this.PostStandsLocked(tileX + dx, tileY + dy))
                    {
                        postX = tileX + dx;
                        postY = tileY + dy;
                        return true;
                    }
                }
            }
        }

        postX = tileX;
        postY = tileY;
        return false;
    }

    private bool PostStandsLocked(int tileX, int tileY) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) &&
        tile.Type == StructureKind.GuardPost &&
        !tile.IsDestroyed;

    // ADR-096: whoever is holding a base against a running battle stays there.
    public bool IsDefendingLocked(PlayerState state)
    {
        for (int i = 0; i < _defence.Battles.Count; i++)
        {
            DefenceBattle battle = _defence.Battles[i];
            if (this.IsDefenderNearLocked(state, battle.OwnerId, battle.PostX, battle.PostY))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsDefenderNearLocked(PlayerState player, ulong ownerId, int postX, int postY)
    {
        if (player.IsDead || !_simulation.Entities.IsAlive(player.Entity) || !_simulation.Entities.HasTransform(player.Entity) ||
            !_construction.Permissions.CanModify(StructureOwners.OwnerIdOf(player.SourceCharacter.Id), ownerId))
        {
            return false;
        }

        Vector2 position = _simulation.Entities.GetTransform(player.Entity).Position;
        int radius = this.DefenceRules.PresenceRadiusTiles;
        return Math.Abs((int)MathF.Floor(position.X / _tileSize) - postX) <= radius &&
            Math.Abs((int)MathF.Floor(position.Y / _tileSize) - postY) <= radius;
    }

    public void StepDefenceLocked()
    {
        if (_owedHorns.Count > 0 && _clock.CurrentTick % _tickRate == 0UL)
        {
            this.ReturnOwedHornsLocked();
        }

        for (int i = _defence.Battles.Count - 1; i >= 0; i--)
        {
            DefenceBattle battle = _defence.Battles[i];
            if (!this.PostStandsLocked(battle.PostX, battle.PostY))
            {
                this.EndDefenceLocked(battle, DefencePhase.PostFallen);
                continue;
            }

            if (++battle.Ticks % _tickRate != 0UL)
            {
                continue;
            }

            this.PruneBattleMonstersLocked(battle);
            bool defended = false;
            foreach (KeyValuePair<ulong, PlayerState> entry in _players)
            {
                if (this.IsDefenderNearLocked(entry.Value, battle.OwnerId, battle.PostX, battle.PostY))
                {
                    defended = true;
                    break;
                }
            }

            battle.AbsentSeconds = defended ? 0 : battle.AbsentSeconds + 1;
            if (battle.AbsentSeconds >= this.DefenceRules.PresenceGraceSeconds)
            {
                this.EndDefenceLocked(battle, DefencePhase.Abandoned);
                continue;
            }

            battle.WaveSeconds++;
            if (battle.Monsters.Count == 0 || battle.WaveSeconds >= this.DefenceRules.WaveSeconds)
            {
                if (battle.Wave + 1 >= this.DefenceRules.WaveSizes.Count)
                {
                    this.EndDefenceLocked(battle, DefencePhase.Won);
                    continue;
                }

                this.SpawnWaveLocked(battle, battle.Wave + 1);
            }

            this.StepSiegeLocked(battle);
            if (this.PostStandsLocked(battle.PostX, battle.PostY))
            {
                this.PushDefenceStatusLocked(battle, DefencePhase.Active);
            }
        }
    }

    private void PruneBattleMonstersLocked(DefenceBattle battle)
    {
        for (int i = battle.Monsters.Count - 1; i >= 0; i--)
        {
            Entity monster = battle.Monsters[i];
            if (!_simulation.Entities.IsAlive(monster) ||
                (_simulation.Entities.HasHealth(monster) && _simulation.Entities.GetHealth(monster).IsDead))
            {
                battle.Monsters.RemoveAt(i);
            }
        }
    }

    private void SpawnWaveLocked(DefenceBattle battle, int wave)
    {
        DefenceRules rules = this.DefenceRules;
        battle.Wave = wave;
        battle.WaveSeconds = 0;
        int size = rules.WaveSizes[wave];
        bool isLast = wave == rules.WaveSizes.Count - 1;
        Vector2 post = new((battle.PostX + 0.5f) * _tileSize, (battle.PostY + 0.5f) * _tileSize);
        ulong stream = ((ulong)(uint)battle.PostX << 32) | (uint)battle.PostY;
        DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.Defence, _clock.CurrentTick, stream);
        for (int i = 0; i < size; i++)
        {
            bool isElite = isLast && i == size - 1;
            string id = isElite ? rules.EliteMonster : rules.Monsters[random.NextInt(0, rules.Monsters.Count)];
            if (!_creatureCatalog.TryGetIndex(id, out ushort index))
            {
                continue;
            }

            MonsterDefinition definition = _creatureCatalog.GetDefinition(index);
            ScaledMonsterStats stats = _creatures.Spawner.Scaling.ComputeAtLevel(battle.Level, 0, isNight: false, definition);
            Vector2 at = this.PickWaveSpawnLocked(battle, ref random);
            Entity monster = MonsterFactory.Spawn(
                _simulation,
                _creatureCatalog,
                index,
                at,
                in stats,
                _monsterLayer,
                _playerLayer,
                rankOverride: isElite ? MonsterRank.Elite : MonsterRank.Normal);

            // ADR-096 D2: they walk on the post, fight who stands in the way, and never give up or run.
            AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(monster);
            _simulation.Entities.SetComponent(monster, brain with
            {
                State = AiState.Idle,
                HomePosition = post,
                LeashRadius = rules.SpawnMaxTiles * 2 * _tileSize,
                PatrolRadius = 0f,
                Marches = true,
            });
            AiTacticsComponent tactics = _simulation.Entities.GetComponent<AiTacticsComponent>(monster);
            _simulation.Entities.SetComponent(monster, tactics with { FleeHealthFraction = 0f, GiveUpTicks = 0 });
            battle.Monsters.Add(monster);
        }
    }

    private Vector2 PickWaveSpawnLocked(DefenceBattle battle, ref DeterministicRandom random)
    {
        DefenceRules rules = this.DefenceRules;
        int tileX = battle.PostX;
        int tileY = battle.PostY;
        for (int attempt = 0; attempt < 32; attempt++)
        {
            float angle = random.NextFloat() * MathF.Tau;
            float distance = rules.SpawnMinTiles + (random.NextFloat() * (rules.SpawnMaxTiles - rules.SpawnMinTiles));
            tileX = battle.PostX + (int)MathF.Round(MathF.Cos(angle) * distance);
            tileY = battle.PostY + (int)MathF.Round(MathF.Sin(angle) * distance);
            if (_chunkWorld.NavGrid.IsWalkable(tileX, tileY) && !_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out _))
            {
                break;
            }
        }

        return new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
    }

    /// <summary>Once a second each battle monster strikes the plot structure in its way, or the post beside it.</summary>
    private void StepSiegeLocked(DefenceBattle battle)
    {
        for (int i = 0; i < battle.Monsters.Count; i++)
        {
            Entity monster = battle.Monsters[i];
            if (!_simulation.Entities.IsAlive(monster) ||
                !_simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity) ||
                !_actorsByNetworkId.TryGetValue(identity.NetworkId, out NpcActorProfile meta))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(monster).Position;
            int tileX = (int)MathF.Floor(position.X / _tileSize);
            int tileY = (int)MathF.Floor(position.Y / _tileSize);
            float damage = MathF.Max(10f, meta.AttackDamage);
            if (Math.Abs(tileX - battle.PostX) <= 1 && Math.Abs(tileY - battle.PostY) <= 1)
            {
                _ = _construction.DamageStructureFromMonster(battle.PostX, battle.PostY, damage);
                continue;
            }

            Vector2 goal = new((battle.PostX + 0.5f) * _tileSize, (battle.PostY + 0.5f) * _tileSize);
            AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(monster);
            if (brain.State == AiState.Chase && brain.TargetEntity.IsValid && _simulation.Entities.IsAlive(brain.TargetEntity) &&
                _simulation.Entities.HasTransform(brain.TargetEntity))
            {
                goal = _simulation.Entities.GetTransform(brain.TargetEntity).Position;
            }

            Vector2 toGoal = goal - position;
            int stepX = Math.Sign(toGoal.X);
            int stepY = Math.Sign(toGoal.Y);
            bool xFirst = MathF.Abs(toGoal.X) >= MathF.Abs(toGoal.Y);
            if (!this.TryStrikePlotLocked(tileX + (xFirst ? stepX : 0), tileY + (xFirst ? 0 : stepY), damage) &&
                !this.TryStrikePlotLocked(tileX + (xFirst ? 0 : stepX), tileY + (xFirst ? stepY : 0), damage))
            {
                _ = this.TryStrikePlotLocked(tileX + stepX, tileY + stepY, damage);
            }
        }
    }

    private bool TryStrikePlotLocked(int tileX, int tileY, float damage) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) &&
        !tile.IsDestroyed &&
        (tile.IsSolid || tile.Category == StructureCategory.Door) &&
        tile.Type is not (StructureKind.WoodChest or StructureKind.CryptChest) &&
        _defence.PlotAt(tileX, tileY) is not null &&
        _construction.DamageStructureFromMonster(tileX, tileY, damage) == BuildOutcomeCode.Ok;

    private void EndDefenceLocked(DefenceBattle battle, DefencePhase outcome)
    {
        foreach (Entity monster in battle.Monsters)
        {
            if (!_simulation.Entities.IsAlive(monster))
            {
                continue;
            }

            if (_simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity))
            {
                _ = _actorsByNetworkId.Remove(identity.NetworkId);
            }

            _simulation.DespawnEntity(monster);
        }

        battle.Monsters.Clear();
        _ = _defence.Battles.Remove(battle);
        foreach ((int x, int y) in battle.Broken)
        {
            _ = this.RestoreRuinLocked(x, y);
        }

        ulong cooldown = (ulong)this.DefenceRules.CooldownSeconds * _tickRate;
        this.SetDefenceMarkLocked(
            battle.PostX,
            battle.PostY,
            new DefenceMark(battle.OwnerId, battle.CharacterId, IsActive: false, IsHornOwed: false, _clock.CurrentTick + cooldown));
        this.PushDefenceStatusLocked(battle, outcome);
        if (outcome == DefencePhase.Won)
        {
            this.DropDefenceRewardLocked(battle);
        }
    }

    private bool RestoreRuinLocked(int anchorX, int anchorY)
    {
        if (!_defence.TryGetRuin(anchorX, anchorY, out DefenceRuin? ruin) || ruin is null)
        {
            return false;
        }

        bool restored = _construction.Restore(anchorX, anchorY, ruin);
        _defence.Release(anchorX, anchorY, ruin, restored);
        if (restored)
        {
            Carbon.Maps.Building.Furnaces.FurnaceState furnace = ruin.Furnace;
            _furnaces.RestoreLocked(anchorX, anchorY, in furnace);
        }
        else
        {
            _farming.DropBrokenPlotLocked(anchorX, anchorY);
        }

        return restored;
    }

    /// <summary>The reward belongs to who blew the horn (ADR-096 D6), or to a defender still there when they are gone.</summary>
    private void DropDefenceRewardLocked(DefenceBattle battle)
    {
        PlayerState? claimant = null;
        foreach (KeyValuePair<ulong, PlayerState> entry in _players)
        {
            if (entry.Value.SourceCharacter.Id == battle.CharacterId)
            {
                claimant = entry.Value;
                break;
            }

            if (claimant is null && this.IsDefenderNearLocked(entry.Value, battle.OwnerId, battle.PostX, battle.PostY))
            {
                claimant = entry.Value;
            }
        }

        if (claimant is not null)
        {
            Vector2 post = new((battle.PostX + 0.5f) * _tileSize, (battle.PostY + 0.5f) * _tileSize);
            _deeds.RecordDeed(claimant, AchievementDeed.DefenceWon);
            _commerce.DropDefenceReward(claimant, battle.Level, ((ulong)(uint)battle.PostX << 32) | (uint)battle.PostY, post);
        }
    }

    private void PushDefenceStatusLocked(DefenceBattle battle, DefencePhase phase)
    {
        float durability = this.PostStandsLocked(battle.PostX, battle.PostY) &&
            _chunkWorld.Buildings.TryGetStructure(battle.PostX, battle.PostY, out StructureTile post) && post.MaxDurability > 0f
                ? post.CurrentDurability / post.MaxDurability
                : 0f;
        DefenceSnapshot status = new(
            phase,
            battle.PostX,
            battle.PostY,
            (byte)(battle.Wave + 1),
            (byte)this.DefenceRules.WaveSizes.Count,
            (ushort)battle.Monsters.Count,
            durability,
            (ushort)Math.Max(0, this.DefenceRules.WaveSeconds - battle.WaveSeconds));
        foreach (KeyValuePair<ulong, PlayerState> entry in _players)
        {
            if (entry.Value.SourceCharacter.Id == battle.CharacterId ||
                this.IsDefenderNearLocked(entry.Value, battle.OwnerId, battle.PostX, battle.PostY))
            {
                _outbound.Pending.DefenceStatuses.Add(new(entry.Value.Session.ConnectionId, status));
            }
        }
    }

    private void SetDefenceMarkLocked(int tileX, int tileY, in DefenceMark mark)
    {
        _defenceMarks[(tileX, tileY, mark.OwnerId)] = mark;
        if (_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null)
        {
            delta.SetDefenceMark(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in mark);
            _flusher.MarkTileDirty(tileX, tileY);
        }
    }

    /// <summary>
    /// After boot (ADR-096 D8): every structure a saved battle broke is built again, and a battle that was running is
    /// cancelled with its war horn owed to the blower. Returns the tiles of the farm plots and sprinklers built again.
    /// </summary>
    public List<(int X, int Y)> CancelSavedDefenceLocked()
    {
        List<(int X, int Y)> ruins = [];
        List<(int X, int Y, DefenceMark Mark)> marks = [];
        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        foreach (ChunkDelta delta in deltas)
        {
            foreach (int key in delta.Ruins.Keys)
            {
                ruins.Add(((delta.ChunkX * Chunk2D.Size) + (key % Chunk2D.Size), (delta.ChunkY * Chunk2D.Size) + (key / Chunk2D.Size)));
            }

            foreach (KeyValuePair<(int Index, ulong OwnerId), DefenceMark> mark in delta.DefenceMarks)
            {
                marks.Add((
                    (delta.ChunkX * Chunk2D.Size) + (mark.Key.Index % Chunk2D.Size),
                    (delta.ChunkY * Chunk2D.Size) + (mark.Key.Index / Chunk2D.Size),
                    mark.Value));
            }
        }

        // The plot rows are not read in yet (ADR-113 D4): the hook would give each rebuilt plot an empty one.
        List<(int X, int Y)> plots = [];
        Action<int, int, int, int>? footprintChanged = _construction.FootprintChanged;
        _construction.FootprintChanged = null;
        foreach ((int x, int y) in ruins)
        {
            bool plot = _defence.TryGetRuin(x, y, out DefenceRuin? ruin) &&
                FarmingRules.IsFarmStructure(ruin!.Type);
            if (this.RestoreRuinLocked(x, y) && plot)
            {
                plots.Add((x, y));
            }
        }

        _construction.FootprintChanged = footprintChanged;

        foreach ((int x, int y, DefenceMark saved) in marks)
        {
            DefenceMark mark = saved.IsActive
                ? saved with { IsActive = false, IsHornOwed = true, CooldownUntilTick = 0UL }
                : saved;
            this.SetDefenceMarkLocked(x, y, in mark);
            if (mark.IsHornOwed)
            {
                _owedHorns.Add((x, y, mark.OwnerId));
            }
        }

        return plots;
    }

    /// <summary>Gives each owed war horn back once its blower is in the world with room in a bag that is not locked.</summary>
    private void ReturnOwedHornsLocked()
    {
        if (!_itemRules().ItemCatalog.TryGetByCode(WarHornCode, out ItemCatalogEntry? horn))
        {
            return;
        }

        for (int i = _owedHorns.Count - 1; i >= 0; i--)
        {
            (int x, int y, ulong ownerId) = _owedHorns[i];
            DefenceMark mark = _defenceMarks[(x, y, ownerId)];
            if (!mark.IsHornOwed)
            {
                _owedHorns.RemoveAt(i);
                continue;
            }

            foreach (KeyValuePair<ulong, PlayerState> entry in _players)
            {
                PlayerState state = entry.Value;
                if (state.SourceCharacter.Id != mark.CharacterId || _bags.IsBagLocked(state.Session.ConnectionId))
                {
                    continue;
                }

                if (_hornBefore.Length < state.Inventory.Capacity)
                {
                    _hornBefore = new ItemSlot[state.Inventory.Capacity];
                }

                state.Inventory.Slots.CopyTo(_hornBefore);

                // Bag slots only: TryAdd would fill the helmet, armour and accessory slots too.
                int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
                Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
                InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, bagLimit);
                if (draft.Add(new ItemSlot(horn.Id, 1), horn.MaxStack) != 0)
                {
                    break;
                }

                draft.CommitTo(state.Inventory);

                _hornSlots.Clear();
                InventorySlotRules.CollectModifiedSlots(_hornBefore.AsSpan(0, state.Inventory.Capacity), state.Inventory.Slots, _hornSlots);
                foreach ((ushort slot, ItemSlot item) in _hornSlots)
                {
                    _outbound.Pending.SlotChanges.Add(new(state.Session.ConnectionId, slot, item));
                }

                _changes.MarkDirty(state, inventoryChanged: true);
                _changes.MarkExchanged(state);
                this.SetDefenceMarkLocked(x, y, mark with { IsHornOwed = false });
                _owedHorns.RemoveAt(i);
                _outbound.Pending.DefenceStatuses.Add(new(
                    state.Session.ConnectionId,
                    new DefenceSnapshot(DefencePhase.Cancelled, x, y, 0, 0, 0, 0f, 0)));
                break;
            }
        }
    }
}
