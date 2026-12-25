// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social;

namespace Carbon.Combat.War;

/// <summary>
/// Who is on the way to the field of one war, and whose connection dropped in the fight and who have not come back online
/// since.
/// </summary>
public sealed class GuildWarTravellers
{
    private readonly GuildWar _war;
    private readonly ushort _tickRate;
    private readonly Dictionary<Guid, int> _arriving = new(GuildWarRules.MaxPerSide * 2);
    private readonly Dictionary<Guid, GuildWarDrop> _dropped = [];

    internal GuildWarTravellers(GuildWar war, ushort tickRate)
    {
        _war = war;
        _tickRate = tickRate;
    }

    /// <summary>Gets how many are on the way.</summary>
    public int ArrivingCount => _arriving.Count;

    /// <summary>Gets whether a character is on the way.</summary>
    public bool IsArriving(Guid characterId) => _arriving.ContainsKey(characterId);

    /// <summary>Gets the dropped fighters, without allocating; they may be forgotten while being walked.</summary>
    public Dictionary<Guid, GuildWarDrop>.Enumerator Dropped() => _dropped.GetEnumerator();

    /// <summary>Gets a dropped fighter.</summary>
    public bool TryGetDrop(Guid characterId, out GuildWarDrop drop) => _dropped.TryGetValue(characterId, out drop);

    /// <summary>A character who was expected is here.</summary>
    public bool Arrive(Guid characterId, out int side) => _arriving.Remove(characterId, out side);

    /// <summary>A character who was expected will not come.</summary>
    public bool GiveUp(Guid characterId) => _arriving.Remove(characterId);

    /// <summary>A fighter's connection dropped in the fight.</summary>
    public bool Drop(Guid characterId, int side, ulong downUntilTick, ulong now)
    {
        if (_war.Phase != GuildWarPhase.Fighting)
        {
            return false;
        }

        _dropped[characterId] = new GuildWarDrop(side, downUntilTick, now);
        return true;
    }

    /// <summary>A dropped fighter stands on the field again and takes up the fight where they left it.</summary>
    public bool Rejoin(Guid characterId, out GuildWarDrop drop) =>
        _dropped.Remove(characterId, out drop) && _war.Phase == GuildWarPhase.Fighting;

    /// <summary>Calls a dropped fighter back to the field; once per way there.</summary>
    public bool CallBack(Guid characterId, out int side)
    {
        side = -1;
        if (_war.Phase != GuildWarPhase.Fighting || !_dropped.TryGetValue(characterId, out GuildWarDrop drop) ||
            !_arriving.TryAdd(characterId, drop.Side))
        {
            return false;
        }

        side = drop.Side;
        return true;
    }

    /// <summary>
    /// Gets whether a drop is old enough to be forgotten once the fighter is back online. The second's grace is for a
    /// leaving player, who is off the field a moment before the roster hears of it.
    /// </summary>
    public bool HasSettled(in GuildWarDrop drop, ulong now) => now - drop.DroppedTick >= _tickRate;

    /// <summary>Forgets a drop: they are not called to the field when a side empties later.</summary>
    public bool Forget(Guid characterId) => _war.Phase == GuildWarPhase.Fighting && _dropped.Remove(characterId);

    internal void Expect(Guid characterId, int side) => _arriving[characterId] = side;

    internal void Abandon() => _arriving.Clear();
}
