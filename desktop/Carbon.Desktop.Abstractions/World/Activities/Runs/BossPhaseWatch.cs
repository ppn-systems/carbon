// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>
/// Says when a boss has fallen into its next phase (<see cref="BossPhase"/>). A phase is entered once, also when health goes
/// up and down across its share; a boss first seen in a phase never enters it. Fixed storage, no allocation.
/// </summary>
public sealed class BossPhaseWatch
{
    private const int Tracked = 16;

    private readonly ulong[] _ids = new ulong[Tracked];
    private readonly byte[] _passed = new byte[Tracked];
    private int _next;

    /// <summary>Takes the health of boss <paramref name="networkId"/> and says whether it has just entered a further phase.</summary>
    /// <param name="networkId">The boss.</param>
    /// <param name="health">Its health, above 0.</param>
    /// <param name="maxHealth">Its maximum health, above 0.</param>
    /// <param name="rage">Whether it is enraged.</param>
    public bool Passes(ulong networkId, float health, float maxHealth, out bool rage)
    {
        byte under = (byte)BossPhase.Resolve(MonsterRank.Boss, health, maxHealth);
        rage = BossEnrage.IsEnraged(MonsterRank.Boss, health, maxHealth);
        for (int i = 0; i < Tracked; i++)
        {
            if (_ids[i] == networkId)
            {
                if (under <= _passed[i])
                {
                    return false;
                }

                _passed[i] = under;
                return true;
            }
        }

        // First sight: what it is already under is not news. The oldest entry gives way.
        _ids[_next] = networkId;
        _passed[_next] = under;
        _next = (_next + 1) % Tracked;
        return false;
    }
}
