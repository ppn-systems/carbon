// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Characters;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The character's growth and posture: attribute points, respec, skill training and slots, and resting.</summary>
internal sealed class GrowthSession
{
    private static readonly Func<MutationResult, bool> s_trainingReply = static r => r.RequestOpCode == EntityOpCode.SkillTrainingRequest;

    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedProgressionConfig _progression;
    private readonly InventorySession _inventory;
    private readonly ServerConnection _connection;
    private readonly GameplayCommandSender _commands;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the session.</summary>
    public GrowthSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedProgressionConfig progression,
        InventorySession inventory,
        ServerConnection connection,
        GameplayCommandSender commands,
        SessionFeedback feedback)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    }

    private bool CanSend => _avatar.IsReady && _connection.Tcp is { IsConnected: true };

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1)
    {
        if (!this.CanSend || amount == 0)
        {
            return false;
        }

        _ = _commands.SendAllocatePointAsync(kind, targetId, amount);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryRespecAttributes()
    {
        if (!this.CanSend)
        {
            return false;
        }

        ulong refundedPotential;
        lock (_world.Gate)
        {
            if (_local.Progression.GetTotalSpentAttributePoints() == 0)
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));
                return false;
            }

            bool isCreative = (_local.Traits & CharacterTraits.CreativeMode) != 0;
            if (!isCreative && !_inventory.HasRespecElixirLocked())
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("character.respec_need_elixir")));
                return false;
            }

            refundedPotential = _progression.Current?.ComputeTotalSpentPotential(_local.Progression) ?? 0UL;
            _feedback.Notices.Add(HudNotice.Info(GameText.Format(
                "character.respec_sent",
                new TextArg("tn", PowerNumberFormatter.FormatExact(refundedPotential)))));
        }

        _ = _commands.SendCharacterRespecAsync();
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TrySkillTraining(ulong npcNetworkId, ushort skillId, SkillTrainingOp operation)
    {
        if (!this.CanSend)
        {
            return false;
        }

        _ = this.SendTrainingAsync(npcNetworkId, skillId, operation);
        return true;
    }

    // The server sends no stats push for a refused request, so the reply is what says it was refused.
    private async Task SendTrainingAsync(ulong npcNetworkId, ushort skillId, SkillTrainingOp operation)
    {
        using PacketScope<SkillTrainingRequest> lease = PacketFactory<SkillTrainingRequest>.Acquire();
        lease.Value.NpcNetworkId = npcNetworkId;
        lease.Value.SkillId = skillId;
        lease.Value.Operation = operation;
        OpStatus status = await MutationRequests.SendAsync(_connection.Tcp, lease.Value, s_trainingReply).ConfigureAwait(false);
        if (status != OpStatus.Ok)
        {
            _feedback.Notify(HudNotice.Warning(GameText.Get(RefusalKey(operation, status))));
        }
    }

    /// <summary>Gets the line for a refused training request.</summary>
    internal static string RefusalKey(SkillTrainingOp operation, OpStatus status)
    {
        if (status == OpStatus.RateLimited)
        {
            return RequestRejections.TooFastKey;
        }

        return status == OpStatus.Conflict && operation == SkillTrainingOp.SkipWithDiamonds
            ? "skill_master.refused_diamonds"
            : "skill_master.refused";
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryEquipSkillSlot(byte slotIndex, ushort skillId)
    {
        if (!this.CanSend ||
            slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (skillId != 0 && _local.Progression.GetSkillRank(skillId) == 0)
            {
                return false;
            }

            _local.Progression.SetEquippedSkill(slotIndex, skillId);
        }

        _ = _commands.SendEquipSkillAsync(slotIndex, skillId);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.IGameplayController"/>
    public bool TryToggleRest()
    {
        if (!this.CanSend)
        {
            return false;
        }

        bool rest = _local.RestMode == RestMode.None;
        _ = _commands.SendRestRequestAsync(rest);
        return true;
    }
}
