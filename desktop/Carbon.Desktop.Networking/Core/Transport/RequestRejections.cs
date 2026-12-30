// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.SDK.Options;

namespace Carbon.Desktop.Networking.Core.Transport;

/// <summary>
/// Reads a <see cref="RequestRejectedException"/>: the server refused a request before its handler ran. Requests are
/// never resent automatically, because spins, forging, trades and repairs spend items.
/// </summary>
public static class RequestRejections
{
    /// <summary>The locale key of the "that came too fast" message.</summary>
    public const string TooFastKey = "net.rate_limited";

    /// <summary>The locale key of the "that is not possible" message.</summary>
    public const string InvalidKey = "refusal.invalid";

    /// <summary>Whether the request was refused because it came too fast.</summary>
    public static bool IsTooFast(RequestRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);
        return IsForRate(rejection.Reason);
    }

    /// <summary>Whether <paramref name="reason"/> says the server refused for the rate of what it was sent.</summary>
    public static bool IsForRate(ProtocolReason reason) => reason is ProtocolReason.RATE_LIMITED or ProtocolReason.THROTTLED;

    /// <summary>Whether <paramref name="reason"/> says the server would not take what was sent: it is out of its bounds.</summary>
    public static bool IsMalformed(ProtocolReason reason) => reason == ProtocolReason.MALFORMED_PACKET;

    /// <summary>The reason a message shows: the text of a request out of its bounds, else the protocol's name for it.</summary>
    public static string ReasonText(RequestRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);
        return IsMalformed(rejection.Reason) ? GameText.Get(InvalidKey) : rejection.Reason.ToString();
    }

    /// <summary>What the player reads when a request on the way into the world is refused.</summary>
    public static string EnterFailureText(RequestRejectedException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);
        return IsTooFast(rejection)
            ? GameText.Get(TooFastKey)
            : GameText.Format("auth.enter_failed", new TextArg("status", ReasonText(rejection)));
    }

    /// <summary><see cref="OpStatus.RateLimited"/> when too fast, else <paramref name="otherwise"/>, the caller's usual failure.</summary>
    public static OpStatus StatusOf(RequestRejectedException rejection, OpStatus otherwise) =>
        IsTooFast(rejection) ? OpStatus.RateLimited : otherwise;
}
