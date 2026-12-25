// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Security;

/// <summary>Makes and checks the verifiers accounts are signed in with (ADR-131).</summary>
public interface IPasswordHasher
{
    /// <summary>Hashes a password with a random salt at the cost the setting asks for today.</summary>
    /// <param name="password">Plaintext password.</param>
    PasswordVerifier Hash(string password);

    /// <summary>Checks a password in constant time, at the cost the verifier carries. Never throws for a damaged value.</summary>
    /// <param name="password">Plaintext password candidate.</param>
    /// <param name="verifier">The stored value.</param>
    PasswordCheck Verify(string password, PasswordVerifier verifier);
}
