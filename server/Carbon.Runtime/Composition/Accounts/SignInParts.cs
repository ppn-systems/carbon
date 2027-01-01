// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Runtime.Networking;

namespace Carbon.Runtime.Composition.Accounts;

/// <summary>What a connection signs in through and what is remembered about it.</summary>
internal sealed record SignInParts(
    AccountServices Accounts,
    IPasswordChangeService Passwords,
    SessionTransportRegistry Transports,
    IConnectionRoleTracker Roles,
    IWorldDoor Door,
    IGuestSeats Seats);
