// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Modding;
using Carbon.Contracts.Config;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Configuration;

/// <summary>
/// Server-authoritative config and mod asset sync (ADR-014, ADR-071): sends config/asset manifests after sign-in
/// and streams the documents or mod asset files a client asks for.
/// </summary>
[PacketHandler("Carbon.Config")]
public sealed partial class ConfigHandlers
{
    private readonly IGameConfigStore _config;
    private readonly IServerModAssetStore? _modAssets;

    /// <summary>Initializes a new instance of the <see cref="ConfigHandlers"/> class.</summary>
    /// <param name="config">Authoritative game config store.</param>
    /// <param name="modAssets">Optional mod asset store (defaults to <paramref name="config"/> when supported).</param>
    public ConfigHandlers(IGameConfigStore config, IServerModAssetStore? modAssets = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _modAssets = modAssets ?? config as IServerModAssetStore;
    }

    /// <summary>
    /// Opcode <c>0x1000</c>. Streams the requested documents. A rejected request still ends the client's stream with a
    /// terminator; a stale request is first answered with the current manifest so the client re-syncs against it.
    /// </summary>
    [PacketOpcode(ConfigOpCode.FetchConfigDocuments)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10)]
    [PacketTimeout(10_000)]
    public async ValueTask HandleFetchConfigDocumentsAsync(IPacketContext<FetchConfigDocuments> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ConfigRequestStatus status = await this.StreamConfigDocumentsAsync(context.Packet, sender, ct).ConfigureAwait(false);
        if (status == ConfigRequestStatus.Ok)
        {
            return;
        }

        if (status == ConfigRequestStatus.StaleManifest)
        {
            await SendManifestAsync(_config, sender, ct).ConfigureAwait(false);
        }

        using PacketScope<FetchConfigDocumentsReply> lease = PacketFactory<FetchConfigDocumentsReply>.Acquire();
        FetchConfigDocumentsReply terminator = lease.Value;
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

    private ValueTask<ConfigRequestStatus> StreamConfigDocumentsAsync(
        FetchConfigDocuments request,
        IPacketSender sender,
        CancellationToken ct) =>
        _config.HandleFetchConfigDocumentsAsync(request, sender.ReplyAsync, ct);

    private ValueTask<ConfigRequestStatus> StreamModAssetsAsync(
        FetchModAssets request,
        IPacketSender sender,
        CancellationToken ct) =>
        _modAssets!.HandleFetchModAssetsAsync(request, sender.ReplyAsync, ct);

    /// <summary>
    /// Opcode <c>0x1020</c>. Streams requested server mod asset files (ADR-071). Rejected or empty requests always
    /// terminate the stream cleanly; stale requests resend the current <see cref="ModAssetManifestChangedEvent"/> first.
    /// </summary>
    [PacketOpcode(ConfigOpCode.FetchModAssets)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10)]
    [PacketTimeout(30_000)]
    public async ValueTask HandleFetchModAssetsAsync(IPacketContext<FetchModAssets> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        FetchModAssets request = context.Packet;
        if (_modAssets is not null)
        {
            ConfigRequestStatus status = await this.StreamModAssetsAsync(request, sender, ct).ConfigureAwait(false);
            if (status == ConfigRequestStatus.Ok)
            {
                return;
            }

            if (status == ConfigRequestStatus.StaleManifest)
            {
                await SendAssetManifestAsync(_modAssets, sender, ct).ConfigureAwait(false);
            }
        }

        using PacketScope<FetchModAssetsReply> lease = PacketFactory<FetchModAssetsReply>.Acquire();
        FetchModAssetsReply terminator = lease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.Path = string.Empty;
        terminator.ContentHash = 0;
        terminator.TotalLength = 0;
        terminator.Offset = 0;
        terminator.Payload = ReadOnlyMemory<byte>.Empty;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Sends the current config manifest to the client behind <paramref name="sender"/>.</summary>
    internal static async ValueTask SendManifestAsync(IGameConfigStore config, IPacketSender sender, CancellationToken cancellationToken)
    {
        using ConfigManifestChangedEvent manifest = config.CreateManifest();
        await sender.ReplyAsync(manifest, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sends the active server mod asset manifest to the client behind <paramref name="sender"/> (ADR-071).</summary>
    internal static async ValueTask SendAssetManifestAsync(IServerModAssetStore modAssets, IPacketSender sender, CancellationToken cancellationToken)
    {
        using ModAssetManifestChangedEvent manifest = modAssets.CreateAssetManifest();
        await sender.ReplyAsync(manifest, cancellationToken).ConfigureAwait(false);
    }
}
