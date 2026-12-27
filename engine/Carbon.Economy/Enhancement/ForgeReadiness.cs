// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Enhancement;

/// <summary>Whether one forge enhancement attempt can run, and if not what is wrong or short.</summary>
public enum ForgeReadiness : byte
{
    /// <summary>Everything is there.</summary>
    Ready,

    /// <summary>The slot holds nothing the forge can raise further.</summary>
    NotForgeable,

    /// <summary>The picked scroll is unknown or can change nothing at this level.</summary>
    ScrollMisfit,

    /// <summary>A material is short.</summary>
    ShortOfMaterial,

    /// <summary>The picked scroll is not carried.</summary>
    ShortOfProtection,

    /// <summary>The gold fee cannot be paid.</summary>
    ShortOfGold,
}
