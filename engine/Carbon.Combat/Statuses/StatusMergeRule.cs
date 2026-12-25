// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Combat.Statuses;

/// <summary>How a repeated application of an effect merges with the running one (ADR-036 D3).</summary>
public static class StatusMergeRule
{
    /// <summary>Merges <paramref name="incoming"/> into <paramref name="current"/> as the incoming effect stacks.</summary>
    /// <param name="current">The running effect.</param>
    /// <param name="incoming">The new application of the same effect.</param>
    /// <param name="merged">What runs from now on.</param>
    /// <returns><see langword="false"/> when the application is too weak to change anything.</returns>
    public static bool TryMerge(in ActiveStatusEffect current, in ActiveStatusEffect incoming, out ActiveStatusEffect merged)
    {
        byte maxStacks = Math.Max((byte)1, incoming.MaxStacks);
        byte level = incoming.Values.Level;
        byte currentLevel = current.Values.Level;
        merged = current;
        switch (incoming.Stacking)
        {
            case StatusStacking.Refresh:
                // The same or a higher level refreshes (and upgrades); a lower one never cuts a higher one short.
                if (level < currentLevel)
                {
                    return false;
                }

                merged = Replacing(in current, in incoming, maxStacks);
                return true;
            case StatusStacking.Strongest:
                if (level > currentLevel || (level == currentLevel && incoming.Values.Strength > current.Values.Strength))
                {
                    merged = Replacing(in current, in incoming, maxStacks);
                    return true;
                }

                if (level != currentLevel || incoming.Values.Strength != current.Values.Strength ||
                    incoming.Time.RemainingTicks <= current.Time.RemainingTicks)
                {
                    return false;
                }

                merged = current with
                {
                    Time = current.Time with { RemainingTicks = incoming.Time.RemainingTicks, DurationTicks = incoming.Time.DurationTicks },
                };
                return true;
            case StatusStacking.Stack:
            default:
                // Every application adds a stack; the entry keeps the higher level and that level's values, so a weaker
                // source never downgrades a stronger one and an upgrade never drops stacks.
                uint remaining = Math.Max(current.Time.RemainingTicks, incoming.Time.RemainingTicks);
                ActiveStatusEffect winner = level >= currentLevel ? incoming : current;
                merged = current with
                {
                    Values = winner.Values,
                    Origin = winner.Origin,
                    Time = current.Time with
                    {
                        RemainingTicks = remaining,
                        DurationTicks = Math.Max(remaining, Math.Max(incoming.Time.DurationTicks, current.Time.DurationTicks)),
                    },
                    Stacks = (byte)Math.Min(maxStacks, current.Stacks + Math.Max((byte)1, incoming.Stacks)),
                    MaxStacks = maxStacks,
                };
                return true;
        }
    }

    // The new application takes over with one stack; the running pulse keeps its beat.
    private static ActiveStatusEffect Replacing(in ActiveStatusEffect current, in ActiveStatusEffect incoming, byte maxStacks) =>
        incoming with
        {
            Stacks = 1,
            MaxStacks = maxStacks,
            Time = incoming.Time.TicksUntilNextPulse != 0
                ? incoming.Time
                : incoming.Time with { TicksUntilNextPulse = current.Time.TicksUntilNextPulse },
        };
}
