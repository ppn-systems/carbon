// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Progression.Achievements;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Achievements.State;

/// <summary>
/// Brings each character's saved progress into the book once, and saves what changed. A failed load or save is tried
/// again by a later flush.
/// </summary>
public sealed class AchievementStorage
{
    private readonly Lock _loadsGate = new();
    private readonly List<Task> _loads = [];
    private readonly AchievementBook _book;
    private readonly AchievementAnnouncer _announcer;
    private readonly AchievementCatalog _catalog;
    private readonly AchievementStore? _store;
    private readonly IAchievementHistory? _history;
    private readonly ILogger? _logger;

    /// <summary>Initializes a new instance of the <see cref="AchievementStorage"/> class.</summary>
    /// <param name="book">The characters.</param>
    /// <param name="announcer">Who says what a load earned.</param>
    /// <param name="catalog">The achievements.</param>
    /// <param name="store">Saved progress, or <see langword="null"/> to keep it in memory only.</param>
    /// <param name="history">What existing characters had before achievements (ADR-108 D2).</param>
    /// <param name="logger">Store failures.</param>
    public AchievementStorage(
        AchievementBook book,
        AchievementAnnouncer announcer,
        AchievementCatalog catalog,
        AchievementStore? store,
        IAchievementHistory? history = null,
        ILogger? logger = null)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _store = store;
        _history = history;
        _logger = logger;
    }

    /// <summary>Starts the load of a character unless it is loaded or loading.</summary>
    internal void StartLoad(Guid characterId)
    {
        if (!_book.TryBeginLoad(characterId))
        {
            return;
        }

        Task load = this.LoadAsync(characterId);
        lock (_loadsGate)
        {
            if (!load.IsCompleted)
            {
                _loads.Add(load);
            }
        }
    }

    /// <summary>Waits for every load that has started (tests, shutdown).</summary>
    public Task WaitForLoadsAsync()
    {
        lock (_loadsGate)
        {
            return Task.WhenAll(_loads);
        }
    }

    /// <summary>Saves every changed character, retries failed loads and forgets saved characters who left.</summary>
    public async Task FlushAsync(CancellationToken ct = default)
    {
        foreach (Guid characterId in _book.Unloaded())
        {
            this.StartLoad(characterId);
        }

        await this.WaitForLoadsAsync().ConfigureAwait(false);
        lock (_loadsGate)
        {
            _ = _loads.RemoveAll(static t => t.IsCompleted);
        }

        // Without a store the book holds the only copy: nothing is saved and nobody is forgotten.
        List<AchievementView> unsaved = _book.TakeUnsaved();
        if (_store is null)
        {
            return;
        }

        foreach (AchievementView view in unsaved)
        {
            CharacterAchievementRecord record = AchievementRecordText.Write(view.CharacterId, view.Counters, view.Earned, view.TitleId);
            try
            {
                await _store.UpsertAsync(record, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _book.KeepUnsaved(record.CharacterId);
                _logger?.LogWarning(ex, "Failed to persist achievements for character {CharacterId}", record.CharacterId);
            }
        }

        _book.ForgetSaved();
    }

    private async Task LoadAsync(Guid characterId)
    {
        try
        {
            CharacterAchievementRecord? record = _store is null
                ? null
                : await _store.LoadAsync(characterId).ConfigureAwait(false);
            uint[]? history = record is null && _history is not null
                ? await _history.ReadAsync(characterId).ConfigureAwait(false)
                : null;
            AchievementProgress? saved = record is null ? null : AchievementRecordText.Read(_catalog, record);
            AchievementView view = _book.CompleteLoad(characterId, saved, history, out List<AchievementDefinition>? earned);
            if (earned is not null)
            {
                _announcer.Earned(view, earned);
            }
            else
            {
                _announcer.Tab(view);
            }

            _announcer.Title(view);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nothing is saved for an unloaded character, so the stored progress is never overwritten.
            _book.FailLoad(characterId);
            _logger?.LogWarning(ex, "Failed to load achievements for character {CharacterId}", characterId);
        }
    }
}
