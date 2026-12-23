// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Farming;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Farm plots (ADR-103): what the server pushed, and the four requests.</summary>
public sealed partial class MultiplayerSession
{
    private readonly SyncedFarmingRules _farmingRules = new();
    private readonly FarmPlotStore _farmPlots = new();

    /// <inheritdoc/>
    public FarmPlotStore? FarmPlots => _farmPlots;

    /// <inheritdoc/>
    public bool TryFarm(FarmActionKind action, int tileX, int tileY)
    {
        if (!this.IsReady || _connection.Tcp is not TcpSession tcp)
        {
            return false;
        }

        _ = this.SendFarmActionAsync(tcp, action, tileX, tileY);
        return true;
    }

    private void OnFarmPlotSync(FarmPlotSync packet) => _farmPlots.Apply(packet, Stopwatch.GetElapsedTime(0).TotalSeconds);

    private async Task SendFarmActionAsync(TcpSession tcp, FarmActionKind action, int tileX, int tileY)
    {
        using PacketScope<FarmAction> lease = PacketFactory<FarmAction>.Acquire();
        lease.Value.Action = action;
        lease.Value.TileX = tileX;
        lease.Value.TileY = tileY;
        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        OpStatus status;
        try
        {
            using MutationResult answer = await tcp.RequestAsync<MutationResult>(lease.Value, options, MutationReplies.FarmAction, CancellationToken.None).ConfigureAwait(false);
            status = answer.Status;
        }
        catch (RequestRejectedException ex)
        {
            status = RequestRejections.StatusOf(ex, OpStatus.Invalid);
        }
        catch (TimeoutException)
        {
            return; // A lost reply says nothing; the plot push does.
        }

        string? key = status switch
        {
            OpStatus.Ok or OpStatus.Conflict or OpStatus.NotFound => null,
            OpStatus.OutOfRange => "farm.out_of_reach",
            OpStatus.InventoryFull => "farm.bag_full",
            OpStatus.Forbidden => "farm.not_yours",
            OpStatus.RateLimited => RequestRejections.TooFastKey,
            OpStatus.Invalid or OpStatus.EnhancementFailed or _ => "farm.refused",
        };
        if (key is not null)
        {
            lock (_world.Gate)
            {
                _hudNotifications.Add(HudNotice.Warning(GameText.Get(key)));
            }
        }
    }
}
