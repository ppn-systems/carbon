// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>
/// The notice that ends this session for good: the hero was entered elsewhere, or the owner of a local world shut it or
/// sent the player out. The server closes the connection right after it. This one does not reconnect, and stays down until
/// the player leaves for the title screen. The remembered sign-in is kept.
/// </summary>
/// <param name="connection">The session's connection.</param>
internal sealed class DismissedSession(ServerConnection connection) : SessionFeature
{
    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<SystemNoticeEvent>(this.OnNotice));

    // What each notice that ends a session leaves the player with.
    private static readonly FrozenDictionary<SystemNoticeKind, SessionLinkState> s_endings =
        new Dictionary<SystemNoticeKind, SessionLinkState>
        {
            [SystemNoticeKind.EnteredElsewhere] = SessionLinkState.PlayedElsewhere,
            [SystemNoticeKind.HostClosedWorld] = SessionLinkState.HostClosedWorld,
            [SystemNoticeKind.SentOutByHost] = SessionLinkState.SentOutByHost,
        }.ToFrozenDictionary();

    private void OnNotice(SystemNoticeEvent pkt)
    {
        if (s_endings.TryGetValue(pkt.Kind, out SessionLinkState reason))
        {
            _ = _connection.State.Dismiss(reason);
        }
    }
}
