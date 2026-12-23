// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Economy.Gems;
using Carbon.Items.Containers;
using Carbon.Application.World.Replication.Messages;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        _commands.SubmitAsync(WorldCommandKind.SocketItem, connectionId, slotIndex, gemSlotIndex, (byte)action | (socketIndex << 8));

    /// <summary>
    /// Runs one socket action at a forge (ADR-093, ADR-099). A refusal is <see cref="OpStatus.Conflict"/> (or
    /// <see cref="OpStatus.OutOfRange"/> without a forge) and spends nothing. Synchronous form used by the tick and tests;
    /// handlers use <see cref="SubmitSocketItemAsync"/> (ADR-017).
    /// </summary>
    public WorldMutationOutcome TrySocketItem(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[StackSlotCap]);
        long gold = 0L;
        long diamonds = 0L;
        ulong walletSequence = 0UL;
        SocketAttempt attempt;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                    state.IsDead ||
                    !_simulation.Entities.HasTransform(state.Entity))
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
                }

                Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
                attempt = _inventory.Socket(state, action, slotIndex, socketIndex, gemSlotIndex, playerPos, _mutationSlotScratch);
                if (!attempt.IsOk)
                {
                    return new WorldMutationOutcome(attempt.Error == SocketError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict, 0U);
                }

                this.RecomputeDerivedStatsLocked(state);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (action == SocketAction.Insert)
                {
                    this.OnAchievementDeedLocked(state, AchievementDeed.GemSocketed, attempt.ResultItemId);
                }

                // The cut is the only random result, so the player is told which gem came out.
                if (action == SocketAction.Cut)
                {
                    this.QueueSystemNoticeLocked(connectionId, SystemNoticeKind.GemCut, [attempt.ResultItemId.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
                }

                if (_isTickDraining)
                {
                    this.StageMutationSlotsLocked(connectionId);
                    this.EnqueueStatsSyncLocked(state, leveledUp: false);
                    if (attempt.GoldSpent > 0L)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: false);
                    this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                    slotBuffer.CopyFrom(_mutationSlotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                SendSlotsOutbound(_outboundSink, connectionId, slotBuffer.Items);
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldownBuffer.Items);
                if (attempt.GoldSpent > 0L)
                {
                    ICommerceOutboundSink commerceSink = _outboundSink;
                    commerceSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }
            }

            return new WorldMutationOutcome(OpStatus.Ok, attempt.ResultItemId);
        }
        finally
        {
            cooldownBuffer.Dispose();
            slotBuffer.Dispose();
        }
    }
}
