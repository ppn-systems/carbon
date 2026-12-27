// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Networking.Session;
using FluentAssertions;
using Xunit;
using Carbon.Contracts.Entities;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-038: a wait for a <c>MutationResultEvent</c> takes only the reply to its own request.</summary>
public sealed class MutationRepliesTests
{
    public static TheoryData<string, ushort> Filters => new()
    {
        { nameof(MutationReplies.CreateCharacter), IdentityOpCode.CreateCharacter },
        { nameof(MutationReplies.SignOut), IdentityOpCode.SignOut },
        { nameof(MutationReplies.RespawnCharacter), EntityOpCode.RespawnCharacter },
        { nameof(MutationReplies.RevokeRememberToken), IdentityOpCode.RevokeRememberToken },
    };

    [Theory]
    [MemberData(nameof(Filters))]
    public void Filter_MatchesItsOwnRequest_AndNotAMapEditsReply(string name, ushort requestOpCode)
    {
        Func<MutationResultEvent, bool> filter = name switch
        {
            nameof(MutationReplies.CreateCharacter) => MutationReplies.CreateCharacter,
            nameof(MutationReplies.SignOut) => MutationReplies.SignOut,
            nameof(MutationReplies.RespawnCharacter) => MutationReplies.RespawnCharacter,
            _ => MutationReplies.RevokeRememberToken,
        };
        using MutationResultEvent own = new() { Status = OpStatus.Ok, RequestOpCode = requestOpCode };
        using MutationResultEvent mapEdit = new() { Status = OpStatus.Ok, RequestOpCode = MapOpCode.HarvestProp };

        filter(own).Should().BeTrue();
        filter(mapEdit).Should().BeFalse("a harvest sent without waiting answers with a MutationResultEvent too");
    }
}
