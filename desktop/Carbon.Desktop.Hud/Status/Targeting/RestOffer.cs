// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Status.Targeting;

/// <summary>What the hint at a bed says (ADR-206 D1).</summary>
public enum RestOffer : byte
{
    /// <summary>The rest key lies the hero down in this bed.</summary>
    LieDown,

    /// <summary>Someone else lies in the only bed in reach.</summary>
    Taken,

    /// <summary>The rest key stands the sleeping hero up.</summary>
    GetUp,
}
