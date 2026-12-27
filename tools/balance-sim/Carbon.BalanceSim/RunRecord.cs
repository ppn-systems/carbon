// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>What the run leaves behind: the levels, the Power Realms reached, the kills and the snapshots of the hero.</summary>
internal sealed class RunRecord
{
    private readonly ProgressionConfig _progression;
    private readonly CharacterState _state;
    private readonly List<LevelRow> _levels = [];
    private readonly CharacterLoadout?[] _snapshots;
    private readonly double[] _realmReachHours;
    private readonly int[] _realmReachKills;
    private readonly CharacterLoadout?[] _realmSnapshots;
    private readonly int[] _realmSkillRanks;
    private int _reachedRealmTier = 1;
    private readonly double _gatherShare;
    private double _levelStartSeconds;
    private double _levelStartMining;
    private double _levelStartSource;
    private int _totalKills;
    private int _levelKills;
    private double _levelTtk;
    private double _levelTtd;

    public RunRecord(BalanceProfile profile, ProgressionConfig progression, CharacterState state)
    {
        _progression = progression;
        _state = state;
        _gatherShare = profile.GatherShare;
        _snapshots = new CharacterLoadout?[profile.TargetLevel + 1];
        int realmSlots = progression.PowerRealms.Tiers.Count + 2;
        _realmReachHours = new double[realmSlots];
        _realmReachKills = new int[realmSlots];
        _realmSnapshots = new CharacterLoadout?[realmSlots];
        _realmSkillRanks = new int[realmSlots];
    }

    /// <summary>Gets one row per finished level.</summary>
    public IReadOnlyList<LevelRow> Levels => _levels;

    /// <summary>Gets the hero at each level.</summary>
    public IReadOnlyList<CharacterLoadout?> Snapshots => _snapshots;

    /// <summary>Gets the hours at which each Power Realm was reached.</summary>
    public IReadOnlyList<double> RealmReachHours => _realmReachHours;

    /// <summary>Gets the kills at which each Power Realm was reached.</summary>
    public IReadOnlyList<int> RealmReachKills => _realmReachKills;

    /// <summary>Gets the hero at each Power Realm.</summary>
    public IReadOnlyList<CharacterLoadout?> RealmSnapshots => _realmSnapshots;

    /// <summary>Gets the highest skill rank at each Power Realm.</summary>
    public IReadOnlyList<int> RealmSkillRanks => _realmSkillRanks;

    /// <summary>Keeps the hero the run starts with as the first realm's.</summary>
    public void Start() => _realmSnapshots[1] = _state.Hero.Clone();

    /// <summary>Counts a hunted monster.</summary>
    /// <param name="timeToKill">Seconds to kill it.</param>
    /// <param name="timeToDie">Seconds it would need to kill the hero.</param>
    public void CountKill(double timeToKill, double timeToDie)
    {
        _totalKills++;
        _levelKills++;
        _levelTtk += timeToKill;
        _levelTtd += Math.Min(timeToDie, 3600d);
    }

    /// <summary>Gets whether a realm tier is above the highest recorded one.</summary>
    /// <param name="tier">Realm tier.</param>
    /// <returns><see langword="true"/> for a new realm.</returns>
    public bool IsNewRealm(int tier) => tier > _reachedRealmTier;

    /// <summary>Records every realm up to <paramref name="tier"/> as reached now.</summary>
    /// <param name="tier">Realm tier.</param>
    /// <param name="skillRank">Highest skill rank trained.</param>
    public void ReachRealm(int tier, int skillRank)
    {
        for (int r = _reachedRealmTier + 1; r <= tier && r < _realmReachHours.Length; r++)
        {
            _realmReachHours[r] = _state.Seconds / 3600d;
            _realmReachKills[r] = _totalKills;
            _realmSnapshots[r] = _state.Hero.Clone();
            _realmSkillRanks[r] = skillRank;
        }

        _reachedRealmTier = tier;
    }

    /// <summary>Starts counting the level the hero just reached.</summary>
    public void BeginLevel()
    {
        _levelStartSeconds = _state.Seconds;
        _levelStartMining = _state.MiningSeconds;
        _levelStartSource = _state.SourceSeconds;
        _levelKills = 0;
        _levelTtk = 0d;
        _levelTtd = 0d;
        _snapshots[_state.Hero.Level] = _state.Hero.Clone();
    }

    /// <summary>Writes the row of the level the hero is leaving.</summary>
    /// <param name="gear">Worn tiers, slot by slot.</param>
    public void CloseLevel(string gear)
    {
        ItemSlot weapon = _state.Hero.Weapon;
        _snapshots[_state.Hero.Level] = _state.Hero.Clone();
        int realmTier = _progression.PowerRealms.ResolveTier(_state.Hero.Power);
        // At veins: the minutes mined, and the gathering share of the time spent hunting.
        double seconds = _state.Seconds - _levelStartSeconds;
        double mined = _state.MiningSeconds - _levelStartMining;
        double hunting = seconds - mined - (_state.SourceSeconds - _levelStartSource);
        _levels.Add(new LevelRow(
            _state.Hero.Level,
            _state.Hero.Power,
            realmTier,
            _levelStartSeconds / 3600d,
            seconds / 3600d,
            (mined + (_gatherShare * hunting)) / 3600d,
            _levelKills,
            _levelKills == 0 ? 0d : _levelTtk / _levelKills,
            _levelKills == 0 ? 0d : _levelTtd / _levelKills,
            _state.Wallet.Gold,
            gear,
            ItemEnhancementPolicy.GetUpgradeLevel(in weapon),
            weapon.Enchantments.Count));
    }
}
