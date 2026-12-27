// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Passwords;
using FluentAssertions;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>The password rules server and client share.</summary>
public sealed class PasswordRulesTests
{
    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void IsAllowedLength_Boundaries(int length, bool allowed) =>
        PasswordRules.IsAllowedLength(new string('a', length)).Should().Be(allowed);

    [Theory]
    [InlineData("secret", "secret", false)]
    [InlineData("secret", "Secret", true)]
    public void IsDifferent_IsExact(string current, string next, bool different) =>
        PasswordRules.IsDifferent(current, next).Should().Be(different);
}
