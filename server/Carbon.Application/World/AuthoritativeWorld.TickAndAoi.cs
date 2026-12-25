// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Clock;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public void StepFixedTick()
    {
        lock (_gate)
        {

            _clock.Advance();
            float dt = 1f / this.TickRate;
            _bounds.KeepPlayersInsideLocked();

            _moveInputs.DrainLocked();

            // ADR-017: mutating requests submitted since the last tick run first, in arrival order.
            _commandExecutor.Drain(_commands);

            _trade.DrainLocked();
            if ((_clock.CurrentTick % this.TickRate) == 0UL)
            {
                _wanderer.UpdateLocked(_clock.CurrentTick);
                _seasons.UpdateLocked(_clock.CurrentTick);
            }

            _luckyWheel.DrainSpinsLocked();
            _furnaces.DrainLocked();
            _furnaces.TickLocked(_clock.CurrentTick);
            _chests.DrainLocked();
            _chests.TickLocked(_clock.CurrentTick);
            _guildVault.Commits.DrainLocked();
            _auction.Commits.DrainLocked();
            _mail.Commits.DrainLocked();
            _playerTrade.DrainLocked();
            _playerTrade.TickLocked();
            _duels.DrainLocked();
            _duels.TickLocked();
            this.War?.Inbox.DrainLocked();
            this.War?.Round.TickLocked();
            _chat.DrainNearbyLookupsLocked();
            _chat.DrainFeeChargesLocked();
            _admin.DrainLocked();

            _preparation.StepLocked(dt);

            _lunarEvents.StepLocked();

            _weather.StepWeatherLocked();

            _night.StepLocked();
            _weather.ExtinguishInRainLocked();
            _monsterWatch.StepLocked();
            _villagerRest.RestUnloaded();
            _simulation.Tick(new FixedTickArgs(_clock.CurrentTick, dt, _clock.CurrentTick * dt));
            _statusPulses.ProcessStatusPulsesLocked();
            _survival.ProcessSurvivalEventsLocked(_death, _bouts);
            _oxygen.Step(_players, dt);
            if ((_clock.CurrentTick % this.TickRate) == 0UL)
            {
                _survival.AdvanceFoodSpoilageLocked(SpoilageStepSeconds);
            }
            _monsterSpawns.ProcessAttackUtilities();
            _treasure.StepTreasureLocked();
            _baseDefence.StepDefenceLocked();
            _worldBoss.StepLocked();
            _monsterSpawns.BindSpawned();
            _monsterSpawns.QueueAttackPhases();

            _projectiles.Step(_projectileImpacts);

            _playerAttacks.StepLocked();

            _petStep.StepLocked(dt);
            _building.StepJobs(dt);
            _doors.StepAutoDoorsLocked();
            _siege.Step();
            _weather.StepLightningLocked(_blows);
            _despawns.StepLocked();
            _fishing.StepLocked();
            _fields?.Pace?.Step();
            _tower.StepTowerLocked();
            _rift.StepRiftLocked();
            _riftPayoutStep.StepLocked(_clock.CurrentTick);

            _propRegrowth.StepLocked();

            _observation.StepLocked();

            _shrines.StepLocked(); // after the loop above, which regenerates health

            _linger.StepLocked();
            _replication.ClearDirtyFlags();

            this.SwapOutboundBuffersLocked();
        }

        this.DispatchPendingTickOutputs();
    }

    private void SwapOutboundBuffersLocked()
    {
        _outbound.Swap();
        _power.SwapLocked();
        _fastTravel.SwapLocked();
        _lifecycleEvents.SwapBuffers();
        _arenas.SwapLocked();
    }


}
