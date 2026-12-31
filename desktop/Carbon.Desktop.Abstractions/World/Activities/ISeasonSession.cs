// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Seasons;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>The season, its festival and what its keeper exchanges.</summary>
public interface ISeasonSession
{
    /// <summary>Gets the season as the server last described it.</summary>
    SeasonView View { get; }

    /// <summary>Gets the festivals the config names.</summary>
    FestivalCatalog Festivals { get; }

    /// <summary>Copies the fireworks still in the sky.</summary>
    /// <param name="destination">Where they go.</param>
    /// <returns>How many were copied.</returns>
    int CopyFireworks(Span<FireworkView> destination);

    /// <summary>Asks the keeper for a quantity of an item; the answer shows in <see cref="View"/>.</summary>
    /// <param name="keeperNetworkId">The keeper.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="quantity">How many.</param>
    /// <returns><see langword="false"/> when the request could not be sent.</returns>
    bool TryExchange(ulong keeperNetworkId, ushort itemId, ushort quantity = 1);
}
