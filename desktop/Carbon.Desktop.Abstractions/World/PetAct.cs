// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World;

/// <summary>What a standing pet is doing with itself.</summary>
public enum PetAct : byte
{
    /// <summary>Nothing of its own: it stands, walks or fights.</summary>
    None = 0,

    /// <summary>It sits, or settles its own way.</summary>
    Sits = 1,

    /// <summary>It shakes the water off.</summary>
    Shakes = 2,

    /// <summary>It hops twice: it was fed, rose a level or came out of a fight.</summary>
    Glad = 3,
}
