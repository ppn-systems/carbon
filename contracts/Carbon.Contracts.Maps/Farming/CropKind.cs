// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Farming;

/// <summary>The crop growing in a farm plot (ADR-103 D3). Stored and sent as a byte; append only.</summary>
public enum CropKind : byte
{
    /// <summary>Nothing is planted.</summary>
    None = 0,

    /// <summary>Wheat.</summary>
    Wheat = 1,

    /// <summary>Carrot.</summary>
    Carrot = 2,

    /// <summary>Potato.</summary>
    Potato = 3,

    /// <summary>Tomato.</summary>
    Tomato = 4,

    /// <summary>Pumpkin.</summary>
    Pumpkin = 5,

    /// <summary>Moonflower, an alchemy ingredient.</summary>
    Moonflower = 6,
}
