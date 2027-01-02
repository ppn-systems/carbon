// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Voices.Combat;
using Carbon.App.Audio.Voices.World;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.App.Audio;

/// <summary>One look at everyone in sight, shown to each voice that speaks of them. Allocation-free.</summary>
internal sealed class SightedRound(ActorVoices actors, ArrowVoice arrows, StatusVoice statuses, BossVoice boss, SurfacingVoice surfacing)
{
    /// <summary>Reads who is in sight this frame.</summary>
    public void Hear(IReadOnlyList<RemoteEntityView> remotes, Vector2 hero, bool inFire)
    {
        actors.Look();
        arrows.Look();
        statuses.Look();
        boss.Look();
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Projectile)
            {
                arrows.Observe(in entity);
                continue;
            }

            actors.Observe(in entity);
            statuses.Observe(in entity);
            boss.Observe(in entity, hero);
            surfacing.Observe(in entity, inFire);
        }

        arrows.Land();
        boss.Settle();
    }

    /// <summary>Forgets who was in sight, so that the next look is a first one.</summary>
    public void Forget()
    {
        actors.Forget();
        arrows.Forget();
        statuses.Forget();
        boss.ForgetSight();
    }
}
