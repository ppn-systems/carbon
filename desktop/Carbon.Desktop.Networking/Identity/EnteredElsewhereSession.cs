// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>
/// The notice that the hero was entered elsewhere. The server closes the connection right after it. Reconnecting would
/// throw the newer client out in turn, so this one stays down until the player leaves for the title screen. The
/// remembered sign-in is kept.
/// </summary>
/// <param name="connection">The session's connection.</param>
internal sealed class EnteredElsewhereSession(ServerConnection connection) : SessionFeature
{
    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<SystemNoticeEvent>(this.OnNotice));

    private void OnNotice(SystemNoticeEvent pkt)
    {
        if (pkt.Kind == SystemNoticeKind.EnteredElsewhere)
        {
            _ = _connection.State.Dismiss();
        }
    }
}
