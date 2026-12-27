// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Tokens.C2S;
using Carbon.Contracts.Identity.Tokens.S2C;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Security.Primitives;
using Nalix.Environment.Random;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Remember-me token packets (ADR-037) carry the token as a <see cref="Bytes32"/>, byte for byte.</summary>
public sealed class RememberTokenPacketTests
{
    private static Bytes32 RandomToken() => new(Csprng.GetBytes(Bytes32.Size));

    [Fact]
    public void IssueRememberTokenReply_RoundTrip_KeepsTheTokenAndExpiry()
    {
        Bytes32 token = RandomToken();
        using IssueRememberTokenReply result = new() { Status = OpStatus.Ok, Token = token, ExpiresAtUnixSeconds = 1_798_000_000L };

        using IssueRememberTokenReply copy = IssueRememberTokenReply.Deserialize(result.Serialize());

        Assert.Equal(OpStatus.Ok, copy.Status);
        Assert.True(copy.Token == token);
        Assert.True(BitwiseOperations.FixedTimeEquals(copy.Token.AsSpan(), token.AsSpan()));
        Assert.Equal(1_798_000_000L, copy.ExpiresAtUnixSeconds);
    }

    [Fact]
    public void TokenSignInRequestAndRevoke_RoundTrip_KeepTheToken()
    {
        Bytes32 token = RandomToken();
        using SignInWithToken signIn = new() { Token = token, ClientProtocolVersion = WireProtocol.Version };
        using RevokeRememberToken revoke = new() { Token = token };

        using SignInWithToken signInCopy = SignInWithToken.Deserialize(signIn.Serialize());
        using RevokeRememberToken revokeCopy = RevokeRememberToken.Deserialize(revoke.Serialize());

        Assert.True(signInCopy.Token == token);
        Assert.Equal(WireProtocol.Version, signInCopy.ClientProtocolVersion);
        Assert.True(revokeCopy.Token == token);
    }
}
