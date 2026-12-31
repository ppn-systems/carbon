// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Activities.Quests;

/// <summary>
/// The list of the quest book: the chapters as captions with the quests the player has finished and the current one. Later
/// quests are never listed. Holds the scroll position and which quest is read.
/// </summary>
internal sealed class QuestLog
{
    private readonly List<QuestLogEntry> _entries = new(96);
    private QuestCatalog? _catalog;
    private int _completed = -1;
    private int? _chosen;
    private int? _held;
    private bool _reveal;

    public ScrollRange Range { get; } = new();

    public UiScrollBar ScrollBar { get; } = new();

    public IReadOnlyList<QuestLogEntry> Entries => _entries;

    /// <summary>Gets the quest that is read, or -1 when there is none.</summary>
    public int Chosen => _held ?? _chosen ?? Math.Min(_completed, (_catalog?.Count ?? 0) - 1);

    /// <summary>Keeps <paramref name="quest"/> read while its moment lasts, whatever else is chosen; null lets go.</summary>
    public void Hold(int? quest) => _held = quest;

    /// <summary>Gets the rows in the list's rectangle.</summary>
    public UiRowList Rows(in Carbon.Graphics.Batching.Common.RectangleF list) =>
        new(list, QuestWindowLayout.RowH, QuestWindowLayout.RowPitch, this.Range);

    /// <summary>Follows the quest chain and measures the list; call before drawing or hit-testing.</summary>
    public void Sync(QuestCatalog catalog, int completed, in Carbon.Graphics.Batching.Common.RectangleF list)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        completed = Math.Clamp(completed, 0, catalog.Count);
        if (!ReferenceEquals(catalog, _catalog) || completed != _completed)
        {
            _catalog = catalog;
            _completed = completed;
            _chosen = null;
            _reveal = true;
            this.Build(catalog, completed);
        }

        this.Range.Resize(_entries.Count, UiRowList.Fitting(list.Height, QuestWindowLayout.RowH, QuestWindowLayout.RowPitch));
        if (_reveal)
        {
            _reveal = false;
            _ = this.Range.Reveal(this.IndexOf(this.Chosen));
        }
    }

    /// <summary>Goes back to the current quest, as when the book is opened anew.</summary>
    public void Reset()
    {
        _chosen = null;
        _held = null;
        _reveal = true;
    }

    /// <summary>Reads the quest of the list's entry; a caption changes nothing.</summary>
    public void Choose(int entry)
    {
        if (entry >= 0 && entry < _entries.Count && !_entries[entry].IsCaption)
        {
            _chosen = _entries[entry].Quest;
        }
    }

    private int IndexOf(int quest)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Quest == quest && quest >= 0)
            {
                return i;
            }
        }

        return 0;
    }

    private void Build(QuestCatalog catalog, int completed)
    {
        _entries.Clear();
        int chapter = 0;
        for (int i = 0; i <= completed && i < catalog.Count; i++)
        {
            QuestDefinition quest = catalog[i];
            if (quest.Chapter != chapter)
            {
                chapter = quest.Chapter;
                _entries.Add(new QuestLogEntry(-1, "quest.chapter." + NumberText.Ungrouped(chapter)));
            }

            _entries.Add(new QuestLogEntry(i, "quest." + quest.Id + ".title"));
        }
    }
}
