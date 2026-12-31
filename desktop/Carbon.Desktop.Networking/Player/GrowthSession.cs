// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Growth.C2S;
using Carbon.Contracts.Entities.Skills;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Progression.Characters;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The character's growth and posture: attribute points, skill training and slots, and resting.</summary>
internal sealed class GrowthSession : IHeroGrowth
{
    private static readonly Func<MutationResult, bool> s_startReply = static r => r.RequestOpCode == EntityOpCode.StartSkillTraining;
    private static readonly Func<MutationResult, bool> s_skipReply = static r => r.RequestOpCode == EntityOpCode.SkipSkillTraining;
    private static readonly Func<MutationResult, bool> s_cancelReply = static r => r.RequestOpCode == EntityOpCode.CancelSkillTraining;

    private readonly ReplicatedWorld _world;
    private readonly LocalPlayerState _local;
    private readonly AttributeRespec _respec;
    private readonly PacketOutbox _outbox;
    private readonly GameplayCommandSender _commands;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the session.</summary>
    public GrowthSession(
        ReplicatedWorld world,
        LocalPlayerState local,
        AttributeRespec respec,
        PacketOutbox outbox,
        GameplayCommandSender commands,
        SessionFeedback feedback)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _respec = respec ?? throw new ArgumentNullException(nameof(respec));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    }

    /// <inheritdoc/>
    public HeroArchetypeClass HeroClass => _local.Growth.Class;

    /// <inheritdoc/>
    public ushort RaceId => _local.Growth.RaceId;

    /// <inheritdoc/>
    public CharacterSkillMask UnlockedSkillMask
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.Progression.UnlockedSkillMask;
            }
        }
    }

    /// <inheritdoc/>
    public ushort TrainingSkillId
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.TrainingSkillId;
            }
        }
    }

    /// <inheritdoc/>
    public byte TrainingTargetRank
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.TrainingTargetRank;
            }
        }
    }

    /// <inheritdoc/>
    public long TrainingFinishUtcMs
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.TrainingFinishUtcMs;
            }
        }
    }

    /// <inheritdoc/>
    public uint GetAttributePoints(PrimaryAttributeId attribute)
    {
        lock (_world.Gate)
        {
            return _local.Growth.Progression.GetAttribute(attribute);
        }
    }

    /// <inheritdoc/>
    public byte GetSkillRank(ushort skillId)
    {
        lock (_world.Gate)
        {
            return _local.Growth.Progression.GetSkillRank(skillId);
        }
    }

    /// <inheritdoc/>
    public void CopyEquippedSkillSlots(Span<ushort> destination)
    {
        lock (_world.Gate)
        {
            _local.Growth.Progression.CopyEquippedSkills(destination);
        }
    }

    /// <inheritdoc/>
    public bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1)
    {
        if (!_outbox.CanSend || amount == 0)
        {
            return false;
        }

        _ = _commands.SendAllocatePointAsync(kind, targetId, amount);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRespecAttributes() => _outbox.CanSend && _respec.TrySend();

    /// <inheritdoc/>
    public bool TryStartSkillTraining(ulong npcNetworkId, ushort skillId) =>
        this.Train<StartSkillTraining>(SkillTrainingOp.Start, p => (p.NpcNetworkId, p.SkillId) = (npcNetworkId, skillId), s_startReply);

    /// <inheritdoc/>
    public bool TrySkipSkillTraining(ulong npcNetworkId) =>
        this.Train<SkipSkillTraining>(SkillTrainingOp.SkipWithDiamonds, p => p.NpcNetworkId = npcNetworkId, s_skipReply);

    /// <inheritdoc/>
    public bool TryCancelSkillTraining(ulong npcNetworkId) =>
        this.Train<CancelSkillTraining>(SkillTrainingOp.Cancel, p => p.NpcNetworkId = npcNetworkId, s_cancelReply);

    private bool Train<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        SkillTrainingOp operation, Action<TPacket> fill, Func<MutationResult, bool> reply)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (!_outbox.CanSend)
        {
            return false;
        }

        _ = this.SendTrainingAsync<TPacket>(operation, fill, reply);
        return true;
    }

    // The server sends no stats push for a refused request, so the reply is what says it was refused.
    private async Task SendTrainingAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(
        SkillTrainingOp operation, Action<TPacket> fill, Func<MutationResult, bool> reply)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
        fill(lease.Value);
        OpStatus status = await MutationRequests.SendAsync(_outbox.Current, lease.Value, reply).ConfigureAwait(false);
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

    /// <inheritdoc/>
    public bool TryEquipSkillSlot(byte slotIndex, ushort skillId)
    {
        if (!_outbox.CanSend ||
            slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return false;
        }

        lock (_world.Gate)
        {
            if (skillId != 0 && _local.Growth.Progression.GetSkillRank(skillId) == 0)
            {
                return false;
            }

            _local.Growth.Progression.SetEquippedSkill(slotIndex, skillId);
        }

        _ = _commands.SendEquipSkillAsync(slotIndex, skillId);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleRest()
    {
        if (!_outbox.CanSend)
        {
            return false;
        }

        bool rest = _local.Needs.RestMode == RestMode.None;
        _ = _commands.SendRestRequestAsync(rest);
        return true;
    }
}
