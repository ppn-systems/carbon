// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Runtime.Security;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The value an account keeps in place of hash and salt (ADR-131).</summary>
public sealed class PasswordVerifierTests
{
    [Fact]
    public void ToString_OfTheValueAndOfTheAccount_HoldsNeitherHashNorSalt()
    {
        PasswordVerifier verifier = new Pbkdf2PasswordHasher().Hash("open sesame");
        AccountRecord account = new(Guid.NewGuid(), "ana", "ANA", verifier, DateTimeOffset.UnixEpoch, IsBanned: false);
        byte[] bytes = Convert.FromBase64String(verifier.Stored);
        string salt = Convert.ToBase64String(bytes.AsSpan(5, 30));
        string hash = Convert.ToBase64String(bytes.AsSpan(37, 30));

        foreach (string text in new[] { verifier.ToString(), account.ToString(), $"{account}" })
        {
            text.Should().NotContain(verifier.Stored).And.NotContain(salt).And.NotContain(hash)
                .And.NotContain(verifier.Stored.Substring(8, 16));
        }

        account.ToString().Should().Contain("PasswordVerifier(hidden)");
    }

    [Fact]
    public void Equals_IsByContent()
    {
        PasswordVerifier one = new("abc");

        one.Should().Be(new PasswordVerifier("abc")).And.NotBe(new PasswordVerifier("abd"));
        one.GetHashCode().Should().Be(new PasswordVerifier("abc").GetHashCode());
    }
}
