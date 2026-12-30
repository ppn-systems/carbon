// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("friends")]
[Index(nameof(CharacterId), nameof(FriendId), IsUnique = true)]
internal partial struct Friend
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    [Index]
    public Guid CharacterId;

    public Guid FriendId;
    public string FriendName;
}
