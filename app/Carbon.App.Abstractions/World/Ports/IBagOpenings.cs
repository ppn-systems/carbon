// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Views;

namespace Carbon.App.Abstractions.World.Ports;

/// <summary>The bags the server says the player opened (ADR-230 D7).</summary>
public interface IBagOpenings
{
    /// <summary>Gets the last bag the server told the player they opened, or <see langword="null"/> before the first.</summary>
    BagOpeningView? BagOpening => null;
}
