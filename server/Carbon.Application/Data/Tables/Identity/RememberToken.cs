// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Abstractions.Primitives;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Identity;

[Table("remember_tokens")]
internal partial struct RememberToken
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    [Index(IsUnique = true)]
    public Bytes32 TokenHash;

    [Index]
    [ForeignKey(typeof(Account), OnDelete = ReferentialAction.Cascade)]
    public Guid AccountId;

    public long CreatedAtMs;
    public long ExpiresAtMs;
}
