// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Bounties;

/// <summary>One slot of the daily bounty board (ADR-077).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct BountyContractWire
{
    /// <summary>Zero-based board slot.</summary>
    [SerializeOrder(0)]
    public byte SlotIndex { get; set; }

    /// <summary>What the contract asks for.</summary>
    [SerializeOrder(1)]
    public BountyObjectiveKind ObjectiveKind { get; set; }

    /// <summary>The character's state for this slot.</summary>
    [SerializeOrder(2)]
    public BountySlotState State { get; set; }

    /// <summary>Target monster archetype id.</summary>
    [SerializeOrder(3)]
    public ushort TargetId { get; set; }

    /// <summary>Kills required.</summary>
    [SerializeOrder(4)]
    public ushort RequiredCount { get; set; }

    /// <summary>Kills counted so far.</summary>
    [SerializeOrder(5)]
    public ushort CurrentCount { get; set; }

    /// <summary>Gold reward.</summary>
    [SerializeOrder(6)]
    public int RewardGold { get; set; }

    /// <summary>Power and Potential reward (ADR-080).</summary>
    [SerializeOrder(7)]
    public ulong RewardPotential { get; set; }

    /// <summary>Bonus reward item id, 0 for none.</summary>
    [SerializeOrder(8)]
    public ushort RewardItemId { get; set; }

    /// <summary>Bonus reward stack count.</summary>
    [SerializeOrder(9)]
    public ushort RewardItemCount { get; set; }

    /// <summary>Diamond reward (ADR-080).</summary>
    [SerializeOrder(10)]
    public int RewardDiamonds { get; set; }
}
