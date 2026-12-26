// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Application.Identity;

namespace Carbon.Host.Composition;

/// <summary>What every way into an account obeys.</summary>
internal sealed record SignInRules(
    LoginAttemptGate Attempts,
    SingleplayerAuthOptions Singleplayer,
    ShutdownDoors Doors,
    KickedAccounts Kicked,
    TimeProvider Time);
