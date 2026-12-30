// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Economy.Loot;

namespace Carbon.Application.World.Loot;

/// <summary>
/// Which stacks a walker collects: those in auto-collect range and past their grace. What the walker threw away waits
/// until it has walked beyond <see cref="GroundDrop.DropperRearmRadius"/> of it once, so a dropped item is not sucked
/// straight back into the bag. Called only from inside the world tick lock; allocation-free per tick.
/// </summary>
internal sealed class GroundLootWalkover
{
    private const int QueryBuffer = 64;

    private readonly GroundLootBook _book;
    private readonly IWorldClock _clock;
    private readonly List<ulong> _unrearmed = new(16);
    private readonly List<LocatedDrop> _near = new(QueryBuffer);

    /// <summary>Initializes a new instance of the <see cref="GroundLootWalkover"/> class.</summary>
    public GroundLootWalkover(GroundLootBook book, IWorldClock clock)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <summary>Watches a thrown stack until its dropper has walked away from it.</summary>
    public void Watch(ulong networkId) => _unrearmed.Add(networkId);

    /// <summary>Adds to <paramref name="output"/> the stacks <paramref name="collector"/> collects at <paramref name="position"/>.</summary>
    public void Collect(Vector2 position, Guid collector, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (_book.Count == 0)
        {
            _unrearmed.Clear();
            return;
        }

        this.Rearm(position, collector);

        ulong now = _clock.CurrentTick;
        _book.Near(position, GroundDrop.AutoCollectRadius, QueryBuffer, _near);
        for (int i = 0; i < _near.Count; i++)
        {
            LocatedDrop located = _near[i];
            if (located.Drop.IsCollectedByWalking(collector, now, located.DistanceSq(position)))
            {
                output.Add(located.NetworkId);
            }
        }
    }

    private void Rearm(Vector2 position, Guid collector)
    {
        for (int i = _unrearmed.Count - 1; i >= 0; i--)
        {
            bool done = !_book.TryLocate(_unrearmed[i], out LocatedDrop located) || located.Drop.DropperRearmed;
            if (!done && located.Drop.TryRearm(collector, located.DistanceSq(position), out GroundDrop rearmed))
            {
                _book.Set(located.NetworkId, in rearmed);
                done = true;
            }

            if (done)
            {
                int last = _unrearmed.Count - 1;
                _unrearmed[i] = _unrearmed[last];
                _unrearmed.RemoveAt(last);
            }
        }
    }
}
