// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>Farm plots (ADR-103): what the server pushed, and the four requests.</summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="feedback">Where a refusal is told.</param>
/// <param name="began">Starts the player's own act on a tile.</param>
internal sealed class FarmingSession(PacketOutbox outbox, SessionFeedback feedback, Action<PlayerAct, int, int> began) : SessionFeature, IFarmingSession
{
    private readonly Action<PlayerAct, int, int> _began = began ?? throw new ArgumentNullException(nameof(began));
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    private readonly SyncedFarmingRules _rules = new();

    /// <summary>Gets the plots the server pushed.</summary>
    public FarmPlotStore Plots { get; } = new();

    /// <inheritdoc/>
    public override void OnConfigApplied(ConfigCatalog catalog)
    {
        if (_rules.Apply(catalog))
        {
            this.Plots.Rules = _rules.Current;
        }
    }

    /// <summary>Follows one plot push.</summary>
    public void OnPlotSync(FarmPlotSync packet) => this.Plots.Apply(packet, Stopwatch.GetElapsedTime(0).TotalSeconds);

    /// <summary>Follows the weather schedule, whose rain waters the plots (ADR-117).</summary>
    public void OnSchedule(bool rains) => this.Plots.SetRaining(rains, Stopwatch.GetElapsedTime(0).TotalSeconds);

    /// <summary>Forgets every plot: the world is gone.</summary>
    public void Reset() => this.Plots.Reset();

    /// <summary>Sends a farm action; the plot push shows what happened.</summary>
    public bool TryFarm(FarmActionKind action, int tileX, int tileY)
    {
        if (_outbox.Ready is not TcpSession tcp)
        {
            return false;
        }

        _began(OwnActs.OfFarm(action), tileX, tileY);
        _ = this.SendAsync(tcp, action, tileX, tileY);
        return true;
    }

    private async Task SendAsync(TcpSession tcp, FarmActionKind action, int tileX, int tileY)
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

        this.Plots.NoteAnswer(status == OpStatus.Ok);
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
            _feedback.Notify(HudNotice.Warning(GameText.Get(key)));
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<FarmPlotSync>(this.OnPlotSync));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();

    /// <inheritdoc/>
    public override void OnZoneLeft() => this.Reset();
}
