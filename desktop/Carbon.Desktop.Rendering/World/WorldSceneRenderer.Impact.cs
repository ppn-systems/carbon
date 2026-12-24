// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World;

public sealed partial class WorldSceneRenderer
{
    private readonly DyingMonsterView[] _impactDying = new DyingMonsterView[32];
    private IWorldReadModel? _impactWorld;

    /// <inheritdoc/>
    bool IImpactTargets.TryResolve(in StrikeImpactEvent hit, out ImpactTarget target) =>
        TryResolveImpact(_impactWorld, _art, _impactDying, in hit, out target);

    /// <summary>
    /// Finds the monster a hit landed on, among the living and the just killed, and the way from the attacker to it.
    /// Allocation-free.
    /// </summary>
    internal static bool TryResolveImpact(
        IWorldReadModel? world,
        VectorArt.IVectorArtLibrary? art,
        DyingMonsterView[] dying,
        in StrikeImpactEvent hit,
        out ImpactTarget target)
    {
        target = default;
        if (world is null || art is null)
        {
            return false;
        }

        Vector2? from = null;
        ushort archetype = 0;
        bool found = false;
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.NetworkId == hit.DefenderNetworkId && remote.Kind == EntityKind.Monster)
            {
                archetype = remote.ArchetypeId;
                found = true;
            }
            else if (remote.NetworkId == hit.AttackerNetworkId)
            {
                from = remote.Position;
            }
        }

        if (!found && hit.IsKilled)
        {
            int count = world.CopyDyingMonstersTo(dying);
            for (int i = 0; i < count; i++)
            {
                if (dying[i].Entity.NetworkId == hit.DefenderNetworkId)
                {
                    archetype = dying[i].Entity.ArchetypeId;
                    found = true;
                }
            }
        }

        if (!found || !art.TryGetMonster(archetype, out CompiledVectorRig? rig))
        {
            return false;
        }

        target = new ImpactTarget(rig.ImpactMaterial, from is Vector2 origin ? hit.WorldPosition - origin : Vector2.Zero);
        return true;
    }
}
