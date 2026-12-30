// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Defence;

/// <summary>A night attack on the player's camp (ADR-080).</summary>
public interface IDefenceSession
{
    /// <summary>Gets the attack as the server last described it.</summary>
    DefenceView View { get; }
}
