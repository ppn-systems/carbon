// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Hud;
using Carbon.Maps.Building.Placement;

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>
/// What the player is told when a structure resists their blow (ADR-136 D2): "Not your building", at most once in
/// <see cref="RepeatSeconds"/>, however often they swing. Not thread-safe: the owning session guards it.
/// </summary>
public sealed class RefusedBlowNotice
{
    /// <summary>How long after one notice the next refused blow says nothing.</summary>
    public const double RepeatSeconds = 3.0;

    private double _saidAt = double.NegativeInfinity;

    /// <summary>Gets the notice of a refused blow, unless one was given a moment ago.</summary>
    /// <param name="nowSeconds">The caller's monotonic clock.</param>
    /// <param name="notice">The notice.</param>
    /// <returns><see langword="true"/> when the player is to be told.</returns>
    public bool TryTake(double nowSeconds, out HudNotice notice)
    {
        notice = default;
        if (nowSeconds - _saidAt < RepeatSeconds)
        {
            return false;
        }

        _saidAt = nowSeconds;
        notice = HudNotice.Warning(BuildOutcomeText.Describe(BuildOutcomeCode.PermissionDenied));
        return true;
    }
}
