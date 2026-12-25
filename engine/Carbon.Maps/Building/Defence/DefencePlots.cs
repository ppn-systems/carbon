// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Placement;

namespace Carbon.Maps.Building.Defence;

/// <summary>
/// How near counts around a guard post, and whose plots are one (ADR-096). There is no stored base: a plot is what stands
/// within the plot radius of a post and belongs to its owner or a linked one. Distances are Chebyshev, in tiles.
/// </summary>
public static class DefencePlots
{
    /// <summary>Gets whether a tile lies in the plot of a post.</summary>
    public static bool InPlot(DefenceRules rules, int postX, int postY, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Within(rules.PlotRadiusTiles, postX, postY, tileX, tileY);
    }

    /// <summary>Gets whether the plots of two posts overlap, so that a raid or a cooldown of one answers for the other.</summary>
    public static bool Overlap(DefenceRules rules, int firstX, int firstY, int secondX, int secondY)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Within(rules.PlotRadiusTiles * 2, firstX, firstY, secondX, secondY);
    }

    /// <summary>Gets whether a player on a tile is near enough to hold the plot of a post.</summary>
    public static bool IsPresent(DefenceRules rules, int postX, int postY, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Within(rules.PresenceRadiusTiles, postX, postY, tileX, tileY);
    }

    /// <summary>Gets whether a monster on a tile stands beside the post and strikes it.</summary>
    public static bool IsBeside(int postX, int postY, int tileX, int tileY) => Within(1, postX, postY, tileX, tileY);

    /// <summary>
    /// Gets whether two owners share plots: the same owner, or each has granted the other. A grant alone is one-sided
    /// and needs no consent, so it must not put anybody's house under attack.
    /// </summary>
    public static bool AreLinked(IBuildPermissions permissions, ulong first, ulong second)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        return first == second || (permissions.CanModify(first, second) && permissions.CanModify(second, first));
    }

    private static bool Within(int radius, int fromX, int fromY, int tileX, int tileY) =>
        Math.Abs(tileX - fromX) <= radius && Math.Abs(tileY - fromY) <= radius;
}
