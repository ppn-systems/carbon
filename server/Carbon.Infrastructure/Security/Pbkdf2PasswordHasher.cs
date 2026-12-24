// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Security;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Options;
using Nalix.Codec.Security.Hashing;
using Nalix.Codec.Security.Primitives;
using Nalix.Environment.Configuration;

namespace Carbon.Infrastructure.Security;

/// <summary>
/// Nalix PBKDF2 password hasher with constant-time verification and zero third-party native dependencies.
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int MinSaltBytes = 8;

    /// <summary>
    /// Initializes a new instance of the <see cref="Pbkdf2PasswordHasher"/> class with the iteration count of
    /// <see cref="SecurityOptions"/> (<c>[Security]</c> in <c>server.ini</c>). The count is not stored with a hash, so
    /// changing it locks every account out.
    /// </summary>
    public Pbkdf2PasswordHasher()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Pbkdf2PasswordHasher"/> class with an explicit
    /// PBKDF2 iteration count.
    /// </summary>
    /// <param name="iterations">Number of PBKDF2 iterations to configure in <see cref="SecurityOptions"/>.</param>
    public Pbkdf2PasswordHasher(int iterations)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterations);
        SecurityOptions security = ConfigurationManager.Instance.Get<SecurityOptions>();
        security.Pbkdf2Iterations = iterations;
        ConfigurationManager.Instance.MarkManuallyConfigured<SecurityOptions>();
    }

    /// <inheritdoc/>
    public void HashPassword(string password, out Bytes32 hash, out byte[] salt)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        Pbkdf2.Hash(password, out salt, out byte[] derived);
        try
        {
            hash = new Bytes32(derived);
        }
        finally
        {
            MemorySecurity.ZeroMemory(derived);
        }
    }

    /// <inheritdoc/>
    public bool Verify(string password, in Bytes32 expectedHash, ReadOnlySpan<byte> salt)
    {
        if (string.IsNullOrEmpty(password) || expectedHash.IsZero || salt.Length < MinSaltBytes)
        {
            return false;
        }

        byte[] expectedBytes = expectedHash.ToByteArray();
        byte[] saltBytes = salt.ToArray();
        try
        {
            return Pbkdf2.Verify(password, saltBytes, expectedBytes);
        }
        finally
        {
            MemorySecurity.ZeroMemory(expectedBytes);
        }
    }
}
