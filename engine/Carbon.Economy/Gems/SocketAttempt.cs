// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;

namespace Carbon.Economy.Gems;

/// <summary>What one forge socket action did.</summary>
/// <param name="Error">Why nothing happened, or <see cref="SocketError.None"/>.</param>
/// <param name="ResultItemId">The gem item a removal, cut or combination put in the bag (0 otherwise); a cut's first.</param>
/// <param name="GoldSpent">Fee charged.</param>
/// <param name="CutItems">The gem items a cut put in the bag, in the order they were rolled.</param>
public readonly record struct SocketAttempt(
    SocketError Error, uint ResultItemId = 0U, long GoldSpent = 0L, ImmutableArray<uint> CutItems = default)
{
    /// <summary>Gets a value indicating whether the action ran.</summary>
    public bool IsOk => this.Error == SocketError.None;
}
