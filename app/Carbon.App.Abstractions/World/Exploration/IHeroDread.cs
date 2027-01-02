// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>
/// The one dread of the hero, as the running client keeps and advances it. Whatever shows or sounds it reads it here and
/// keeps none of its own.
/// </summary>
public interface IHeroDread
{
    /// <summary>Gets the dread now; <see langword="default"/> outside the underworld and while the hero is down.</summary>
    Dread Current { get; }
}
