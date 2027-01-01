// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Progression.Config;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Lifecycle.Singleplayer;

/// <summary>
/// Whether the owner of a local world has lost their one life, and the file beside the world that says so to the list of
/// worlds (ADR-202 D12). The end itself is kept with the character; the file only repeats it, and is written anew from the
/// store whenever the world is opened.
/// </summary>
/// <param name="accounts">Where the owner's account is found.</param>
/// <param name="characters">Where the owner's characters are read.</param>
/// <param name="path">The file; <see langword="null"/> where no list reads one.</param>
/// <param name="realms">What a character's sức mạnh is called.</param>
/// <param name="logger">Logger.</param>
internal sealed class OwnerLifeEndTracker(
    AccountStore accounts, CharacterStore characters, string? path, PowerRealmConfig realms, ILogger logger)
{
    private const string OwnerUsername = "LOCAL";

    private volatile bool _ended;

    /// <summary>Gets whether the owner only looks on at their own world.</summary>
    public bool HasEnded => _ended;

    /// <summary>Takes an end just written: the owner's marks the world, a guest's does not.</summary>
    public async Task TakeAsync(LifeEnd life)
    {
        try
        {
            AccountRecord? owner = await accounts.FindByUsernameAsync(OwnerUsername).ConfigureAwait(false);
            if (owner?.Id == life.AccountId)
            {
                this.Mark(life.Day, life.Power);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The store holds the end already: nothing said to the list may keep the world from holding it too.
            logger.LogWarning(ex, "The world's list could not be told of an end; the next start tells it from the store.");
        }
    }

    /// <summary>Makes the file agree with the store, which a backup put back may have changed under it.</summary>
    public async Task ReconcileAsync()
    {
        AccountRecord? owner = await accounts.FindByUsernameAsync(OwnerUsername).ConfigureAwait(false);
        IReadOnlyList<CharacterRecord> owned = owner is null ? [] : await characters.ListByAccountAsync(owner.Id).ConfigureAwait(false);
        foreach (CharacterRecord character in owned)
        {
            if (character.IsLifeEnded)
            {
                this.Mark(character.LifeEndedOnDay, character.Power);
                return;
            }
        }

        _ended = false;
        this.Write(null);
    }

    private void Mark(int day, ulong power)
    {
        _ended = true;
        this.Write(string.Create(CultureInfo.InvariantCulture, $"day = {day}\nrealm = {realms.Resolve(power).Code}\n"));
    }

    // A list that cannot be told is no reason to stop a world whose store already holds the end.
    private void Write(string? text)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            if (text is null)
            {
                File.Delete(path);
                return;
            }

            string waiting = path + ".tmp";
            File.WriteAllText(waiting, text);
            File.Move(waiting, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The world's end file could not be written; the list will not show the world as ended.");
        }
    }
}
