// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>The warned blows on the ground that the server tells of, each feature with its own state.</summary>
public interface IHazardSessions
{
    /// <summary>Gets the lightning feature.</summary>
    ILightningSession Lightning { get; }

    /// <summary>Gets the charges that burn (ADR-228).</summary>
    IChargeSession Charges { get; }
}
