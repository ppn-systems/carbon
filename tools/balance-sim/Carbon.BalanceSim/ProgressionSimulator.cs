// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Linq;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Enhancement;
using Carbon.Primitives.Random;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// Plays one average character from equivalent stage 1 (<c>Power = 100</c>) to <see cref="BalanceProfile.TargetLevel"/>,
/// kill by kill, against the real ADR-080 config: land spawn tables and elite/rank rolls, uncapped <c>SM + TN</c> kill
/// rewards, Power Realm-gated 9-attribute TN allocation, 7-rank timed skill training, loot rolls with rank bonus rolls,
/// repair, death gold loss, boss lairs, tier gear + accessories crafted without level locks, stock-first alchemy/station
/// crafting of potions, scrolls and masonry, and the real <see cref="ForgeEnhancer"/> and <see cref="Enchanter"/>.
/// It runs the loop of hours and stages; what the character does in them is in the parts it calls.
/// Deterministic for a given <see cref="BalanceProfile.RunKey"/>.
/// </summary>
internal sealed class ProgressionSimulator
{
    private const int MaxSimulationSteps = 180_000;

    private readonly BalanceProfile _profile;
    private readonly ProgressionConfig _progression;
    private readonly CombatModel _combat;
    private readonly GearLadder _ladder;
    private readonly BandLedger _ledger;
    private readonly CharacterState _state;
    private readonly Purse _purse;
    private readonly Training _training;
    private readonly RunRecord _record;
    private readonly FarmPlan _farmPlan;
    private readonly RepairBench _bench;
    private readonly Wardrobe _wardrobe;
    private readonly GearMilestones _milestones;
    private readonly Forging _forging;
    private readonly ReagentBench _reagents;
    private readonly Supplies _supplies;
    private readonly Gathering _gathering;
    private readonly OreShortage _shortage;
    private readonly Hunting _hunting;
    private readonly QuestLine _quests;
    private readonly TowerClimb _tower;
    private readonly WorldBossTurns _worldBoss;
    private readonly MapDigs _maps;

    public ProgressionSimulator(BalanceContent content, BalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(profile);
        GameEconomy economy = content.Economy;
        GameplayKey key = RunKey(profile.RunKey);
        CraftPlanner planner = new(economy);
        _profile = profile;
        _progression = content.Progression;
        _combat = new CombatModel(content);
        _ladder = new GearLadder(economy.Items, profile.TargetLevel, economy.ItemRules.ItemSets);
        _ledger = new BandLedger(_ladder);
        _state = new CharacterState(_combat, new Wallet(Forging.OwnerId, economy.Config.Currencies.GoldCap, economy.Config.Currencies.DiamondCap, _ledger));
        _purse = new Purse(profile, economy, _state, _ledger);
        _training = new Training(profile, _progression, _state);
        _record = new RunRecord(profile, _progression, _state);
        VeinField veins = new(content, profile);
        _farmPlan = new FarmPlan(content, _ladder, planner, _state, veins);
        Workshop workshop = new(economy, planner, _state, _purse, _farmPlan);
        _bench = new RepairBench(economy, _state, workshop);
        _milestones = new GearMilestones(_ladder, planner, _state);
        _wardrobe = new Wardrobe(profile, economy, _ladder, _state, _purse, workshop, _farmPlan, _milestones);
        _forging = new Forging(profile, economy, _ladder, planner, _state, _purse, workshop, _wardrobe, key);
        _reagents = new ReagentBench(economy, _ladder, planner, _state, _purse, workshop, _farmPlan, _wardrobe);
        _supplies = new Supplies(economy, _ladder, _state, _purse, workshop, _wardrobe);
        _gathering = new Gathering(profile, economy, _ladder, _state, veins);
        _shortage = new OreShortage(_ladder, _state, _wardrobe, _forging, new OreDemand(economy, veins));
        PowerIncome power = new(_state, _training);
        _maps = new MapDigs(content, profile, _state, key);
        _tower = new TowerClimb(content, profile, _state, new TowerFloorClock(content, _combat));
        _worldBoss = new WorldBossTurns(content, profile, _state, _combat, power, key);
        _quests = new QuestLine(content, profile, _state, power, () => _tower.HighestCleared, () => _worldBoss.Kills);
        Spoils spoils = new(content, _state, power, new KillPower(content.Creatures.Spawning.Ranks, content.Progression), _maps, key);
        _hunting = new Hunting(content, profile, _combat, _ladder, _state, _record, _farmPlan, _gathering, spoils);
    }

    /// <summary>Gets the gear ladder the run climbs.</summary>
    public GearLadder Ladder => _ladder;

    /// <summary>Gets the fight model.</summary>
    public CombatModel Combat => _combat;

    /// <summary>Gets what the character wears.</summary>
    internal Wardrobe Wardrobe => _wardrobe;

    /// <summary>Gets the forge.</summary>
    internal Forging Forging => _forging;

    /// <summary>Gets the simulated character.</summary>
    internal CharacterState State => _state;

