// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.World.Parties;

/// <summary>The local player's party, members in join order.</summary>
public sealed record PartyView(IReadOnlyList<PartyMemberView> Members, int LeaderIndex, int SelfIndex)
{
    /// <summary>Gets whether the local player leads.</summary>
    public bool IsLeader => this.SelfIndex == this.LeaderIndex;

    /// <summary>Gets the local player's entry.</summary>
    public PartyMemberView Self => this.Members[this.SelfIndex];
}
