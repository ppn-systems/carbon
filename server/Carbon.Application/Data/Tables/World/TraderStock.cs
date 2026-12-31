// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.World;

[Table("trader_stock")]
internal partial struct TraderStock
{
    [Key]
    public long TraderKey;

    public long Epoch;
    public byte[] Sold;
}
