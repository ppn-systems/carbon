// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>Takes the hero out of the world and keeps the sign-in, to play another (ADR-204 D3).</summary>
/// <param name="connection">The session's connection, signed in.</param>
/// <param name="partings">Forgets what belonged to the hero.</param>
/// <param name="avatar">Who was played.</param>
internal sealed class HeroLeaving(ServerConnection connection, SessionPartings partings, LocalAvatar avatar)
{
    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly SessionPartings _partings = partings ?? throw new ArgumentNullException(nameof(partings));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));

    /// <summary>Asks the server to take the hero out; the world on screen is forgotten only when it did.</summary>
    /// <returns>What <c>LeaveHero</c> says.</returns>
    public async Task<OpStatus> RunAsync(CancellationToken ct = default)
    {
        TcpSession tcp = _connection.RequireSignedInTcp();
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        using PacketScope<LeaveHero> lease = PacketFactory<LeaveHero>.Acquire();
        using MutationResult reply = await tcp.RequestAsync<MutationResult>(
            lease.Value, reqOpts, MutationReplies.LeaveHero, ct).ConfigureAwait(false);
        if (reply.Status == OpStatus.Ok)
        {
            await _connection.HeroLeftAsync(ct).ConfigureAwait(false);
            _partings.Part(new Departure(Partings.HeroLeft));
            _avatar.CharacterId = Guid.Empty;
        }

        return reply.Status;
    }
}
