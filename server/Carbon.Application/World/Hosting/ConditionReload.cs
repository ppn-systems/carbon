// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;

namespace Carbon.Application.World.Hosting;

/// <summary>The part of a reload that changes statuses and stamina. Call under the world lock.</summary>
internal sealed class ConditionReload(StatusEffectService statusEffects, MonsterHitStatuses monsterHits, StaminaService stamina)
{
    public void ApplyLocked(WorldCatalogSnapshot snapshot)
    {
        if (snapshot.StatusEffects is not null)
        {
            statusEffects.Reconfigure(snapshot.StatusEffects);
            monsterHits.RebuildProcTable();
        }

        if (snapshot.Stamina is not null)
        {
            stamina.Reconfigure(snapshot.Stamina);
        }
    }
}
