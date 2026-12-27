// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Creatures.Definitions;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The pace each species patrols at, from the monster catalog the client holds. The server walks a patrol at
/// <see cref="Share"/> of a species' speed and chases at all of it.
/// </summary>
internal sealed class PatrolPaces
{
    /// <summary>Share of its speed a monster patrols at.</summary>
    public const float Share = 0.6f;

    private readonly Dictionary<ushort, float> _paces = new(64);
    private MonsterCatalog? _read;

    /// <summary>Gets the patrol pace of <paramref name="archetype"/>, or 0 when the catalog does not know it.</summary>
    public float Of(MonsterCatalog catalog, ushort archetype)
    {
        if (!ReferenceEquals(_read, catalog))
        {
            _read = catalog;
            _paces.Clear();
            foreach (MonsterDefinition monster in catalog.Definitions)
            {
                _paces[monster.ArchetypeId] = monster.Stats.Speed * Share;
            }
        }

        return _paces.GetValueOrDefault(archetype);
    }
}
