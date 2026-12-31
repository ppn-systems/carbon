// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

/// <summary>
/// Finds the monster a hit landed on, among the living and the just killed, and the way from the attacker to it.
/// Allocation-free after construction.
/// </summary>
internal sealed class ImpactTargetResolver : IImpactTargets
{
    private readonly DyingMonsterView[] _dying = new DyingMonsterView[32];
    private IWorldTerrainView? _living;
    private IWorldDyingMonsterView? _killed;
    private IVectorArtLibrary? _art;

    /// <summary>Sets what the next hits are looked up in.</summary>
    /// <param name="living">The entities in view.</param>
    /// <param name="killed">The monsters still playing their death.</param>
    /// <param name="art">The monster art, which names each material.</param>
    public void Bind(IWorldTerrainView living, IWorldDyingMonsterView killed, IVectorArtLibrary? art)
    {
        _living = living;
        _killed = killed;
        _art = art;
    }

    /// <inheritdoc/>
    public bool TryResolve(in StrikeImpactEvent hit, out ImpactTarget target)
    {
        target = default;
        if (_living is null || _killed is null || _art is null)
        {
            return false;
        }

        Vector2? from = null;
        ushort archetype = 0;
        float radius = 0f;
        bool found = false;
        IReadOnlyList<RemoteEntityView> remotes = _living.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.NetworkId == hit.DefenderNetworkId && remote.Kind == EntityKind.Monster)
            {
                archetype = remote.ArchetypeId;
                radius = remote.Radius;
                found = true;
            }
            else if (remote.NetworkId == hit.AttackerNetworkId)
            {
                from = remote.Position;
            }
        }

        // A hit that did not kill can be read in the same frame as the one that did: its monster is already dying.
        if (!found)
        {
            int count = _killed.CopyDyingMonstersTo(_dying);
            for (int i = 0; i < count; i++)
            {
                if (_dying[i].Entity.NetworkId == hit.DefenderNetworkId)
                {
                    archetype = _dying[i].Entity.ArchetypeId;
                    radius = _dying[i].Entity.Radius;
                    found = true;
                }
            }
        }

        if (!found || !_art.TryGetMonster(archetype, out CompiledVectorRig? rig))
        {
            return false;
        }

        target = new ImpactTarget(rig.ImpactMaterial, from is Vector2 origin ? hit.WorldPosition - origin : Vector2.Zero, radius);
        return true;
    }
}
