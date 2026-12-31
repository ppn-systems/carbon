// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>Who lives in a house.</summary>
[Flags]
public enum HouseUses
{
    /// <summary>Nobody.</summary>
    None = 0,

    /// <summary>A household.</summary>
    Home = 1,

    /// <summary>A smith.</summary>
    Smithy = 2,

    /// <summary>A trader.</summary>
    Shop = 4,

    /// <summary>An innkeeper (ADR-212), where no snow lies.</summary>
    Inn = 8,

    /// <summary>An innkeeper in the snow.</summary>
    SnowedInn = 16,
}
