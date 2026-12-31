// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Players.Activities;

/// <summary>The last act of a player that was told, and until which tick it runs.</summary>
internal readonly record struct PlayerActMemory(PlayerAct Act, ulong ToldTick, ulong UntilTick)
{
    /// <summary>Gets whether <paramref name="act"/> may be told on <paramref name="tick"/>: one a tick, and none twice while it runs.</summary>
    public bool Allows(PlayerAct act, ulong tick) =>
        this.Act == PlayerAct.None || (tick != this.ToldTick && (act != this.Act || tick >= this.UntilTick));
}
