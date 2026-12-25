// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Social;

/// <summary>
/// The guild vault (ADR-085): sends <see cref="GuildVaultCommand"/> and keeps the latest <see cref="GuildVaultStatus"/>
/// and <see cref="GuildVaultLog"/> pushes (network thread) while the player wants the window.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
/// <param name="reached">Told that the player reaches for the guild chest (ADR-135).</param>
public sealed class GuildVaultSession(Func<TcpSession?> tcp, Action reached) : IGuildVaultSession
{
    private const ushort AnyBagSlot = ushort.MaxValue;

    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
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

        bool sent = this.Send(GuildVaultAction.Open, byte.MaxValue, AnyBagSlot, 0, 0L);
        if (sent)
        {
            _reached();
        }

        return sent;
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
    public bool TryDeposit(byte vaultSlot, ushort bagSlot, ushort itemId, ushort quantity = 0) =>
        this.Active is not null && this.Send(GuildVaultAction.Deposit, vaultSlot, bagSlot, itemId, 0L, quantity);

    /// <inheritdoc/>
    public bool TryWithdraw(byte vaultSlot, ushort bagSlot, ushort itemId) =>
        this.Active is not null && this.Send(GuildVaultAction.Withdraw, vaultSlot, bagSlot, itemId, 0L);

    /// <inheritdoc/>
    public bool TryDonate(long gold) =>
        gold > 0L && this.Active is not null && this.Send(GuildVaultAction.Donate, byte.MaxValue, AnyBagSlot, 0, gold);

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
    public void OnStatus(GuildVaultStatus pkt)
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
            byte[] indices = pkt.SlotIndices ?? [];
            for (int i = 0; i < indices.Length; i++)
            {
                if (indices[i] >= slots.Length || i >= pkt.ItemIds.Length || i >= pkt.Quantities.Length || pkt.ItemIds[i] == 0 || pkt.Quantities[i] <= 0)
                {
                    continue;
                }

                slots[indices[i]] = new ItemSlot(
                    pkt.ItemIds[i],
                    pkt.Quantities[i],
                    InstanceId: 0UL,
                    Durability: i < pkt.Durabilities.Length ? pkt.Durabilities[i] : 0f,
                    UpgradeLevel: i < pkt.UpgradeLevels.Length ? pkt.UpgradeLevels[i] : (byte)0,
                    FreshnessSeconds: i < pkt.FreshnessSeconds.Length ? pkt.FreshnessSeconds[i] : 0f,
                    Enchantments: new ItemEnchantments(
                        i < pkt.EnchantLines.Length ? pkt.EnchantLines[i] : 0UL, i < pkt.EnchantCounts.Length ? pkt.EnchantCounts[i] : (byte)0),
                    Sockets: new ItemSockets(i < pkt.Sockets.Length ? pkt.Sockets[i] : (ushort)0));
            }

            Volatile.Write(ref _active, new GuildVaultContents(
                pkt.Level, pkt.SlotCount, pkt.Donated, pkt.LevelGold, pkt.NextLevelGold, pkt.WithdrawalsLeft, slots, _active?.Log ?? []));
        }
    }

    /// <summary>Takes the pushed log (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnLog(GuildVaultLog pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        lock (_gate)
        {
            if (!_wanted || _active is null)
            {
                return;
            }

            string[] names = pkt.Names ?? [];
            int count = Math.Min(names.Length, Math.Min(pkt.Kinds.Length, Math.Min(pkt.ItemIds.Length, Math.Min(pkt.Amounts.Length, pkt.UnixSeconds.Length))));
            GuildVaultLine[] lines = new GuildVaultLine[count];
            for (int i = 0; i < count; i++)
            {
                lines[i] = new GuildVaultLine(names[i] ?? string.Empty, (GuildVaultLogKind)pkt.Kinds[i], pkt.ItemIds[i], pkt.Amounts[i], pkt.UnixSeconds[i]);
            }

            Volatile.Write(ref _active, _active with { Log = lines });
        }
    }

    private static async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession session, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    private bool Send(GuildVaultAction action, byte vaultSlot, ushort bagSlot, ushort itemId, long gold, ushort quantity = 0)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync<GuildVaultCommand>(session, p =>
        {
            p.Action = action;
            p.VaultSlot = vaultSlot;
            p.BagSlot = bagSlot;
            p.Quantity = quantity;
            p.ExpectedItemId = itemId;
            p.Gold = gold;
        });
        return true;
    }
}
