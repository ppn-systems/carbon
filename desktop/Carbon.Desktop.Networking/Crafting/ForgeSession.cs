// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Desktop.Networking.Session;

namespace Carbon.Desktop.Networking.Crafting;

/// <summary>Work on items at the anvil, as the panel asks for it and reads it.</summary>
/// <param name="outbox">Where requests are sent from.</param>
/// <param name="checks">What is worth asking.</param>
/// <param name="requests">The asking.</param>
/// <param name="results">The answers.</param>
internal sealed class ForgeSession(PacketOutbox outbox, AnvilChecks checks, AnvilRequests requests, ForgeResults results)
    : SessionFeature, IForgeSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly AnvilChecks _checks = checks ?? throw new ArgumentNullException(nameof(checks));
    private readonly AnvilRequests _requests = requests ?? throw new ArgumentNullException(nameof(requests));
    private readonly ForgeResults _results = results ?? throw new ArgumentNullException(nameof(results));

    /// <inheritdoc/>
    public DrillSeriesView LastDrill => DrillSeriesView.None;

    /// <inheritdoc/>
    public uint DrillResultSerial => 0U;

    /// <inheritdoc/>
    public bool TryDrill(ushort slotIndex, byte attempts) => false;

    /// <inheritdoc/>
    public float FeedbackTimer => _results.FeedbackTimer;

    /// <inheritdoc/>
    public ForgeSeriesView LastSeries => _results.LastSeries;

    /// <inheritdoc/>
    public EnhancementOutcome LastOutcome => _results.LastOutcome;

    /// <inheritdoc/>
    public byte LastNewLevel => _results.LastNewLevel;

    /// <inheritdoc/>
    public uint ForgeResultSerial => _results.ForgeResultSerial;

    /// <inheritdoc/>
    public uint EnchantResultSerial => _results.EnchantResultSerial;

    /// <inheritdoc/>
    public EnchantOutcomeView LastEnchantResult => _results.LastEnchantResult;

    /// <inheritdoc/>
    public bool TryUpgrade(ushort slotIndex, ushort protectionItemId = 0, byte attempts = 1)
    {
        if (!_outbox.CanSend || attempts is < 1 or > UpgradeInventoryItem.MaxAttempts || !_checks.MayUpgrade(slotIndex, protectionItemId))
        {
            return false;
        }

        _requests.SendUpgrade(slotIndex, protectionItemId, attempts);
        return true;
    }

    /// <inheritdoc/>
    public bool TryEnchant(ushort slotIndex, EnchantAction action, ushort scrollItemId, byte lineIndex)
    {
        if (!_outbox.CanSend || !_checks.MayEnchant(slotIndex, action, scrollItemId, out ushort expectedItemId))
        {
            return false;
        }

        _requests.SendEnchant(slotIndex, expectedItemId, action, scrollItemId, lineIndex);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySocket(SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        // The socket tab only offers actions it could check; the server re-checks everything and rolls the cut (ADR-093).
        if (!_outbox.CanSend || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        _requests.SendSocket(action, slotIndex, socketIndex, gemSlotIndex);
        return true;
    }
}
