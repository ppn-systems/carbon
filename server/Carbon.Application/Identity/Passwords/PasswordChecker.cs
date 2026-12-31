// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;
using Nalix.Codec.Security.Hashing;
using Nalix.Codec.Security.Primitives;

namespace Carbon.Application.Identity.Passwords;

/// <summary>
/// The only place a typed password is compared: with a stored verifier behind the hashing gate, or with the launch
/// secret of a singleplayer world in fixed time.
/// </summary>
public sealed class PasswordChecker
{
    private readonly IPasswordHasher _hasher;
    private readonly PasswordHashGate _hashGate;
    private readonly Lazy<PasswordVerifier> _nobodys;

    /// <summary>Initializes a new instance of the <see cref="PasswordChecker"/> class.</summary>
    /// <param name="hasher">The password hasher.</param>
    /// <param name="hashGate">The gate every password hash runs behind.</param>
    public PasswordChecker(IPasswordHasher hasher, PasswordHashGate hashGate)
    {
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _hashGate = hashGate ?? throw new ArgumentNullException(nameof(hashGate));
        _nobodys = new Lazy<PasswordVerifier>(() => _hasher.Hash(Guid.NewGuid().ToString("N")));
    }

    /// <summary>Gets a verifier no password opens, made once, at today's cost.</summary>
    public PasswordVerifier NobodysVerifier => _nobodys.Value;

    /// <summary>Compares <paramref name="password"/> with a stored verifier, once a hashing slot is free.</summary>
    public Task<PasswordCheck> CheckAsync(string password, PasswordVerifier verifier, CancellationToken ct) =>
        _hashGate.RunAsync(() => _hasher.Verify(password, verifier), ct);

    /// <summary>
    /// Compares <paramref name="password"/> with <see cref="NobodysVerifier"/>, so that a name nobody has takes as long
    /// as a wrong password (audit SEC-2).
    /// </summary>
    public async Task CheckAgainstNobodyAsync(string password, CancellationToken ct) =>
        _ = await _hashGate.RunAsync(() => _hasher.Verify(password, _nobodys.Value), ct).ConfigureAwait(false);

    /// <summary>Gets whether <paramref name="password"/> is <paramref name="secret"/>, in time that tells nothing about either.</summary>
    public static bool IsSecret(string password, string secret)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(secret);
        Span<byte> expected = stackalloc byte[32];
        Span<byte> actual = stackalloc byte[32];
        Digest(secret, expected);
        Digest(password, actual);
        return BitwiseOperations.FixedTimeEquals(expected, actual);
    }

    private static void Digest(ReadOnlySpan<char> value, Span<byte> destination)
    {
        int maxBytes = Encoding.UTF8.GetMaxByteCount(value.Length);
        Span<byte> buffer = maxBytes <= 256 ? stackalloc byte[256] : new byte[maxBytes];
        int written = Encoding.UTF8.GetBytes(value, buffer);
        _ = Keccak256.TryHashData(buffer[..written], destination);
    }
}
