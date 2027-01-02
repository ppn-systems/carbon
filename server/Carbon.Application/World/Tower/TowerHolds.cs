// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Tower;

/// <summary>
/// Writes back what was taken out of the tower's store and not handed over. A try that failed wrote nothing, so trying
/// again cannot pay twice; what no try writes is logged for an operator, and lost rather than paid twice.
/// </summary>
internal sealed class TowerHolds(TowerLedger ledger, TimeProvider time, ILogger logger)
{
    // How often the write is tried, and the pause between two tries.
    private const int Tries = 4;

    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(250);

    /// <summary>Returns whether nothing is left to write. Off the tick: it may wait between two tries.</summary>
    /// <param name="characterId">Whose pay it is.</param>
    /// <param name="floor">The floor that paid it, or 0 for a claim at the keeper.</param>
    /// <param name="rest">What was not handed over.</param>
    public async Task<bool> TryHoldAsync(Guid characterId, int floor, TowerProgressRecord rest)
    {
        if (!rest.HasWaiting)
        {
            return true;
        }

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await ledger.HoldAsync(characterId, rest).ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (attempt == Tries)
                {
                    logger.PayNotHeld(ex, characterId, floor, rest.WaitingGold, Listed(rest.WaitingItems));
                    return false;
                }

                logger.StoreFailed(ex, "Tower progress", characterId);
            }

            await Task.Delay(s_pause, time).ConfigureAwait(false);
        }
    }

    private static string Listed(IReadOnlyList<TowerHolding>? items)
    {
        StringBuilder listed = new();
        for (int i = 0; i < (items?.Count ?? 0); i++)
        {
            _ = listed.Append(CultureInfo.InvariantCulture, $"{(i == 0 ? string.Empty : ", ")}{items![i].ItemId} x{items[i].Count}");
        }

        return listed.ToString();
    }
}
