// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Connection.Auth;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client keeps of a sign-in, and what a changed password replaces.</summary>
public sealed class RememberedSignInTests
{
    private static readonly Bytes32 s_token = new([.. new byte[31], 7]);

    [Fact]
    public void Keep_TheLaterKindOfSignInWipesTheOther_AndForgetLeavesNothingToRepeat()
    {
        RememberedSignIn signIn = new();
        signIn.CanReconnect.Should().BeFalse();

        signIn.KeepToken("host", 7, s_token);
        signIn.CanReconnect.Should().BeTrue();
        signIn.KeepPassword("host", 7, "name", "secret1");
        signIn.Token.IsZero.Should().BeTrue();
        signIn.CanReconnect.Should().BeTrue();

        signIn.KeepToken("host", 7, s_token);
        signIn.Password.Should().BeEmpty();
        signIn.Username.Should().BeEmpty();

        signIn.Forget();
        signIn.CanReconnect.Should().BeFalse();
        signIn.Token.IsZero.Should().BeTrue();
    }

    [Fact]
    public void PasswordChanged_ATypedSignIn_KeepsTheNewPasswordAndAsksForATokenOnlyForItsOwnAccount()
    {
        RememberedSignIn signIn = new();
        signIn.KeepPassword("host", 7, "name", "secret1");

        signIn.PasswordChanged("secret2", "NAME").Should().Be(TokenRenewal.ForNextStart);
        signIn.Password.Should().Be("secret2");
        signIn.PasswordChanged("secret3", "other").Should().Be(TokenRenewal.None);
        signIn.PasswordChanged(string.Empty, rememberedUsername: null).Should().Be(TokenRenewal.None);
        signIn.Password.Should().Be("secret3");
    }

    [Fact]
    public void PasswordChanged_ATokenSignIn_AsksForANewTokenForTheReconnect()
    {
        RememberedSignIn signIn = new();
        signIn.KeepToken("host", 7, s_token);

        signIn.PasswordChanged("secret2", rememberedUsername: null).Should().Be(TokenRenewal.ForReconnect);
        signIn.Password.Should().BeEmpty();
    }
}
