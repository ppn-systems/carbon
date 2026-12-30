// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;

namespace Carbon.Application.World.Players.Activities;

/// <summary>A journey being prepared (ADR-187 D1).</summary>
internal sealed class PreparingJourney(JourneyPlan plan, ulong endTick, Quiet quiet)
{
    private Quiet _quiet = quiet;

    /// <summary>Gets what was asked.</summary>
    public JourneyPlan Plan { get; } = plan;

    /// <summary>Gets the tick the journey starts at.</summary>
    public ulong EndTick { get; } = endTick;

    /// <summary>Gets how the traveller was at the last look.</summary>
    public ref Quiet Quiet => ref _quiet;

    /// <summary>Gets or sets whether the traveller attacked, cast, used an item or worked since it began.</summary>
    public bool Acted { get; set; }
}
