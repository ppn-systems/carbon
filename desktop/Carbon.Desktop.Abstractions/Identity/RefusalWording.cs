// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Abstractions.Identity;

/// <summary>What the player reads when the server turns a sign-in away before it is answered.</summary>
public static class RefusalWording
{
    /// <summary>The server is busy; <paramref name="retryAfter"/> is zero when it names no wait.</summary>
    public static string ServerBusy(TimeSpan retryAfter) => retryAfter > TimeSpan.Zero
        ? GameText.Format("net.server_busy_wait", new TextArg("seconds", (int)Math.Ceiling(retryAfter.TotalSeconds)))
        : GameText.Get("net.server_busy");

    /// <summary>The server refused a request: it came too fast, or for the reason it gave.</summary>
    public static string RefusedRequest(bool tooFast, string reason) => tooFast
        ? GameText.Get("net.rate_limited")
        : GameText.Format("auth.error_status", new TextArg("status", reason));
}
