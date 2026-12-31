// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Player.Inventory;

namespace Carbon.Desktop.Networking.Economy.Crafting;

/// <summary>
/// The last answer of the anvil to each kind of work, and the pulse an upgrade leaves on the panel. Recorded and turned
/// into notices under the world lock.
/// </summary>
/// <param name="bag">The bag, whose lock is the world's.</param>
/// <param name="notices">What is told about the replies.</param>
internal sealed class ForgeResults(InventoryBag bag, ForgeNotices notices)
{
    private const float FeedbackSeconds = 1.25f;

    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly ForgeNotices _notices = notices ?? throw new ArgumentNullException(nameof(notices));
    private uint _forgeResultSerial;
    private uint _enchantResultSerial;
    private uint _drillResultSerial;
    private DrillSeriesView _lastDrill;
    private EnchantOutcomeView _lastEnchantResult;

    /// <summary>Gets the seconds the last upgrade result still shows; read without the lock, like a HUD poll.</summary>
    public float FeedbackTimer { get; private set; }

    /// <summary>Gets what the last series of upgrades did and cost.</summary>
    public ForgeSeriesView LastSeries { get; private set; } = ForgeSeriesView.None;

    /// <summary>Gets what the last series did to the item, as one outcome.</summary>
    public EnhancementOutcome LastOutcome { get; private set; }

    /// <summary>Gets the level the last upgrade left.</summary>
    public byte LastNewLevel { get; private set; }

    /// <summary>Gets a number that changes with every upgrade reply.</summary>
    public uint ForgeResultSerial => Volatile.Read(ref _forgeResultSerial);

    /// <summary>Gets a number that changes with every enchanting reply.</summary>
    public uint EnchantResultSerial => Volatile.Read(ref _enchantResultSerial);

    /// <summary>Gets a number that changes with every answer to a press of the drill.</summary>
    public uint DrillResultSerial => Volatile.Read(ref _drillResultSerial);

    /// <summary>Gets what the last series of drilling did and cost.</summary>
    public DrillSeriesView LastDrill
    {
        get
        {
            lock (_bag.Gate)
            {
                return _lastDrill;
            }
        }
    }

    /// <summary>Gets the last enchanting reply.</summary>
    public EnchantOutcomeView LastEnchantResult
    {
        get
        {
            lock (_bag.Gate)
            {
                return _lastEnchantResult;
            }
        }
    }

    /// <summary>Runs the pulse down; the caller holds the world lock.</summary>
    public void TickLocked(float dt)
    {
        if (this.FeedbackTimer > 0f)
        {
            this.FeedbackTimer = MathF.Max(0f, this.FeedbackTimer - dt);
        }
    }

    /// <summary>Clears the pulse when the hero parts from the world; outcome, level and serials stay.</summary>
    public void Forget()
    {
        lock (_bag.Gate)
        {
            this.FeedbackTimer = 0f;
        }
    }

    /// <summary>Records an upgrade reply and tells it; a refusal is told only.</summary>
    public void ApplyForgeReply(OpStatus status, ForgeSeriesView series)
    {
        ArgumentNullException.ThrowIfNull(series);
        lock (_bag.Gate)
        {
            if (status == OpStatus.Ok)
            {
                this.FeedbackTimer = FeedbackSeconds;
                this.LastSeries = series;
                this.LastOutcome = series.Net;
                this.LastNewLevel = series.NewLevel;
                _ = Interlocked.Increment(ref _forgeResultSerial);
            }

            _notices.OnForgeResultLocked(status, series);
        }
    }

    /// <summary>Records the reply to a series of drilling; a refusal is told only.</summary>
    public void ApplyDrillReply(OpStatus status, DrillSeriesView series)
    {
        lock (_bag.Gate)
        {
            // Every answer ends the press; a refused one leaves no series to show, only its notice.
            _lastDrill = status == OpStatus.Ok ? series : DrillSeriesView.None;
            _ = Interlocked.Increment(ref _drillResultSerial);
            if (status != OpStatus.Ok)
            {
                _notices.OnRefusedLocked(status);
            }
        }
    }

    /// <summary>Records an enchanting reply and tells it; every reply counts, so the panel can show a refusal.</summary>
    public void ApplyEnchantReply(EnchantOutcomeView result, OpStatus status)
    {
        lock (_bag.Gate)
        {
            _lastEnchantResult = result;
            _ = Interlocked.Increment(ref _enchantResultSerial);
            _notices.OnEnchantResultLocked(result, status);
        }
    }
}
