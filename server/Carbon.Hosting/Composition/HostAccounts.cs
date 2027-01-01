// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity.Passwords;
using Carbon.Application.Identity.Security;
using Carbon.Hosting.Composition.Accounts;

namespace Carbon.Hosting.Composition;

/// <summary>The ways into an account. Closing it closes the gate passwords are hashed behind.</summary>
internal sealed record HostAccounts : IDisposable
{
    public required AccountServices Services { get; init; }

    public required IPasswordChangeService Passwords { get; init; }

    public required AccountStores Stores { get; init; }

    public required IPasswordHasher Hasher { get; init; }

    public required PasswordHashGate HashGate { get; init; }

    public required KickedAccounts Kicked { get; init; }

    public void Dispose() => this.HashGate.Dispose();
}
