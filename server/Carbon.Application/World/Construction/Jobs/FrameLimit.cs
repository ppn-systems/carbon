// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>
/// How many frames without any material a character may have open. A frame with material has been paid for and does not
/// count.
/// </summary>
internal static class FrameLimit
{
    /// <summary>The most open frames without any material.</summary>
    public const int MaxUnpaidFrames = 64;

    /// <summary>Gets whether the site just placed is one too many.</summary>
    public static bool IsOneTooMany(SiteBook sites, int anchorX, int anchorY) =>
        sites.TryGetSiteAt(anchorX, anchorY, out _, out _, out ConstructionSite site) &&
        !site.HasDeliveries &&
        sites.CountUnpaidSites(site.OwnerId) > MaxUnpaidFrames;
}
