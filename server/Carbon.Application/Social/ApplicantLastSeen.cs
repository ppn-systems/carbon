// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social;

/// <summary>When an applicant who is not online was last seen, as their saved character tells it.</summary>
internal sealed partial class ApplicantLastSeen(ICharacterStore? characters, ILogger logger)
{
    /// <summary>Reads the time of the character row. Call outside the social lock.</summary>
    /// <param name="characterId">The applicant.</param>
    /// <returns>Unix seconds, or 0 when there is no such time to read.</returns>
    public async ValueTask<long> ReadUnixSecondsAsync(Guid characterId)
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
            LogUnread(logger, characterId, ex);
            return 0L;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The last visit of applicant {CharacterId} could not be read.")]
    private static partial void LogUnread(ILogger logger, Guid characterId, Exception exception);
}
