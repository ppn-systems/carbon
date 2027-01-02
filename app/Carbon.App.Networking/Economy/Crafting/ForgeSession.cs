// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.C2S;
using Carbon.Economy.Enchanting;
using Carbon.Items.Containers;

namespace Carbon.App.Networking.Economy.Crafting;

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
    public DrillSeriesView LastDrill => _results.LastDrill;

    /// <inheritdoc/>
    public uint DrillResultSerial => _results.DrillResultSerial;

    /// <inheritdoc/>
    public bool TryDrill(ushort slotIndex, byte attempts)
    {
        if (!this.MaySocket(slotIndex) || attempts is < 1 or > DrillSocket.MaxAttempts)
        {
            return false;
        }

        _requests.SendDrill(slotIndex, attempts);
        return true;
    }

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
    public bool TryEnchant(ushort slotIndex, ushort scrollItemId)
    {
        if (!this.MayAsk(slotIndex, EnchantAction.Enchant, scrollItemId, out ushort itemId))
        {
            return false;
        }

        _requests.SendEnchant(slotIndex, itemId, scrollItemId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryCleanse(ushort slotIndex, ushort scrollItemId, byte lineIndex)
    {
        if (!this.MayAsk(slotIndex, EnchantAction.Cleanse, scrollItemId, out ushort itemId))
        {
            return false;
        }

        _requests.SendCleanse(slotIndex, itemId, scrollItemId, lineIndex);
        return true;
    }

    /// <inheritdoc/>
    public bool TryReroll(ushort slotIndex, ushort scrollItemId, byte lineIndex)
    {
        if (!this.MayAsk(slotIndex, EnchantAction.Reroll, scrollItemId, out ushort itemId))
        {
            return false;
        }

        _requests.SendReroll(slotIndex, itemId, scrollItemId, lineIndex);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySetGem(ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        if (!this.MaySocket(slotIndex))
        {
            return false;
        }

        _requests.SendSetGem(slotIndex, socketIndex, gemSlotIndex);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRemoveGem(ushort slotIndex, byte socketIndex)
    {
        if (!this.MaySocket(slotIndex))
        {
            return false;
        }

        _requests.SendRemoveGem(slotIndex, socketIndex);
        return true;
    }

    /// <inheritdoc/>
    public bool TryCutGem(ushort slotIndex)
    {
        if (!this.MaySocket(slotIndex))
        {
            return false;
        }

        _requests.SendCutGem(slotIndex);
        return true;
    }

    /// <inheritdoc/>
    public bool TryCombineGems(ushort slotIndex)
    {
        if (!this.MaySocket(slotIndex))
        {
            return false;
        }

        _requests.SendCombineGems(slotIndex);
        return true;
    }

    /// <inheritdoc/>
    public bool TryCombineAllGems(GemKind kind)
    {
        if (!_outbox.CanSend)
        {
            return false;
        }

        _requests.SendCombineAllGems(kind);
        return true;
    }

    private bool MayAsk(ushort slotIndex, EnchantAction action, ushort scrollItemId, out ushort expectedItemId)
    {
        expectedItemId = 0;
        return _outbox.CanSend && _checks.MayEnchant(slotIndex, action, scrollItemId, out expectedItemId);
    }

    // The socket tab only offers what it could check; the server re-checks everything and rolls the cut (ADR-093).
    private bool MaySocket(ushort slotIndex) => _outbox.CanSend && slotIndex < PlayerInventoryLayout.TotalCapacity;
}
