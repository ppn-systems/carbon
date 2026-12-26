// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;

namespace Carbon.Maps.Streaming;

/// <summary>A deck has no steps (ADR-049): what moves or looks onto or off one compares no heights.</summary>
internal static class DeckRule
{
    /// <summary>Gets whether either of the two tiles carries a deck.</summary>
    public static bool CrossesADeck(BridgeDecks decks, int fromX, int fromY, int toX, int toY) =>
        decks.IsBridgeAt(fromX, fromY) || decks.IsBridgeAt(toX, toY);
}
