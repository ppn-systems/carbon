// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Random;

namespace Carbon.Economy.Trading;

/// <summary>
/// When the wandering trader calls at a village (ADR-089 D1, D2): a pure function of a secret server key, the village key
/// and the wall-clock window, so it survives restarts and no client can predict it. The window is the restock period of
/// the <see cref="ProfileId"/> profile, so one visit has one stock.
/// </summary>
public static class WanderingSchedule
{
    /// <summary>Profile id of the wandering trader in <c>traders.json</c>.</summary>
    public const string ProfileId = "wanderer";

    /// <summary>Chance in percent that a village is visited in one window.</summary>
    public const int ChancePercent = 15;

    /// <summary>Length of a visit in seconds.</summary>
    public const int VisitSeconds = 30 * 60;

    /// <summary>Seconds before departure at which players are warned.</summary>
    public const int WarningSeconds = 5 * 60;

    /// <summary>Rolls the visit of a village in one window.</summary>
    /// <param name="key">Secret schedule key (server-only).</param>
    /// <param name="villageKey">Stable key of the village's trader.</param>
    /// <param name="window">Window index: <c>unix seconds / windowSeconds</c>.</param>
    /// <param name="windowSeconds">Window length, at least <see cref="VisitSeconds"/>.</param>
    /// <param name="arrivesAt">Arrival in unix seconds.</param>
    /// <returns>Whether the trader calls; the visit ends <see cref="VisitSeconds"/> after it starts, inside the window.</returns>
    public static bool TryGetVisit(in GameplayKey key, ulong villageKey, long window, int windowSeconds, out long arrivesAt)
    {
        DeterministicRandom random = key.CreateRandom(GameplayDomain.WanderingTrader, villageKey, (ulong)window);
        if (random.NextInt(0, 100) >= ChancePercent)
        {
            arrivesAt = 0;
            return false;
        }

        arrivesAt = (window * windowSeconds) + random.NextInt(0, windowSeconds - VisitSeconds + 1);
        return true;
    }
}
