// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.S2C;

/// <summary>
/// One page of the recipient's inbox, newest first, and the postage terms (ADR-110 D3). The item columns hold the stacks of
/// all letters in order; <see cref="ItemCounts"/> says how many belong to each.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListMailReply : PacketBase<ListMailReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ListMailReply;

    /// <summary>Page shown, from 0.</summary>
    [SerializeOrder(0)]
    public ushort Page { get; set; }

    /// <summary>Letters in the inbox.</summary>
    [SerializeOrder(1)]
    public ushort Total { get; set; }

    /// <summary>Unopened letters.</summary>
    [SerializeOrder(2)]
    public ushort Unread { get; set; }

    /// <summary>Postage of a letter.</summary>
    [SerializeOrder(3)]
    public long Postage { get; set; }

    /// <summary>Extra postage of each attached stack.</summary>
    [SerializeOrder(4)]
    public long PostagePerItem { get; set; }

    /// <summary>Extra postage in percent of the attached gold.</summary>
    [SerializeOrder(5)]
    public byte GoldPercent { get; set; }

    /// <summary>Most gold one letter carries.</summary>
    [SerializeOrder(6)]
    public long MaxGold { get; set; }

    /// <summary>Letter ids.</summary>
    [SerializeOrder(7)]
    public ulong[] Ids { get; set; } = [];

    /// <summary><see cref="MailLimits.Read"/> and <see cref="MailLimits.Returned"/> per letter.</summary>
    [SerializeOrder(8)]
    public byte[] LetterFlags { get; set; } = [];

    /// <summary>Who wrote each letter; for a returned one, who did not collect it.</summary>
    [SerializeOrder(9)]
    public string[] SenderNames { get; set; } = [];

    /// <summary>Message per letter.</summary>
    [SerializeOrder(10)]
    public string[] Texts { get; set; } = [];

    /// <summary>Unclaimed gold per letter.</summary>
    [SerializeOrder(11)]
    public long[] Gold { get; set; } = [];

    /// <summary>Seconds until the letter expires.</summary>
    [SerializeOrder(12)]
    public int[] SecondsLeft { get; set; } = [];

    /// <summary>Unclaimed stacks per letter.</summary>
    [SerializeOrder(13)]
    public byte[] ItemCounts { get; set; } = [];

    /// <summary>Item id per stack.</summary>
    [SerializeOrder(14)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Quantity per stack.</summary>
    [SerializeOrder(15)]
    public int[] Quantities { get; set; } = [];

    /// <summary>Durability per stack.</summary>
    [SerializeOrder(16)]
    public float[] Durabilities { get; set; } = [];

    /// <summary>Forge level per stack.</summary>
    [SerializeOrder(17)]
    public byte[] UpgradeLevels { get; set; } = [];

    /// <summary>Packed enchantment lines per stack.</summary>
    [SerializeOrder(18)]
    public ulong[] EnchantLines { get; set; } = [];

    /// <summary>Enchantment count per stack.</summary>
    [SerializeOrder(19)]
    public byte[] EnchantCounts { get; set; } = [];

    /// <summary>Socketed gems per stack.</summary>
    [SerializeOrder(20)]
    public ushort[] Sockets { get; set; } = [];
}
