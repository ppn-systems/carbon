// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>Outboxes for a session built alone in a test.</summary>
internal static class Outbox
{
    /// <summary>Gets an outbox with no connection: nothing leaves.</summary>
    public static PacketOutbox Offline { get; } = new(static () => null, static () => false);

    /// <summary>An outbox of a character that is in the world, on <paramref name="tcp"/>.</summary>
    public static PacketOutbox Over(TcpSession tcp) => new(() => tcp, static () => true);
}
