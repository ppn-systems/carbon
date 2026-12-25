// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.SDK.Options;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Reads a <see cref="RequestRejectedException"/>: the server refused a request before its handler ran. Requests are
/// never resent automatically, because spins, forging, trades and repairs spend items.
/// </summary>
internal static class RequestRejections
{
    /// <summary>The locale key of the "that came too fast" message.</summary>
    public const string TooFastKey = "net.rate_limited";

    /// <summary>Whether the request was refused because it came too fast.</summary>
    public static bool IsTooFast(RequestRejectedException rejection) => IsForRate(rejection.Reason);

    /// <summary>Whether <paramref name="reason"/> says the server refused for the rate of what it was sent.</summary>
    public static bool IsForRate(ProtocolReason reason) => reason is ProtocolReason.RATE_LIMITED or ProtocolReason.THROTTLED;

    /// <summary><see cref="OpStatus.RateLimited"/> when too fast, else <paramref name="otherwise"/>, the caller's usual failure.</summary>
    public static OpStatus StatusOf(RequestRejectedException rejection, OpStatus otherwise) =>
        IsTooFast(rejection) ? OpStatus.RateLimited : otherwise;
}
