// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("guild_vault_slots")]
[Index(nameof(GuildId), nameof(Slot), IsUnique = true)]
internal partial struct GuildVaultSlot
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    [Index]
    public Guid GuildId;

    public byte Slot;
    public uint ItemId;
    public int Quantity;
    public ulong InstanceId;
    public float Durability;
    public byte UpgradeLevel;
    public float FreshnessSeconds;
    public ulong EnchantLines;
    public byte EnchantCount;
    public ushort Sockets;
}
