// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enhancement;

/// <summary>Whether a bag holds what one forge attempt spends, gold aside.</summary>
public enum EnhancementStock : byte
{
    /// <summary>Every material and the picked scroll are there.</summary>
    Ok = 0,

    /// <summary>A material is short.</summary>
    MissingMaterial = 1,

    /// <summary>The materials are there and the picked scroll is not.</summary>
    MissingProtection = 2,
}
