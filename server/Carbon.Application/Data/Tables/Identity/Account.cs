// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Identity;

[Table("accounts")]
internal partial struct Account
{
    [Key]
    public Guid Id;

    public string Username;

    [Index(IsUnique = true)]
    public string NormalizedUsername;

    public string PasswordVerifier;

    public long CreatedAtMs;

    public bool IsBanned;

    public string RoleId;
}
