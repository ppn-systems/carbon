// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The server refused a connection before the handshake finished: it is busy, or the players who share this address
/// sent too much. The message is the line the player reads.
/// </summary>
internal sealed class ServerBusyException : Exception
{
    public ServerBusyException()
        : this(TimeSpan.Zero)
    {
    }

    /// <param name="retryAfter">How long the server asks to wait; zero when it does not say.</param>
    public ServerBusyException(TimeSpan retryAfter)
        : base(Describe(retryAfter)) => this.RetryAfter = retryAfter;

    public ServerBusyException(string message)
        : base(message)
    {
    }

    public ServerBusyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>How long the server asks to wait; zero when it does not say.</summary>
    public TimeSpan RetryAfter { get; }

    private static string Describe(TimeSpan retryAfter) => retryAfter > TimeSpan.Zero
        ? GameText.Format("net.server_busy_wait", new TextArg("seconds", (int)Math.Ceiling(retryAfter.TotalSeconds)))
        : GameText.Get("net.server_busy");
}
