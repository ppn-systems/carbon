// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.SignIn.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.SignIn.C2S;

/// <summary>
/// Client request to create a new account. Server responds with <see cref="SignInResultEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RegisterAccount : PacketBase<RegisterAccount>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.RegisterAccount;

    /// <summary>Desired account username.</summary>
    [SerializeOrder(0)]
    public string Username { get; set; } = string.Empty;

    /// <summary>Plaintext password over encrypted Nalix transport.</summary>
    [SerializeOrder(1)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Client protocol version (<see cref="WireProtocol.Version"/>).</summary>
    [SerializeOrder(2)]
    public ushort ClientProtocolVersion { get; set; } = WireProtocol.Version;
}
