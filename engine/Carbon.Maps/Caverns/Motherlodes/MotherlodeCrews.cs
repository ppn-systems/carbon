// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>
/// Who has taken part in the stage of each motherlode that is being broken (ADR-194 D8): each of them gets a share of their
/// own when it breaks, so that a group loses nothing by helping. Not stored: after a restart only those who strike again
/// count.
/// </summary>
public sealed class MotherlodeCrews
{
    private readonly Dictionary<(int X, int Y), List<Guid>> _crews = [];

    /// <summary>Counts a character who struck the mass on a tile.</summary>
    public void Join((int X, int Y) lode, Guid character)
    {
        if (!_crews.TryGetValue(lode, out List<Guid>? crew))
        {
            _crews[lode] = crew = [];
        }

        if (!crew.Contains(character))
        {
            crew.Add(character);
        }
    }

    /// <summary>Gets how many take part in the stage being broken.</summary>
    public int CountOf((int X, int Y) lode) => _crews.TryGetValue(lode, out List<Guid>? crew) ? crew.Count : 0;

    /// <summary>
    /// Writes those of the stage that just broke to <paramref name="into"/> and starts the next stage with nobody.
    /// </summary>
    public void Take((int X, int Y) lode, List<Guid> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        into.Clear();
        if (_crews.Remove(lode, out List<Guid>? crew))
        {
            into.AddRange(crew);
        }
    }
}
