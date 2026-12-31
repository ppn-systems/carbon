// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social.Applications;

/// <summary>Who an application is from and what they are shown as when they are accepted.</summary>
internal sealed partial class GuildApplicants(
    SocialState state,
    GuildSeats seats,
    GuildApplicationBook applications,
    ShownCharacters shown,
    CharacterStore? characters)
{
    /// <summary>Gets who applied under that name to the guild of the sender.</summary>
    public Guid? FindId(ulong connectionId, string applicantName)
    {
        lock (state.Gate)
        {
            return seats.TryGetLocked(connectionId, out GuildSeat sender)
                ? applications.Find(sender.Guild.Id, applicantName)?.CharacterId
                : null;
        }
    }

    /// <summary>Reads when a character was last seen, 0 when that is not known. Never under the social gate.</summary>
    public async ValueTask<long> ReadLastSeenAsync(Guid characterId)
    {
        if (characters is null)
        {
            return 0L;
        }

        try
        {
            CharacterRecord? record = await characters.FindByIdAsync(characterId).ConfigureAwait(false);
            return record is null ? 0L : record.LastOnlineUtcMs / 1000L;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogUnread(state.Logger, characterId, ex);
            return 0L;
        }
    }

    /// <summary>
    /// Gets what the applicant is shown as: live while online, else what they applied with, seen when they were last
    /// read offline or, without that, when they applied. Needs the social gate.
    /// </summary>
    public ShownCharacter ShownLocked(GuildApplicationRecord application, Guid? seenId, long seenUnixSeconds) =>
        shown.ShownLocked(
            application.CharacterId,
            application.CharacterName,
            application.Power,
            application.ClassId,
            application.CharacterId == seenId && seenUnixSeconds > 0L ? seenUnixSeconds : application.CreatedUtc.ToUnixTimeSeconds());

    [LoggerMessage(Level = LogLevel.Warning, Message = "The last visit of applicant {CharacterId} could not be read.")]
    private static partial void LogUnread(ILogger logger, Guid characterId, Exception exception);
}
