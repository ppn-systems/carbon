// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.SignIn.C2S;

/// <summary>
/// Client request to sign into an existing account. Server responds with <see cref="SignInResultEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SignIn : PacketBase<SignIn>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.SignIn;

    /// <summary>Account username.</summary>
    [SerializeOrder(0)]
    public string Username { get; set; } = string.Empty;

    /// <summary>Account password over encrypted Nalix transport.</summary>
    [SerializeOrder(1)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Client protocol version (<see cref="WireProtocol.Version"/>).</summary>
    [SerializeOrder(2)]
    public ushort ClientProtocolVersion { get; set; } = WireProtocol.Version;
}
