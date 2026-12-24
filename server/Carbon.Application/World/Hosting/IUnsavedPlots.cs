// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>Tells the world's save whether farm plots have changes no save has taken yet. Call under the world lock.</summary>
internal interface IUnsavedPlots
{
    /// <summary>Gets whether plots that are stored have unsaved changes.</summary>
    bool HasUnsavedPlotsLocked { get; }
}
