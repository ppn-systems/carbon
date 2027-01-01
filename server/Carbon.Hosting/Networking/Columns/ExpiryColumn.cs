// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Hosting.Networking.Columns;

/// <summary>The whole seconds a listing or a letter has left, as the auction and mail pages show them.</summary>
internal static class ExpiryColumn
{
    public static int SecondsLeft(long expiresAtUnixMs, long nowUnixMs) =>
        (int)Math.Clamp((expiresAtUnixMs - nowUnixMs) / 1000L, 0L, int.MaxValue);
}
