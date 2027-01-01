// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Identity.Security;

namespace Carbon.Hosting.Composition.Accounts;

/// <summary>What every way into an account obeys.</summary>
internal sealed record SignInRules(
    LoginAttemptGate Attempts,
    IWorldDoor Door,
    string? LaunchSecret,
    ShutdownDoors Doors,
    KickedAccounts Kicked,
    TimeProvider Time);
