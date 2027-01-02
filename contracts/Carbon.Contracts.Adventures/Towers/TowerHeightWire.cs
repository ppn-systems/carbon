// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Adventures.Towers;

/// <summary>What the floors from one floor upwards pay, told without what any bag holds (ADR-230 D5).</summary>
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

    /// <summary>The bag a fifth floor pays.</summary>
    [SerializeOrder(3)]
    public ushort Bag { get; set; }

    /// <summary>The gem bag a tenth floor pays besides.</summary>
    [SerializeOrder(4)]
    public ushort GemBag { get; set; }
}
