// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>Says which hits landed on a monster, for <see cref="ImpactPresenter"/>.</summary>
public interface IImpactTargets
{
    /// <summary>Resolves the monster <paramref name="hit"/> landed on.</summary>
    /// <param name="hit">The confirmed hit.</param>
    /// <param name="target">The monster.</param>
    /// <returns><see langword="false"/> when the defender is not a monster in view.</returns>
    bool TryResolve(in StrikeImpactEvent hit, out ImpactTarget target);
}
