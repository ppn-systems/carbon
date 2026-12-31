// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Core;

[Table("schema_version")]
internal partial struct SchemaVersion
{
    [Key]
    public int Id;

    public int Version;
}
