// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Net;
using FluentAssertions;
using Xunit;

namespace Carbon.Primitives.Tests;

public sealed class AddressOriginRuleTests
{
    [Theory]
    [InlineData("127.0.0.1", AddressOrigin.ThisMachine)]
    [InlineData("127.255.255.254", AddressOrigin.ThisMachine)]
    [InlineData("::1", AddressOrigin.ThisMachine)]
    [InlineData("[::1]", AddressOrigin.ThisMachine)]
    [InlineData("::ffff:127.0.0.1", AddressOrigin.ThisMachine)]
    [InlineData(" localhost ", AddressOrigin.ThisMachine)]
    [InlineData("10.0.0.1", AddressOrigin.LocalNetwork)]
    [InlineData("10.255.255.255", AddressOrigin.LocalNetwork)]
    [InlineData("172.16.0.1", AddressOrigin.LocalNetwork)]
    [InlineData("172.31.255.254", AddressOrigin.LocalNetwork)]
    [InlineData("192.168.1.20", AddressOrigin.LocalNetwork)]
    [InlineData("169.254.3.4", AddressOrigin.LocalNetwork)]
    [InlineData("::ffff:192.168.1.20", AddressOrigin.LocalNetwork)]
    [InlineData("fe80::1", AddressOrigin.LocalNetwork)]
    [InlineData("fe80::1%eth0", AddressOrigin.LocalNetwork)]
    [InlineData("febf::1", AddressOrigin.LocalNetwork)]
    [InlineData("fc00::1", AddressOrigin.LocalNetwork)]
    [InlineData("fd7a:115c:a1e0::2", AddressOrigin.LocalNetwork)]
    [InlineData("fdfd::1a2b:3c4d", AddressOrigin.LocalNetwork)]
    [InlineData("100.64.0.1", AddressOrigin.Tailscale)]
    [InlineData("100.127.255.254", AddressOrigin.Tailscale)]
    [InlineData("::ffff:100.101.102.103", AddressOrigin.Tailscale)]
    [InlineData("26.12.34.56", AddressOrigin.Radmin)]
    [InlineData("25.7.8.9", AddressOrigin.Hamachi)]
    [InlineData("2620:9b::1907:809", AddressOrigin.Hamachi)]
    [InlineData("8.8.8.8", AddressOrigin.Elsewhere)]
    [InlineData("172.15.255.255", AddressOrigin.Elsewhere)]
    [InlineData("172.32.0.1", AddressOrigin.Elsewhere)]
    [InlineData("192.169.0.1", AddressOrigin.Elsewhere)]
    [InlineData("192.0.2.10", AddressOrigin.Elsewhere)]
    [InlineData("100.63.255.255", AddressOrigin.Elsewhere)]
    [InlineData("100.128.0.1", AddressOrigin.Elsewhere)]
    [InlineData("24.255.255.255", AddressOrigin.Elsewhere)]
    [InlineData("27.0.0.1", AddressOrigin.Elsewhere)]
    [InlineData("0.0.0.0", AddressOrigin.Elsewhere)]
    [InlineData("::", AddressOrigin.Elsewhere)]
    [InlineData("::ffff:8.8.8.8", AddressOrigin.Elsewhere)]
    [InlineData("fec0::1", AddressOrigin.Elsewhere)]
    [InlineData("2001:db8::1", AddressOrigin.Elsewhere)]
    [InlineData("2620:9b:1::1", AddressOrigin.Elsewhere)]
    [InlineData(null, AddressOrigin.Unreadable)]
    [InlineData("", AddressOrigin.Unreadable)]
    [InlineData("   ", AddressOrigin.Unreadable)]
    [InlineData("friend.local", AddressOrigin.Unreadable)]
    [InlineData("10", AddressOrigin.Unreadable)]
    [InlineData("10.1", AddressOrigin.Unreadable)]
    [InlineData("192.168.1.20:57210", AddressOrigin.Unreadable)]
    [InlineData("192.168.1", AddressOrigin.Unreadable)]
    [InlineData("[]", AddressOrigin.Unreadable)]
    public void Of_AnAddress_SaysWhereItComesFrom(string? address, AddressOrigin origin) =>
        AddressOriginRule.Of(address).Should().Be(origin);
}
