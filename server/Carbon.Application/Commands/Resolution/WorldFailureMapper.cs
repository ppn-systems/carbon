// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Resolution;

/// <summary>
/// Translates world tick <see cref="WorldAdminOutcome"/> errors into localized <see cref="CommandOutcome"/> responses (ADR-065).
/// </summary>
public static class WorldFailureMapper
{
    /// <summary>Maps an unsuccessful world admin outcome onto a structured command error.</summary>
    public static CommandOutcome Map(WorldAdminOutcome outcome, string fallbackArg)
    {
        if (outcome.Status == OpStatus.OutOfRange)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, outcome.Arg0, "-1000000..1000000");
        }

        if (outcome.Status == OpStatus.NotFound)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, fallbackArg);
        }

        if (outcome.Status == OpStatus.Forbidden)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, fallbackArg);
        }

        if (outcome.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(
                CommandFeedbackCode.InvalidArgument,
                outcome.Arg0.Length > 0 ? outcome.Arg0 : fallbackArg,
                CommandFeedbackTokens.Valid);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.TargetUnavailable, fallbackArg);
    }
}
