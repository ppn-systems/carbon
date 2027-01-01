// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity.Passwords;
using Carbon.Application.Identity.Security;
using Carbon.Runtime.Composition.Accounts;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>The ways into an account. Closing it closes the gate passwords are hashed behind.</summary>
internal sealed record ServerAccounts : IDisposable
{
    public required AccountServices Services { get; init; }

    public required IPasswordChangeService Passwords { get; init; }

    public required AccountStores Stores { get; init; }

    public required IPasswordHasher Hasher { get; init; }

    public required PasswordHashGate HashGate { get; init; }

    public required KickedAccounts Kicked { get; init; }

    public void Dispose() => this.HashGate.Dispose();
}
