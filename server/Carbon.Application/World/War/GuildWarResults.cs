// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Data.Stores.Social;
using Carbon.Combat.War;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.War;

/// <summary>
/// The results of fought wars: today's, for the daily limits, the renown they give and their saves, one after another.
/// Only used under the war world's lock, except <see cref="LoadTodayAsync"/>, which runs before the wars do.
/// </summary>
/// <param name="store">Keeps the results.</param>
/// <param name="roster">Gets the renown.</param>
/// <param name="time">Names the day a war ends on.</param>
/// <param name="logger">Hears of a save that failed.</param>
internal sealed class GuildWarResults(GuildWarStore store, IGuildWarRoster roster, TimeProvider time, ILogger logger)
{
    private readonly GuildWarDayBook _today = new();

    /// <summary>Gets the task of the result saves.</summary>
    public Task Saves { get; private set; } = Task.CompletedTask;

    /// <summary>Takes in today's results (boot).</summary>
    public async Task LoadTodayAsync()
    {
        long dayStart = GuildWarDayBook.DayStartUnixMs(time.GetUtcNow().ToUnixTimeMilliseconds());
        IReadOnlyList<GuildWarResultRecord> results = await store.LoadResultsSinceAsync(dayStart).ConfigureAwait(false);
        foreach (GuildWarResultRecord r in results)
        {
            _today.Add(new GuildWarDayEntry(r.FirstGuildId, r.SecondGuildId, r.EndedUnixMs, r.FirstRenown, r.SecondRenown));
        }
    }

    /// <summary>
    /// Finishes a fought war: what today still allows decides the renown, which both guilds get at once, and the result is
    /// saved after the ones before it.
    /// </summary>
    /// <returns><see langword="false"/> when the war was not being fought.</returns>
    public bool Finish(GuildWar war, int forfeitWinner, ulong tick)
    {
        long nowMs = time.GetUtcNow().ToUnixTimeMilliseconds();
        Guid a = war.GuildId(0);
        Guid b = war.GuildId(1);
        if (!war.Finish(forfeitWinner, _today.Tally(a, b, nowMs), tick))
        {
            return false;
        }

        GuildWarResultRecord result = new(Guid.NewGuid(), a, b, nowMs, war.Board.Score(0), war.Board.Score(1), war.Renown(0), war.Renown(1));
        _today.Add(new GuildWarDayEntry(a, b, nowMs, war.Renown(0), war.Renown(1)));
        roster.AddRenown(a, war.Renown(0));
        roster.AddRenown(b, war.Renown(1));
        this.Saves = this.SaveAfterAsync(this.Saves, result);
        return true;
    }

    private async Task SaveAfterAsync(Task previous, GuildWarResultRecord result)
    {
        await previous.ConfigureAwait(false);
        try
        {
            await store.SaveResultAsync(result).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogError(ex, "Saving guild war result {WarId} failed; its renown is lost on restart.", result.WarId);
        }
    }
}
