// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.WorldChat;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Catalog;

namespace Carbon.Application.World.Mounts;

/// <summary>What throws a rider off a mount or keeps them from getting on (ADR-105 D4/D5). Call under the world lock.</summary>
internal sealed class MountUnsaddling(
    IMountRiding riding,
    StatusEffectService statusEffects,
    WorldTables tables,
    WorldChatService notices)
{
    private const float DuelUnsaddledSeconds = 3600f;

    // ADR-105 D5: no riding in a duel. The status shows everyone the fighter is on foot; the duel's end restores the
    // effects held before it, which removes it.
    public void UnsaddleForDuelLocked(PlayerState state)
    {
        if (MountRules.CarriesMount(tables.ItemRules, state.Inventory))
        {
            _ = statusEffects.Apply(state.Entity, MountRules.UnsaddledEffectKey, StatusSource.HeavyHit, durationSeconds: DuelUnsaddledSeconds);
        }
    }

    // ADR-105 D4: a hit that lands throws the rider. It also marks a player on foot who carries a mount, so nobody gets
    // on in the middle of a fight.
    public void UnsaddleOnHitLocked(PlayerState victim)
    {
        if (!MountRules.CarriesMount(tables.ItemRules, victim.Inventory))
        {
            return;
        }

        bool thrown = riding.IsRidingLocked(victim);
        _ = statusEffects.Apply(victim.Entity, MountRules.UnsaddledEffectKey, StatusSource.HeavyHit);
        if (thrown)
        {
            notices.QueueSystemNoticeLocked(victim.Session.ConnectionId, SystemNoticeKind.Unsaddled, []);
        }
    }
}
