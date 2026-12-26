// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.C2S;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A request that carried a password or a token holds neither once it is back in the pool: the pool's reset sees to it,
/// so the client wipes no password by hand. The pool is the one the client runs with. It is the process's, so these tests
/// run alone.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class PooledSecretTests
{
    private static readonly Bytes32 s_token = new([.. new byte[31], 9]);

    [Fact]
    public void RequestsThatCarriedASecret_HoldNoneOnceTheyAreBackInThePool()
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            AuthLogin login;
            using (PacketScope<AuthLogin> lease = PacketFactory<AuthLogin>.Acquire())
            {
                login = lease.Value;
                login.Password = "password123";
            }

            AuthRegister register;
            using (PacketScope<AuthRegister> lease = PacketFactory<AuthRegister>.Acquire())
            {
                register = lease.Value;
                register.Password = "password123";
            }

            PasswordChangeRequest change;
            using (PacketScope<PasswordChangeRequest> lease = PacketFactory<PasswordChangeRequest>.Acquire())
            {
                change = lease.Value;
                change.CurrentPassword = "password123";
                change.NewPassword = "password456";
            }

            TokenSignInRequest signIn;
            using (PacketScope<TokenSignInRequest> lease = PacketFactory<TokenSignInRequest>.Acquire())
            {
                signIn = lease.Value;
                signIn.Token = s_token;
            }

            RememberTokenRevoke revoke;
            using (PacketScope<RememberTokenRevoke> lease = PacketFactory<RememberTokenRevoke>.Acquire())
            {
                revoke = lease.Value;
                revoke.Token = s_token;
            }

            login.Password.Should().BeNullOrEmpty();
            register.Password.Should().BeNullOrEmpty();
            change.CurrentPassword.Should().BeNullOrEmpty();
            change.NewPassword.Should().BeNullOrEmpty();
            signIn.Token.IsZero.Should().BeTrue();
            revoke.Token.IsZero.Should().BeTrue();
        }
        finally
        {
            PacketRegistry.Configure(null);
        }
    }
}
