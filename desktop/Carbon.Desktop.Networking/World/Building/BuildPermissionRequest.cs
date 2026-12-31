// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World.Building;

/// <summary><c>/trust</c> and <c>/untrust</c>: the one request of building that waits for its answer and tells it.</summary>
/// <param name="feedback">Where the answer is told.</param>
internal sealed class BuildPermissionRequest(SessionFeedback feedback)
{
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <summary>What the player is told about the server's answer.</summary>
    internal static HudNotice Answer(OpStatus status, string name, bool allow) => status switch
    {
        OpStatus.Ok => HudNotice.Info(GameText.Format(allow ? "build.trust.granted" : "build.trust.removed", new TextArg("name", name))),
        OpStatus.NotFound => HudNotice.Warning(GameText.Format("build.trust.not_online", new TextArg("name", name))),
        OpStatus.Invalid => HudNotice.Warning(GameText.Get("build.trust.invalid")),
        OpStatus.Forbidden => HudNotice.Warning(GameText.Get("build.trust.dead")),
        OpStatus.RateLimited => HudNotice.Warning(GameText.Get(RequestRejections.TooFastKey)),
        OpStatus.OutOfRange or OpStatus.InventoryFull or OpStatus.Conflict or OpStatus.EnhancementFailed or _ =>
            HudNotice.Warning(GameText.Get("build.trust.failed")),
    };

    public async Task SendAsync(TcpSession tcp, string name, bool allow)
    {
        using PacketScope<SetBuildAccess> lease = PacketFactory<SetBuildAccess>.Acquire();
        lease.Value.TargetCharacterName = name;
        lease.Value.Allow = allow;
        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        OpStatus status;
        try
        {
            using MutationResult answer = await tcp.RequestAsync<MutationResult>(
                lease.Value, options, static r => r.RequestOpCode == MapOpCode.SetBuildAccess, CancellationToken.None).ConfigureAwait(false);
            status = answer.Status;
        }
        catch (RequestRejectedException ex)
        {
            status = RequestRejections.StatusOf(ex, OpStatus.Invalid);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            status = OpStatus.Conflict; // No answer, or the connection dropped: nothing is known to have changed.
        }

        _feedback.Notify(Answer(status, name, allow));
    }
}
