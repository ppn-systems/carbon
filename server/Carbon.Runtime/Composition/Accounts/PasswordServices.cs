// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Security;
using Carbon.Application.Identity.Passwords;

namespace Carbon.Runtime.Composition.Accounts;

/// <summary>One hasher, one gate it hashes behind and one checker over both, for sign-in and password change alike.</summary>
internal sealed record PasswordServices(IPasswordHasher Hasher, PasswordHashGate Gate, PasswordChecker Checker);
