// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.World;

[Table("build_permissions")]
[Index(nameof(OwnerId), nameof(GuestId), IsUnique = true)]
internal partial struct BuildPermission
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    public ulong OwnerId;
    public ulong GuestId;
}
