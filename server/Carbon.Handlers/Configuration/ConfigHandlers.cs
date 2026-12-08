// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Config;
using Carbon.Contracts.Config.C2S;
using Carbon.Contracts.Config.S2C;
using Carbon.Abstractions.Configuration;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Configuration;

/// <summary>
/// Server-authoritative config sync (ADR-014): sends the manifest after sign-in and streams the documents
/// a client asks for. Requests are untrusted and validated by <see cref="IGameConfigStore"/>.
/// </summary>
[PacketHandler("Carbon.Config")]
public sealed partial class ConfigHandlers
{
    private readonly IGameConfigStore _config;

    /// <summary>Initializes a new instance of the <see cref="ConfigHandlers"/> class.</summary>
    /// <param name="config">Authoritative game config store.</param>
    public ConfigHandlers(IGameConfigStore config) =>
        _config = config ?? throw new ArgumentNullException(nameof(config));

    /// <summary>
    /// Opcode <c>0x0201</c>. Streams the requested documents. A rejected request still ends the client's stream with a
    /// terminator; a stale request is first answered with the current manifest so the client re-syncs against it.
    /// </summary>
    [PacketOpcode(ConfigOpCode.Request)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleRequestAsync(IPacketContext<ConfigRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ConfigRequestStatus status = await _config
            .HandleRequestAsync(context.Packet, sender.ReplyAsync, ct)
            .ConfigureAwait(false);
        if (status == ConfigRequestStatus.Ok)
        {
            return;
        }

        if (status == ConfigRequestStatus.StaleManifest)
        {
            await SendManifestAsync(_config, sender, ct).ConfigureAwait(false);
        }

        using PacketScope<ConfigDocument> lease = PacketFactory<ConfigDocument>.Acquire();
        ConfigDocument terminator = lease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.Name = string.Empty;
        terminator.ContentHash = 0;
        terminator.Version = 0;
        terminator.TotalLength = 0;
        terminator.Offset = 0;
        terminator.Payload = ReadOnlyMemory<byte>.Empty;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Sends the current config manifest to the client behind <paramref name="sender"/>.</summary>
    /// <param name="config">Authoritative game config store.</param>
    /// <param name="sender">Reply channel of a signed-in client.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task completing when the manifest was sent.</returns>
    internal static async ValueTask SendManifestAsync(IGameConfigStore config, IPacketSender sender, CancellationToken cancellationToken)
    {
        using ConfigManifest manifest = config.CreateManifest();
        await sender.ReplyAsync(manifest, cancellationToken).ConfigureAwait(false);
    }
}
