// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;

namespace Carbon.BalanceSim;

/// <summary>Everything the report prints.</summary>
/// <param name="Run">The simulated run.</param>
/// <param name="Realms">Progression across all 12 Dark Fantasy Power Realms.</param>
/// <param name="Upgrades">Forge and enchant costs per tier.</param>
/// <param name="Builds">Legal builds, strongest first.</param>
/// <param name="Ladder">Tier N maxed vs tier N+1 and N+2.</param>
/// <param name="Combat">Damage and survival per stage band.</param>
/// <param name="Outliers">Per-monster time-to-kill per band.</param>
/// <param name="Materials">Material use.</param>
/// <param name="Violations">Flagged problems, critical first.</param>
/// <param name="Tower">Challenge tower fifth floors (ADR-225).</param>
internal sealed record BalanceReportData(
    SimulationResult Run,
    IReadOnlyList<PowerRealmRow> Realms,
    IReadOnlyList<UpgradeCostRow> Upgrades,
    IReadOnlyList<BuildRow> Builds,
    IReadOnlyList<LadderRow> Ladder,
    IReadOnlyList<CombatRow> Combat,
    IReadOnlyList<OutlierRow> Outliers,
    IReadOnlyList<MaterialRow> Materials,
    IReadOnlyList<Violation> Violations,
    IReadOnlyList<TowerRow> Tower)
{
    /// <summary>Gets the stages over the runs of the judged keys.</summary>
    public IReadOnlyList<StageMedian> Stages { get; init; } = [];

    /// <summary>Gets the growth of the far stages that meets the realm hours of the way up best.</summary>
    public double BestFarStageGrowth { get; init; }

    /// <summary>Gets the reward of a won base defence battle against 20 minutes of hunting (ADR-096 D6).</summary>
    public IReadOnlyList<DefenceRewardRow> Defence { get; init; } = [];

    /// <summary>Gets the old chest of a freed outpost against 20 minutes of hunting (ADR-205 D9).</summary>
    public IReadOnlyList<DefenceRewardRow> OutpostChests { get; init; } = [];

    /// <summary>Gets the chest of a wreck or a sunken temple against 20 minutes of hunting (ADR-211 D5).</summary>
    public IReadOnlyList<DefenceRewardRow> SeaChests { get; init; } = [];

    /// <summary>Gets an hour of gathering below against one on the surface (ADR-227 D11).</summary>
    public IReadOnlyList<BelowRow> Below { get; init; } = [];

    /// <summary>Gets a world boss share against 15 minutes of hunting (ADR-102 D6).</summary>
    public IReadOnlyList<WorldBossRow> WorldBoss { get; init; } = [];
    /// <summary>Gets the hours each event's shop takes (ADR-109 D3).</summary>
    public IReadOnlyList<SeasonShopRow> SeasonShops { get; init; } = [];

    /// <summary>Gets the party rift tiers (ADR-106).</summary>
    public IReadOnlyList<RiftRow> Rifts { get; init; } = [];

    /// <summary>Gets the gold per hour of every income source other than hunting, by stage band.</summary>
    public IReadOnlyList<IncomeSourceRow> Income { get; init; } = [];

    /// <summary>Gets what a lucky wheel ticket is worth, which the bounties count.</summary>
    public double TicketValue { get; init; }

    /// <summary>Gets what the great rocks of each band are worth (ADR-228 D3).</summary>
    public IReadOnlyList<GreatRockRow> GreatRocks { get; init; } = [];

    /// <summary>Gets the boss signature items.</summary>
    public IReadOnlyList<SignatureRow> Signatures { get; init; } = [];

    /// <summary>Gets the hunting of the underworld against the surface's, level by level (ADR-227).</summary>
    public IReadOnlyList<UnderworldRow> Underworld { get; init; } = [];

    /// <summary>Gets the levels a monster below is above the tile over it.</summary>
    public int UnderworldLevelOffset { get; init; }

    /// <summary>Gets how far round a hunting ground below the ruins' chests are counted, in tiles.</summary>
    public double RuinReachTiles { get; init; }

    /// <summary>Gets the critical violations: the tool and CI fail on any of them.</summary>
    public IEnumerable<Violation> Critical => this.Violations.Where(v => v.Severity == Severity.Critical);
}
