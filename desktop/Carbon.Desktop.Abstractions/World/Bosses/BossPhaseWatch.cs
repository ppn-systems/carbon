// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Bosses;

/// <summary>
/// Says when a boss has fallen into its next phase (under 70 % and under 45 % of its health). A share is passed once, also
/// when health goes up and down across it; a boss first seen under a share never passes it. Fixed storage, no allocation.
/// </summary>
public sealed class BossPhaseWatch
{
    /// <summary>The first share of health.</summary>
    public const float SecondShare = 0.7f;

    /// <summary>The share a boss rages under.</summary>
    public const float RageShare = 0.45f;

    private const int Tracked = 16;

    private readonly ulong[] _ids = new ulong[Tracked];
    private readonly byte[] _passed = new byte[Tracked];
    private int _next;

    /// <summary>Takes the health of boss <paramref name="networkId"/> and says whether it has just passed a share.</summary>
    /// <param name="networkId">The boss.</param>
    /// <param name="health">Its health over its maximum.</param>
    /// <param name="rage">Whether the share passed is the one it rages under.</param>
    public bool Passes(ulong networkId, float health, out bool rage)
    {
        byte under = health < RageShare ? (byte)2 : health < SecondShare ? (byte)1 : (byte)0;
        rage = under == 2;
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
