// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Travel;

/// <summary>What a player asks of portals and waystones.</summary>
public interface IWorldTravelService
{
    /// <summary>Attempts to board a world portal or Skyhaven balloon dock to transfer to <paramref name="targetWorldId"/> (ADR-050).</summary>
    ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(ulong connectionId, string targetWorldId, int portalTileX, int portalTileY);

    /// <summary>Lists where the waystone used can take the player (ADR-126).</summary>
    ValueTask<WaystoneListOutcome> ListWaystonesAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Renames the waystone used and lists its destinations.</summary>
    ValueTask<WaystoneListOutcome> RenameWaystoneAsync(ulong connectionId, int tileX, int tileY, string name);
}
