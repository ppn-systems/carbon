// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Abstractions.Security;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Nalix.Codec.Security.Hashing;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The PBKDF2 hasher (ADR-131): what opens a verifier, what does not, and what a change of the setting does.</summary>
[Collection(PasswordCostTestGroup.Name)]
public sealed class Pbkdf2PasswordHasherTests
{
    private const string Password = "open sesame";

    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Verify_RightAndWrongPassword_AreToldApart()
    {
        PasswordVerifier verifier = _hasher.Hash(Password);

        _hasher.Verify(Password, verifier).Should().Be(PasswordCheck.Right);
        _hasher.Verify("open sesamE", verifier).Should().Be(PasswordCheck.Wrong);
        _hasher.Verify(string.Empty, verifier).Should().Be(PasswordCheck.Wrong);
    }

    [Fact]
    public void Hash_SamePasswordTwice_DiffersBySalt() => _hasher.Hash(Password).Should().NotBe(_hasher.Hash(Password));

    // The package reads the count from the process's configuration at each call, so one process has one setting at a time:
    // what is shown here is that a value made under one setting is right under another.
    [Fact]
    public void Verify_AfterTheSettingWentUp_IsRightButCheap_AndAfterItWentDown_IsRight()
    {
        using PasswordCost cost = new(2_000);
        PasswordVerifier verifier = _hasher.Hash(Password);

        cost.Set(3_000);
        _hasher.Verify(Password, verifier).Should().Be(PasswordCheck.RightButCheap);
        _hasher.Verify("wrong password", verifier).Should().Be(PasswordCheck.Wrong);
        cost.Set(1_000);
        _hasher.Verify(Password, verifier).Should().Be(PasswordCheck.Right);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64 at all!")]
    [InlineData("AAAA")]
    public void Verify_DamagedOrForeignText_IsWrong(string stored) =>
        _hasher.Verify(Password, new PasswordVerifier(stored)).Should().Be(PasswordCheck.Wrong);

    [Fact]
    public void Verify_ShortenedOrExtendedOrFlipped_IsWrong()
    {
        byte[] bytes = Convert.FromBase64String(_hasher.Hash(Password).Stored);

        this.Check(bytes[..^1]).Should().Be(PasswordCheck.Wrong);
        this.Check([.. bytes, 0]).Should().Be(PasswordCheck.Wrong);
        foreach (int index in new[] { 0, 1, 5, 40, bytes.Length - 1 })
        {
            byte[] flipped = [.. bytes];
            flipped[index] ^= 0x01;
            this.Check(flipped).Should().Be(PasswordCheck.Wrong, $"byte {index} was changed");
        }
    }

    // The package's older form carries no count and would be checked with the setting instead, so a right one is refused.
    [Fact]
    public void Verify_FormWithoutACount_IsWrongThoughThePasswordFits()
    {
        Pbkdf2.Hash(Password, out byte[] salt, out byte[] hash);
        byte[] withoutCount = [2, .. salt, .. hash];

        Pbkdf2.Encoded.Verify(Password, Convert.ToBase64String(withoutCount)).Should().BeTrue("the package takes it");
        this.Check(withoutCount).Should().Be(PasswordCheck.Wrong);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void Verify_CountOutsideTheSetting_IsWrongAtOnce(int rounds)
    {
        byte[] bytes = Convert.FromBase64String(_hasher.Hash(Password).Stored);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(1), rounds);

        this.Check(bytes).Should().Be(PasswordCheck.Wrong);
    }

    private PasswordCheck Check(byte[] bytes) => _hasher.Verify(Password, new PasswordVerifier(Convert.ToBase64String(bytes)));
}
