// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Simulation.Clock;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// The order of one tick, written once: the steps under the world lock, then those that send what the tick staged. A new
/// feature that ticks adds one line at its place. Built once per world, so a tick allocates nothing for it.
/// </summary>
internal sealed class WorldTickOrder
{
    private const float SpoilageStepSeconds = 1f;

    private readonly WorldStep[] _locked;
    private readonly WorldStep[] _unlocked;

    /// <summary>Initializes the two lists over the parts of one world.</summary>
    public WorldTickOrder(WorldFeatures world)
    {
        ArgumentNullException.ThrowIfNull(world);
        float dt = 1f / world.TickRate;
        ulong Tick() => world.Clock.CurrentTick;
        bool IsNewSecond() => (Tick() % world.TickRate) == 0UL;

        _locked =
        [
            new("clock", world.Clock.Advance),
            new("bounds", world.Bounds.KeepPlayersInsideLocked),
            new("move-inputs", world.MoveInputs.DrainLocked),
            // ADR-017: mutating requests submitted since the last tick run first, in arrival order.
            new("commands", () => world.CommandExecutor.Drain(world.Commands)),
            new("trade", world.Trade.DrainLocked),
            new("wandering-trader", () => { if (IsNewSecond()) { world.Wanderer.UpdateLocked(); } }),
            new("seasons", () => { if (IsNewSecond()) { world.SeasonStep.StepLocked(); } }),
            new("wheel-spins", world.LuckyWheel.DrainLocked),
            new("furnace-commands", world.Furnaces.DrainLocked),
            new("furnaces", () => world.FurnaceRound.TickLocked(Tick())),
            new("chest-commands", world.Chests.DrainLocked),
            new("chests", () => world.ChestRound.TickLocked(Tick())),
            new("guild-vault-commits", world.GuildVault.Commits.DrainLocked),
            new("auction-commits", world.Auction.Commits.DrainLocked),
            new("mail-commits", world.Mail.Commits.DrainLocked),
            new("player-trade-commands", world.PlayerTrade.DrainLocked),
            new("player-trade", world.TradeWatch.TickLocked),
            new("duel-commands", world.Duels.DrainLocked),
            new("duels", world.DuelRounds.TickLocked),
            // The war is attached after the world is built.
            new("war-commands", () => world.Warfield.War?.Inbox.DrainLocked()),
            new("war", () => world.Warfield.War?.Round.TickLocked()),
            new("chat-nearby", world.Chat.DrainNearbyLookupsLocked),
            new("chat-fees", world.Chat.DrainFeeChargesLocked),
            new("admin", world.Admin.DrainLocked),
            new("player-preparation", () => world.Preparation.StepLocked(dt)),
            new("lunar-events", world.LunarEvents.StepLocked),
            new("weather", world.WeatherSchedule.StepLocked),
            new("night", world.Night.StepLocked),
            new("rain", world.RainOnFire.ExtinguishLocked),
            new("monster-watch", world.MonsterWatch.StepLocked),
            new("villager-rest", world.VillagerRest.RestUnloaded),
            // Before the simulation: the AI and the attacks of this tick see what it decided.
            new("stalking", () => world.Stalking?.StepLocked()),
            new("simulation", () => world.Simulation.Tick(new FixedTickArgs(Tick(), dt, Tick() * dt))),
            new("status-pulses", world.StatusPulses.ProcessStatusPulsesLocked),
            new("survival-events", world.SurvivalEvents.ProcessLocked),
            new("oxygen", () => world.Oxygen.Step(world.Players, dt)),
            new("food-spoilage", () => { if (IsNewSecond()) { world.Spoilage.AdvanceLocked(SpoilageStepSeconds); } }),
            new("monster-attack-utilities", world.MonsterCries.ProcessAttackUtilities),
            new("map-study", world.MapStudy.StepLocked),
            new("treasure-hunts", world.Hunts.StepLocked),
            new("treasure-prizes", world.Prizes.StepLocked),
            new("miner-caches", () => { if (IsNewSecond()) { world.MinerCaches.StepLocked(); } }),
            new("base-defence", world.BaseDefence.TickLocked),
            // Once a second the boss, then the claims it may have made, then the status that shows what was paid.
            new("world-boss", () =>
            {
                world.WorldBossCall?.StepLocked();
                world.WorldBoss?.StepLocked();
                if (IsNewSecond())
                {
                    world.WorldBoss?.StepSecondLocked();
                }
            }),
            new("world-boss-claims", () => { if (IsNewSecond()) { world.WorldBossClaims.PayLocked(); } }),
            new("world-boss-status", () => { if (IsNewSecond()) { world.WorldBossStatus.SendLocked(); } }),
            // Before the births are bound, so that a pack is told the tick it comes out.
            new("motherlode-packs", world.MotherlodePacks.StepLocked),
            new("great-rocks", world.GreatRocks.StepLocked),
            // After the deaths of the tick are known to it, before the births are bound.
            new("outposts", () => world.Outposts?.StepLocked()),
            new("sea-places", () => world.SeaWatches?.StepLocked()),
            new("spawned-monsters", world.MonsterBirths.BindSpawned),
            // After the births: the leader has its network number.
            new("outpost-leaders", () => world.Outposts?.NameLocked()),
            new("monster-attack-phases", world.AttackAnnouncements.QueueAttackPhases),
            new("projectiles", () => world.Projectiles.Step(world.ProjectileImpacts)),
            // Before the attacks are taken: an attack breaks a journey being prepared (ADR-187 D2).
            new("journey-acts", world.JourneyWatch.NoticeActsLocked),
            new("player-attacks", world.PlayerAttacks.StepLocked),
            new("pets", () => world.Pets.StepLocked(dt)),
            new("building-jobs", () => world.BuildJobs.Step(dt)),
            new("auto-doors", world.DoorRound.Step),
            new("siege", world.Siege.Step),
            new("lightning", world.Lightning.StepLocked),
            // Before the despawns, so that a monster a blast kills leaves in the tick it went off.
            new("blasts", world.Blasts.StepLocked),
            new("despawns", world.Despawns.StepLocked),
            new("fishing", world.Fishing.StepLocked),
            new("harvest-saves", () => world.HarvestSaves?.Step()),
            new("tower-keeper", world.TowerKeeper.DrainTowerPaymentsLocked),
            new("tower", () => world.Tower?.StepTowerLocked()),
            new("rift", () => world.Rift?.StepRiftLocked()),
            new("rift-payouts", world.RiftPayouts.StepLocked),
            new("prop-regrowth", world.PropRegrowth.StepLocked),
            new("motherlode-regrowth", () => { if (IsNewSecond()) { world.MotherlodeRegrowth.StepLocked(); } }),
            // Everything that changes a body runs before the round of telling, or whoever was served first never hears it.
            new("player-upkeep", world.Upkeep.StepLocked),
            // After the upkeep, which regenerates health.
            new("shrines", world.Shrines.StepLocked),
            // After the upkeep and the blows: a soak broken this tick gives nothing.
            new("springs", world.Springs.StepLocked),
            new("journeys", world.JourneyWatch.StepLocked),
            // After everything that may break a bed, so that the same tick wakes its sleeper (ADR-206 D4).
            new("rest-disturbed", () => world.Rest.WakeDisturbedLocked(world.Players)),
            // After everything that may wake a sleeper.
            new("night-sleep", world.SleepWatch.StepLocked),
            new("linger", world.Linger.StepLocked),
            // After everything that may end a rest, the lingering cut off included.
            new("rest-news", world.RestNews.StepLocked),
            new("player-observation", world.Observation.StepLocked),
            new("clear-dirty", world.TickChanges.ClearDirtyFlags),
            new("swap-outbound", () =>
            {
                world.Outbound.Swap();
                world.Power.SwapLocked();
                world.JourneyDepartures.SwapLocked();
                world.LifecycleEvents.SwapBuffers();
                world.WayHome.SwapLocked();
            }),
        ];

        _unlocked =
        [
            new("outbound", () => world.Outbound.Dispatch(world.Sinks)),
            new("chat-invitations", () => world.Invitations.Send(world.Notices.Service)),
            new("guild-war", world.Warfield.DispatchGuildWar),
            new("world-boss", world.WorldBossAnnouncements.Dispatch),
            new("level-changes", () => world.Power.DispatchLevelChanges(world.Presence())),
            new("fast-travel", world.JourneyDepartures.Dispatch),
            new("arenas", world.ArenaDispatch.Dispatch),
            new("lifecycle-events", () => world.LifecycleEvents.DrainAndDispatch(world.LifecycleObserver())),
        ];
    }

    /// <summary>Gets the steps that run under the world lock, in order.</summary>
    public ReadOnlySpan<WorldStep> Locked => _locked;

    /// <summary>Gets the steps that run after the lock is released, in order.</summary>
    public ReadOnlySpan<WorldStep> Unlocked => _unlocked;

    /// <summary>Runs the steps under the lock. The caller holds it.</summary>
    public void RunLocked()
    {
        for (int i = 0; i < _locked.Length; i++)
        {
            _locked[i].Run();
        }
    }

    /// <summary>Runs the steps that send. The caller does not hold the lock.</summary>
    public void RunUnlocked()
    {
        for (int i = 0; i < _unlocked.Length; i++)
        {
            _unlocked[i].Run();
        }
    }
}
