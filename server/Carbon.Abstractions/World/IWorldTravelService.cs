// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>What a player asks of portals and waystones.</summary>
public interface IWorldTravelService
{
    /// <summary>Attempts to board a world portal or Skyhaven balloon dock to transfer to <paramref name="targetWorldId"/> (ADR-050).</summary>
    ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(ulong connectionId, string targetWorldId, int portalTileX, int portalTileY);

    /// <summary>Lists the destinations of the waystone on the tile, or renames it first (ADR-126).</summary>
    ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        ulong connectionId,
        Carbon.Contracts.Maps.Travel.WaystoneCommandKind kind,
        int tileX,
        int tileY,
        string name);
}
