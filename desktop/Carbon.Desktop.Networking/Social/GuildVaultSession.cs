// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Contracts.Social.GuildVault.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Networking.Social;

/// <summary>
/// The guild vault (ADR-085): sends the vault requests and keeps the latest <see cref="GuildVaultChangedEvent"/>
/// and <see cref="GuildVaultLogChangedEvent"/> pushes (network thread) while the player wants the window.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="reached">Told that the player reaches for the guild chest (ADR-135).</param>
internal sealed class GuildVaultSession(PacketOutbox outbox, Action reached) : IGuildVaultSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly Action _reached = reached ?? throw new ArgumentNullException(nameof(reached));
    private readonly Lock _gate = new();
    private GuildVaultContents? _active;
    private GuildVaultResult _refusal;
    private bool _wanted;

    /// <inheritdoc/>
    public GuildVaultContents? Active => Volatile.Read(ref _active);

    /// <inheritdoc/>
    public bool TryOpen()
    {
        lock (_gate)
        {
            _wanted = true;
            _refusal = GuildVaultResult.Ok;
        }

        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<OpenGuildVault>(session, static _ => { });
        _reached();
        return true;
    }

    /// <summary>Forgets the vault and a refusal not shown yet (the world session ended).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _wanted = false;
            _refusal = GuildVaultResult.Ok;
            Volatile.Write(ref _active, null);
        }
    }

    /// <inheritdoc/>
    public void Close()
    {
        lock (_gate)
        {
            _wanted = false;
            Volatile.Write(ref _active, null);
        }
    }

    /// <inheritdoc/>
    public bool TryDeposit(byte vaultSlot, ushort bagSlot, ushort itemId, ushort quantity = 0)
    {
        if (this.Active is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DepositInGuildVault>(session, p =>
        {
            p.VaultSlot = vaultSlot;
            p.BagSlot = bagSlot;
            p.Quantity = quantity;
            p.ExpectedItemId = itemId;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryWithdraw(byte vaultSlot, ushort bagSlot, ushort itemId)
    {
        if (this.Active is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<WithdrawFromGuildVault>(session, p =>
        {
            p.VaultSlot = vaultSlot;
            p.BagSlot = bagSlot;
            p.Quantity = 0;
            p.ExpectedItemId = itemId;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryDonate(long gold)
    {
        if (gold <= 0L || this.Active is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DonateToGuild>(session, p => p.Gold = gold);
        return true;
    }

    /// <inheritdoc/>
    public GuildVaultResult TryTakeRefusal()
    {
        lock (_gate)
        {
            GuildVaultResult refusal = _refusal;
            _refusal = GuildVaultResult.Ok;
            return refusal;
        }
    }

    /// <summary>Takes a vault reply or push (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(GuildVaultChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (!_wanted)
            {
                return;
            }

            if (pkt.Result != GuildVaultResult.Ok)
            {
                _refusal = pkt.Result;
            }

            if (pkt.SlotCount == 0)
            {
                // No vault in the reply: the window closes when the right to see it is gone, or it never opened.
                if (pkt.Result is GuildVaultResult.NotInGuild or GuildVaultResult.OutOfReach || _active is null)
                {
                    _wanted = false;
                    Volatile.Write(ref _active, null);
                }

                return;
            }

            ItemSlot[] slots = new ItemSlot[SocialLimits.MaxGuildVaultSlots];
            foreach (ItemSlotWire row in pkt.Slots ?? [])
            {
                if (row.SlotIndex < slots.Length)
                {
                    slots[row.SlotIndex] = row.ToItem();
                }
            }

            Volatile.Write(ref _active, new GuildVaultContents(
                pkt.Level, pkt.SlotCount, pkt.Donated, pkt.LevelGold, pkt.NextLevelGold, pkt.WithdrawalsLeft, slots, _active?.Log ?? []));
        }
    }

    /// <summary>Takes the pushed log (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnLog(GuildVaultLogChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (!_wanted || _active is null)
            {
                return;
            }

            GuildVaultLogLineWire[] rows = pkt.Lines ?? [];
            GuildVaultLine[] lines = new GuildVaultLine[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                GuildVaultLogLineWire row = rows[i];
                lines[i] = new GuildVaultLine(row.Name ?? string.Empty, row.Kind, row.ItemId, row.Amount, row.AtUnixMs / 1000L);
            }

            Volatile.Write(ref _active, _active with { Log = lines });
        }
    }
}
