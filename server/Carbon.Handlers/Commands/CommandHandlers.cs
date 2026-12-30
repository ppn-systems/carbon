// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Commands.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Commands;

/// <summary>
/// Authoritative slash command packet handler (<see cref="SocialOpCode.RunCommandLine"/>, ADR-065).
/// </summary>
[PacketHandler("Carbon.Commands")]
public sealed class CommandHandlers
{
    private readonly ICommandOrders _orders;
    private readonly ICommandAnswerPort _answers;
    private readonly IConnectionRoleTracker _roles;
    private readonly IOnlinePlayerRoster _roster;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="CommandHandlers"/> class.</summary>
    public CommandHandlers(
        ICommandOrders orders,
        ICommandAnswerPort answers,
        IConnectionRoleTracker roles,
        IOnlinePlayerRoster roster,
        ISessionTransportRegistry transports)
    {
        _orders = orders ?? throw new ArgumentNullException(nameof(orders));
        _answers = answers ?? throw new ArgumentNullException(nameof(answers));
        _roles = roles ?? throw new ArgumentNullException(nameof(roles));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>
    /// Opcode <c>0x7020</c>. Begins the order and returns: the answer follows when the order has run, and the time limit of
    /// this request does not cut it off (ADR-137).
    /// </summary>
    [PacketOpcode(SocialOpCode.RunCommandLine)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(12, 4)]
    [PacketTimeout(5_000)]
    public ValueTask HandleRunCommandLineAsync(IPacketContext<RunCommandLine> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The context is pooled and returns with this method: only these values go on (audit TS-4).
        string rawCommand = context.Packet.Text;
        ushort sequenceId = context.Packet.SequenceId;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);

        string characterName = _roster.TryGetCharacterName(connectionId, out string name) ? name : string.Empty;
        if (!_roles.TryGetCaller(connectionId, characterName, out CommandCaller? caller) || caller is null)
        {
            this.AnswerTargetUnavailable(connectionId, sequenceId, characterName);
            return ValueTask.CompletedTask;
        }

        _ = _orders.RunAsync(caller, sequenceId, rawCommand);
        return ValueTask.CompletedTask;
    }

    private void AnswerTargetUnavailable(ulong connectionId, ushort sequenceId, string characterName) =>
        _ = _answers.AnswerAsync(
            connectionId,
            sequenceId,
            CommandFeedbackCode.TargetUnavailable,
            isError: true,
            [characterName.Length > 0 ? characterName : "player"]).AsTask();
}
