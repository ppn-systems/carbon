// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>What moves a ride, and so which clips its art must have.</summary>
public enum RideDrive : byte
{
    /// <summary>An animal's legs: <c>idle</c>, <c>walk</c> and <c>run</c>.</summary>
    Legs = 0,

    /// <summary>A boat's oars: <c>row_side</c>, <c>row_front</c> and <c>row_back</c>, one stroke from 0 to 1.</summary>
    Oars = 1,

    /// <summary>A boat's sail: <c>fill</c>, slack at 0, half full at 0.5 and full at 1.</summary>
    Sail = 2,
}
