// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Text;
using Carbon.Contracts.Common.Discovery;
using Carbon.Contracts.Common.Wire;
using FluentAssertions;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>The call of an open local world (ADR-203 D10, D12): what is written is read, and a stranger's bytes are refused.</summary>
public sealed class LanCallTests
{
    private static byte[] Datagram(string name = "Minh's land", ushort version = WireProtocol.Version, ushort port = 57210, byte players = 2, byte capacity = 8)
    {
        byte[] bytes = new byte[LanCall.MaxBytes];
        int length = LanCallCodec.Write(new LanCall(version, name, port, players, capacity), bytes);
        return bytes[..length];
    }

    // A datagram with the name's bytes put in as they are, which the writer would not do.
    private static byte[] Named(byte[] name)
    {
        byte[] head = Datagram(string.Empty);
        head[10] = (byte)name.Length;
        return [.. head, .. name];
    }

    private static byte[] Changed(int at, byte value)
    {
        byte[] bytes = Datagram();
        bytes[at] = value;
        return bytes;
    }

    public static TheoryData<string, byte[]> Hostile() => new()
    {
        { "nothing", [] },
        { "a mark alone", "CRBL"u8.ToArray() },
        { "a header short of one byte", Datagram(string.Empty)[..10] },
        { "another mark", Changed(0, (byte)'X') },
        { "cut inside the name", Datagram()[..^1] },
        { "a byte too many", [.. Datagram(), 0] },
        { "a name longer than it says", Changed(10, 1) },
        { "a name shorter than it says", Changed(10, 255) },
        { "longer than a call can be", new byte[LanCall.MaxBytes + 1] },
        { "far longer than a call", new byte[65507] },
        { "no port", Datagram(port: 0) },
        { "nobody in", Datagram(players: 0) },
        { "more in than may be", Datagram(players: 8, capacity: 7) },
        { "room for more than a world holds", Datagram(capacity: LanCall.MaxCapacity + 1) },
        { "a name longer than allowed", Named([.. Enumerable.Repeat((byte)'a', LanCall.MaxNameBytes + 1)]) },
        { "a half character", Named([0xC3]) },
        { "bytes that are no text", Named([0xFF, 0xFE]) },
        { "an encoded surrogate", Named([0xED, 0xA0, 0x80]) },
        { "an overlong form", Named([0xC0, 0xAF]) },
        { "a nul", Named("a\0b"u8.ToArray()) },
        { "a line break", Named("a\nb"u8.ToArray()) },
        { "a terminal escape", Named("a\u001b[2J"u8.ToArray()) },
        { "a next-line control", Named(Encoding.UTF8.GetBytes("a\u0085b")) },
        { "a right-to-left override", Named(Encoding.UTF8.GetBytes("a\u202Eb")) },
        { "a left-to-right mark", Named(Encoding.UTF8.GetBytes("a\u200Eb")) },
        { "an isolate", Named(Encoding.UTF8.GetBytes("a\u2066b")) },
        { "an arabic letter mark", Named(Encoding.UTF8.GetBytes("a\u061Cb")) },
        { "a zero width space", Named(Encoding.UTF8.GetBytes("a\u200Bb")) },
        { "a line separator", Named(Encoding.UTF8.GetBytes("a\u2028b")) },
    };

    [Theory]
    [MemberData(nameof(Hostile))]
    public void TryRead_AHostileDatagram_IsRefused(string what, byte[] datagram)
    {
        LanCallCodec.TryRead(datagram, out LanCall call).Should().BeFalse(what);

        call.Should().Be(default(LanCall));
    }

    [Theory]
    [InlineData("Minh's land")]
    [InlineData("Đất của Minh – thế giới số 1")]
    [InlineData("")]
    public void TryRead_WhatWasWritten_IsTheSame(string name)
    {
        LanCallCodec.TryRead(Datagram(name), out LanCall call).Should().BeTrue();

        call.Should().Be(new LanCall(WireProtocol.Version, name, 57210, 2, 8));
    }

    [Fact]
    public void TryRead_AnotherWireVersion_IsReadAndSaysSo()
    {
        LanCallCodec.TryRead(Datagram(version: 700), out LanCall call).Should().BeTrue();

        call.WireVersion.Should().Be(700);
        call.Name.Should().Be("Minh's land");
    }

    [Fact]
    public void Write_ANameTooLong_IsCutBetweenTwoCharacters()
    {
        byte[] datagram = Datagram(new string('ế', 100));

        LanCallCodec.TryRead(datagram, out LanCall call).Should().BeTrue();
        call.Name.Should().Be(new string('ế', LanCall.MaxNameBytes / 3));
    }

    [Fact]
    public void Write_ANameWithSteeringCharacters_LeavesThemOut()
    {
        byte[] datagram = Datagram("  a\u202Eb\nc\u001bd\uD800 ");

        LanCallCodec.TryRead(datagram, out LanCall call).Should().BeTrue();
        call.Name.Should().Be("abcd\uFFFD");
    }

    [Fact]
    public void TryRead_RandomBytes_NeverThrowsAndWhatItTakesIsSound()
    {
        Random random = new(203);
        byte[] good = Datagram();
        for (int i = 0; i < 200_000; i++)
        {
            byte[] bytes = new byte[random.Next(0, LanCall.MaxBytes + 4)];
            random.NextBytes(bytes);

            // Half of them begin like a call, or nothing past the mark would be tried.
            if (i % 2 == 0)
            {
                good.AsSpan(0, Math.Min(bytes.Length, random.Next(4, good.Length))).CopyTo(bytes);
                if (bytes.Length > 10)
                {
                    bytes[10] = (byte)(bytes.Length - 11);
                }
            }

            if (LanCallCodec.TryRead(bytes, out LanCall call))
            {
                call.Port.Should().NotBe(0);
                call.Players.Should().BeInRange(1, call.Capacity);
                ((int)call.Capacity).Should().BeLessThanOrEqualTo(LanCall.MaxCapacity);
                call.Name.EnumerateRunes().Should().OnlyContain(c => LanCallName.Allows(c));
            }
        }
    }
}
