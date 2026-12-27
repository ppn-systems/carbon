// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics.CodeAnalysis;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Farming.C2S;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Farming;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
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
    public void OnPlotSync(FarmPlotsChangedEvent packet) => this.Plots.Apply(packet, Stopwatch.GetElapsedTime(0).TotalSeconds);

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
        _ = action switch
        {
            FarmActionKind.Plant => this.SendAsync<PlantCrop>(tcp, p => (p.TileX, p.TileY) = (tileX, tileY), MutationReplies.PlantCrop),
            FarmActionKind.Water => this.SendAsync<WaterPlot>(tcp, p => (p.TileX, p.TileY) = (tileX, tileY), MutationReplies.WaterPlot),
            FarmActionKind.Harvest => this.SendAsync<HarvestPlot>(tcp, p => (p.TileX, p.TileY) = (tileX, tileY), MutationReplies.HarvestPlot),
            FarmActionKind.Clear => this.SendAsync<ClearPlot>(tcp, p => (p.TileX, p.TileY) = (tileX, tileY), MutationReplies.ClearPlot),
            FarmActionKind.None or _ => Task.CompletedTask,
        };
        return true;
    }

    private async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession tcp, Action<TPacket> fill, Func<MutationResult, bool> reply)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
        fill(lease.Value);
        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        OpStatus status;
        try
        {
            using MutationResult answer = await tcp.RequestAsync<MutationResult>(lease.Value, options, reply, CancellationToken.None).ConfigureAwait(false);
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
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<FarmPlotsChangedEvent>(this.OnPlotSync));
}
