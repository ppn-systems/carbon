// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>Asks to be taken through a portal (ADR-050).</summary>
public interface IPortalRequests
{
    /// <summary>
    /// Requests boarding a world portal or Skyhaven airship balloon dock (ADR-050).
    /// </summary>
    System.Threading.Tasks.Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY);
}