    /// <summary>Builds the gameplay roll key of a run label (the simulator's seed).</summary>
    /// <param name="label">Run label.</param>
    /// <returns>Roll key.</returns>
    public static GameplayKey RunKey(ulong label)
    {
        Span<byte> bytes = stackalloc byte[GameplayKey.SizeInBytes];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, label);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes[8..], ~label * 0x9E3779B97F4A7C15UL);
        return GameplayKey.FromBytes(bytes);
    }

    /// <summary>Runs the game from stage 1 (<c>Power = 100</c>) to <see cref="BalanceProfile.TargetLevel"/>.</summary>
    /// <returns>The measurements.</returns>
    public SimulationResult Run()
    {
        this.OnLevelReached();
        _record.Start();
        double tick = _profile.TickMinutes * 60d;
        double next = tick;
        int steps = 0;
        Action<double> afterFight = this.AfterFight;
        while (_state.Hero.Level < _profile.TargetLevel && steps++ < MaxSimulationSteps)
        {
            _hunting.HuntOne(_wardrobe.LowestBest, afterFight);
            if (_state.Seconds >= next)
            {
                this.Tick(tick / 3600d, afterFight);
                next += tick;
            }
        }

        _training.Advance();
        _training.SpendPotential();
        _record.CloseLevel(_wardrobe.GearText());
        _ledger.Close(_state.Hero.Level, _state.Seconds / 3600d, _state.SourceSeconds / 3600d, _state.Wallet.Gold);
        return this.Result();
    }

    // One interval beside the fighting. The order is part of the run: each step spends what the ones before it left.
    private void Tick(double hours, Action<double> afterFight)
    {
        int level = _state.Hero.Level;
        _purse.EstimateIncome(hours);

        _training.Advance();
        _training.SpendPotential();

        _gathering.Gather(level, _wardrobe.LowestWorn, hours, _shortage.ByVein());
        _hunting.Die(level, hours);
        _hunting.FightBosses(level, hours, afterFight);
        _tower.Collect();
        _worldBoss.Collect();
        _maps.Dig();
        _quests.Collect(_state.Hero.Level);
        this.Breakthroughs();
        _purse.SellSurplus();
        _farmPlan.Clear();
        _farmPlan.BankExpiringKitMaterials(_wardrobe.LowestBest);
        _reagents.PrepareTargetKit();
        _wardrobe.UpgradeGear();
        _wardrobe.UpgradeAccessories();
        _forging.Forge();
        _forging.Enchant();
        _supplies.Stock(level, hours);
        _purse.SellSurplus();
        _hunting.BeginInterval();
    }

    // The realm and stages a kill reached, then the wear of the fight on the weapon.
    private void AfterFight(double fightSeconds)
    {
        this.Breakthroughs();

        // A weapon that breaks for want of repairs is gone: the best one the character can still make takes its place.
        if (_bench.WearWeapon(fightSeconds))
        {
            _wardrobe.LoseWeapon();
            _wardrobe.RecoverBrokenWeapon();
        }
    }

    // The realm and stages the Power has reached.
    private void Breakthroughs()
    {
        PowerRealmTierConfig realm = _progression.PowerRealms.Resolve(_state.Hero.Power);
        if (_record.IsNewRealm(realm.Tier))
        {
            _training.Advance();
            _training.SpendPotential();
            _record.ReachRealm(realm.Tier, _training.HighestRank);
        }

        int newStage = Math.Min(_profile.TargetLevel, _progression.StagePower.GetEquivalentStage(_state.Hero.Power));
        while (_state.Hero.Level < newStage)
        {
            _record.CloseLevel(_wardrobe.GearText());
            _state.Hero.Level++;
            this.OnLevelReached();
        }
    }

    private void OnLevelReached()
    {
        _training.SpendPotential();
        _ledger.Close(_state.Hero.Level - 1, _state.Seconds / 3600d, _state.SourceSeconds / 3600d, _state.Wallet.Gold);
        if (_state.Hero.Level == 1 || _ladder.RequiredLevel.Contains(_state.Hero.Level))
        {
            _wardrobe.UpgradeGear();
            _wardrobe.UpgradeAccessories();
        }

        _record.BeginLevel();
    }

    private SimulationResult Result()
    {
        PowerRealmTierConfig finalRealm = _progression.PowerRealms.Resolve(_state.Hero.Power);
        return new SimulationResult
        {
            Profile = _profile,
            Levels = _record.Levels,
            GoldBands = _ledger.Rows,
            GearTiers = [.. Enumerable.Range(1, _ladder.TierCount).Select(t => _milestones.Row(t, _forging.ForgeTargetLevel(t), _forging.FullEnchantLevel(t)))],
            Snapshots = _record.Snapshots,
            RealmReachHours = _record.RealmReachHours,
            RealmReachKills = _record.RealmReachKills,
            RealmSnapshots = _record.RealmSnapshots,
            RealmSkillRanks = _record.RealmSkillRanks,
            Stock = _state.Stock,
            TotalHours = _state.Seconds / 3600d,
            FinalPower = _state.Hero.Power,
            FinalPotential = _state.Hero.Potential + _training.ReservedPotential,
            FinalSpentPotential = _state.Hero.SpentPotential + _training.SpentOnSkills,
            FinalRealmTier = finalRealm.Tier,
            FinalRealmCode = finalRealm.Code,
            SkillsTrained = _training.SkillsTrained,
            HighestSkillRank = _training.HighestRank,
            BossKills = _hunting.BossKills,
            BossAbandoned = _hunting.BossAbandoned,
            Deaths = _hunting.Deaths,
            ForgeDestroys = _forging.Destroys,
        };
    }
}
