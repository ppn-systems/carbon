// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity.SignIn.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.SignIn.S2C;

/// <summary>
/// Server reply to <see cref="RegisterAccount"/> or <see cref="SignIn"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SignInResultEvent : PacketBase<SignInResultEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.SignInResultEvent;

    /// <summary>Authentication result status.</summary>
    [SerializeOrder(0)]
    public AuthStatus Status { get; set; }

    /// <summary>Authenticated account identifier, or <see cref="Guid.Empty"/> on failure.</summary>
    [SerializeOrder(1)]
    public Guid AccountId { get; set; }
}
