// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>An operator grants money, power and levels. Call under the world lock.</summary>
internal sealed class AdminGrants(
    AdminTargets targets,
    IWorldClock clock,
    BagReplicator replicator,
    PowerAwardService power,
    ICharacterChanges characters,
    IWornGear gear,
    WorldSimulation simulation) : IAdminAct
{
    public ReadOnlySpan<WorldAdminActionKind> Kinds =>
    [
        WorldAdminActionKind.ModifyGold,
        WorldAdminActionKind.ModifyDiamond,
        WorldAdminActionKind.AddExperience,
        WorldAdminActionKind.SetLevel,
    ];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        request.Kind == WorldAdminActionKind.ModifyGold ? this.ModifyCurrencyLocked(request, CurrencyKind.Gold)
        : request.Kind == WorldAdminActionKind.ModifyDiamond ? this.ModifyCurrencyLocked(request, CurrencyKind.Diamond)
        : request.Kind == WorldAdminActionKind.AddExperience ? this.AddXpLocked(request)
        : this.SetLevelLocked(request);

    private WorldAdminOutcome ModifyCurrencyLocked(WorldAdminRequest req, CurrencyKind kind)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        long delta = req.IntArg0;
        EconomyOutcome econ = delta >= 0L
            ? target.Wallet.TryCredit(kind, delta, CurrencyReason.Admin, clock.CurrentTick)
            : target.Wallet.TrySpend(kind, -delta, CurrencyReason.Admin, clock.CurrentTick);
        if (!econ.IsOk)
        {
            return WorldAdminOutcome.Failed(OpStatus.Conflict);
        }

        target.IsPersistenceDirty = true;
        replicator.StageWallet(target);

        long newBalance = kind == CurrencyKind.Gold ? target.Wallet.Gold : target.Wallet.Diamonds;
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            delta.ToString(CultureInfo.InvariantCulture),
            newBalance.ToString(CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome AddXpLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        ulong amount = (ulong)Math.Clamp(req.IntArg0, 1L, long.MaxValue);
        power.GrantAsStated(target, amount);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            amount.ToString(CultureInfo.InvariantCulture),
            target.SourceCharacter.Name,
            target.Power.ToString(CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome SetLevelLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        ulong desired = (ulong)Math.Clamp(req.IntArg0, 1L, long.MaxValue);
        bool powerChanged = target.Power != desired;
        target.Power = desired;
        (float Health, float Mana, float Stamina) previousMax = VitalPools.Capture(target);
        gear.RecomputeStats(target);
        VitalPools.AddGrowth(simulation, target, previousMax);
        target.IsStatsDirty = true;
        characters.MarkDirty(target, inventoryChanged: false);
        if (powerChanged)
        {
            power.StageLevelChange(target);
        }
        gear.BroadcastEquipment(target);

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, desired.ToString(CultureInfo.InvariantCulture));
    }
}
