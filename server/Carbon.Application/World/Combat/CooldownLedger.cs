// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Actions;
using Carbon.Combat.Cooldowns;

namespace Carbon.Application.World.Combat;

/// <summary>
/// The skill and potion cooldowns of characters who are out of a world, so leaving does not end them. Kept in memory as
/// wall-clock ready times and shared by the worlds of one server; a character is forgotten once all of theirs are over.
/// </summary>
internal sealed class CooldownLedger
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, List<(uint AbilityId, DateTimeOffset ReadyAt)>> _waits = [];
    private readonly List<Guid> _over = [];

    /// <summary>Gets how many characters are remembered.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _waits.Count;
            }
        }
    }

    /// <summary>Gets whether anything is remembered for the character.</summary>
    public bool Holds(Guid characterId)
    {
        lock (_gate)
        {
            return _waits.ContainsKey(characterId);
        }
    }

    /// <summary>Remembers what still runs for a character who leaves.</summary>
    public void Keep(Guid characterId, CooldownTracker tracker, ulong currentTick, int tickRate, DateTimeOffset now)
    {
        Span<(uint AbilityId, uint RemainingTicks)> active = new (uint, uint)[tracker.EntryCount];
        _ = tracker.TryCopyActive(currentTick, active, out int count);
        List<(uint, DateTimeOffset)> waits = new(count);
        for (int i = 0; i < count; i++)
        {
            (uint abilityId, uint ticks) = active[i];
            if (IsKept(abilityId))
            {
                waits.Add((abilityId, now + TimeSpan.FromSeconds((double)ticks / tickRate)));
            }
        }

        lock (_gate)
        {
            this.ForgetOverLocked(now);
            if (waits.Count > 0)
            {
                _waits[characterId] = waits;
            }
        }
    }

    /// <summary>Gives a returning character what still runs, counted in this world's ticks.</summary>
    public void Restore(Guid characterId, CooldownTracker tracker, ulong currentTick, int tickRate, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!_waits.Remove(characterId, out List<(uint AbilityId, DateTimeOffset ReadyAt)>? waits))
            {
                return;
            }

            foreach ((uint abilityId, DateTimeOffset readyAt) in waits)
            {
                // The tolerance keeps a whole number of ticks whole after the trip through wall-clock time.
                double ticks = Math.Ceiling(((readyAt - now).TotalSeconds * tickRate) - 0.001d);
                if (ticks > 0d)
                {
                    tracker.StartCooldown(abilityId, currentTick, (uint)ticks);
                }
            }
        }
    }

    // Skills and potions; the swing, cast lock and firework waits end with the visit.
    private static bool IsKept(uint abilityId) =>
        abilityId == PlayerActionService.ConsumableAbilityId ||
        (abilityId >= PlayerActionService.SkillAbilityIdBase && abilityId != PlayerActionService.FireworkAbilityId);

    private void ForgetOverLocked(DateTimeOffset now)
    {
        _over.Clear();
        foreach (KeyValuePair<Guid, List<(uint AbilityId, DateTimeOffset ReadyAt)>> pair in _waits)
        {
            if (!pair.Value.Exists(wait => wait.ReadyAt > now))
            {
                _over.Add(pair.Key);
            }
        }

        foreach (Guid characterId in _over)
        {
            _ = _waits.Remove(characterId);
        }
    }
}
