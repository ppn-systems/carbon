// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Core;

[Table("gameplay_secret")]
internal partial struct GameplaySecret
{
    [Key]
    public int Id;

    public byte[] Secret;
}
