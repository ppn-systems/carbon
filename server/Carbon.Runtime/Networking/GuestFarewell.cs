// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Identity.Guests;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Runtime.Networking;

/// <summary>
/// Lets guests of a local world go (ADR-203 D7): their characters leave at once, so that they are saved, then each is told
/// why and its connection is closed. Returns when that is done, or after a few seconds.
/// </summary>
internal sealed class GuestFarewell(SessionCloser closer, IWorldSessionGateway world, IWorldAdminService operators)
{
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(6);

    public void LetAllGo(GuestDeparture gone)
    {
        ArgumentNullException.ThrowIfNull(gone);
        List<Task> partings = [];
        foreach (GuestSeat seat in gone.Seats)
        {
            partings.Add(this.PartAsync(seat, SystemNoticeKind.HostClosedWorld));
        }

        // Those who lost their line while the world was open may still linger in it.
        foreach (Guid account in gone.Visitors)
        {
            operators.ExpelAccount(account);
        }

        _ = Task.WaitAll([.. partings], s_limit);
    }

    public void LetGo(GuestSeat seat, SystemNoticeKind reason) => _ = this.PartAsync(seat, reason).Wait(s_limit);

    private Task PartAsync(GuestSeat seat, SystemNoticeKind reason)
    {
        // Expelled first: a character in a fight would otherwise linger in the world.
        operators.ExpelAccount(seat.AccountId);
        _ = world.LeaveWorld(seat.ConnectionId);
        return closer.SendAwayAsync(seat.ConnectionId, reason);
    }
}
