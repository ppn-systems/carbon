// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>What the floors from one floor upwards pay, without any chance (ADR-225 D9).</summary>
/// <remarks>Packed: the serializer copies an unmanaged row as it lies in memory.</remarks>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial record struct TowerHeightWire
{
    /// <summary>First floor it holds for.</summary>
    [SerializeOrder(0)]
    public ushort FromFloor { get; set; }

    /// <summary>Gold of a floor passed for the first time.</summary>
    [SerializeOrder(1)]
    public int Gold { get; set; }

    /// <summary>Gold on top in the chest of a fifth floor.</summary>
    [SerializeOrder(2)]
    public int ChestGold { get; set; }

    /// <summary>Things a chest draws.</summary>
    [SerializeOrder(3)]
    public byte Picks { get; set; }

    /// <summary>
    /// How many rows of the chest items belong to this height, in their order. Of these the first
    /// <see cref="SureGems"/> are the gems one of which a tenth floor holds for certain.
    /// </summary>
    [SerializeOrder(4)]
    public byte Items { get; set; }

    /// <summary>The gems at the start of the rows.</summary>
    [SerializeOrder(5)]
    public byte SureGems { get; set; }
}
