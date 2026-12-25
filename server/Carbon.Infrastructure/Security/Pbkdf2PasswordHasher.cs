// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Abstractions.Security;
using Nalix.Codec.Security.Hashing;
using Nalix.Codec.Security.Primitives;

namespace Carbon.Infrastructure.Security;

/// <summary>
/// PBKDF2 in the Nalix encoded form, which carries its own number of rounds (ADR-131). The rounds of a new verifier are
/// the process's setting (<c>[Security] Pbkdf2Iterations</c> in <c>server.ini</c>); a check uses the rounds it finds.
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    // Base64 of [version][rounds, 4 bytes little endian][salt, 32][hash, 32], the only form of the package with rounds.
    private const int EncodedBytes = 1 + sizeof(int) + Pbkdf2.SaltSize + Pbkdf2.KeySize;
    private const byte VersionWithRounds = 3;

    // The most the setting allows. A damaged count above it would hold a hashing slot for hours.
    private const int MostRounds = 10_000_000;

    /// <inheritdoc/>
    public PasswordVerifier Hash(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        return new PasswordVerifier(Pbkdf2.Encoded.Hash(password));
    }

    /// <inheritdoc/>
    public PasswordCheck Verify(string password, PasswordVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(verifier);
        if (string.IsNullOrEmpty(password) || !TryReadRounds(verifier.Stored, out int rounds) ||
            !Pbkdf2.Encoded.Verify(password, verifier.Stored))
        {
            return PasswordCheck.Wrong;
        }

        return rounds < Pbkdf2.Iterations ? PasswordCheck.RightButCheap : PasswordCheck.Right;
    }

    private static bool TryReadRounds(string stored, out int rounds)
    {
        Span<byte> bytes = stackalloc byte[EncodedBytes];
        try
        {
            bool read = Convert.TryFromBase64String(stored, bytes, out int written) &&
                written == EncodedBytes &&
                bytes[0] == VersionWithRounds;
            rounds = read ? BinaryPrimitives.ReadInt32LittleEndian(bytes[1..]) : 0;
            return rounds is > 0 and <= MostRounds;
        }
        finally
        {
            MemorySecurity.ZeroMemory(bytes);
        }
    }
}
