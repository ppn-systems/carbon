// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.Identity.Guests;

/// <summary>A guest's place in an open local world.</summary>
/// <param name="ConnectionId">The connection the guest is signed in on.</param>
/// <param name="AccountId">The guest's account.</param>
/// <param name="Username">The account's name, which the owner sees.</param>
/// <param name="Address">Where the guest came from.</param>
public sealed record GuestSeat(ulong ConnectionId, Guid AccountId, string Username, string? Address);
