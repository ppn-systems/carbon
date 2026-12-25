// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>The row of a mod picker the keys act on: its column, its pack and where the pack comes from, so it
/// stays with a pack that moves. A server's pack and a local one can share an id.</summary>
internal sealed class ModPackCursor(ModPackList packs)
{
    private const int Columns = 2;

    private string? _id;
    private ModPackEmblemKind _kind;

    /// <summary>Gets the column the cursor is in.</summary>
    public ModPackColumn Column { get; private set; }

    /// <summary>Gets whether the cursor is on <paramref name="row"/>.</summary>
    public bool IsOn(ModPackRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return this.Column == (row.IsChosen ? ModPackColumn.Chosen : ModPackColumn.Available) &&
            this.IsSame(row);
    }

    /// <summary>Takes the cursor off both columns.</summary>
    public void Clear() => this.Column = ModPackColumn.None;

    /// <summary>Puts the cursor on <paramref name="row"/>.</summary>
    public void Put(ModPackRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        this.Column = row.IsChosen ? ModPackColumn.Chosen : ModPackColumn.Available;
        _id = row.Id;
        _kind = row.Kind;
    }

    /// <summary>
    /// Returns the stop Tab goes to from <paramref name="current"/> (-1 for none) in a ring of <paramref name="before"/>
    /// stops, the two columns and <paramref name="after"/> stops, passing over an empty column.
    /// </summary>
    public int Tab(int current, bool reverse, int before, int after)
    {
        int count = before + Columns + after;
        int stop = current < 0 && reverse ? 0 : current;
        do
        {
            stop = (stop + (reverse ? count - 1 : 1)) % count;
        }
        while ((stop == before && packs.Available.Count == 0) || (stop == before + 1 && packs.Chosen.Count == 0));

        if (stop == before)
        {
            this.Enter(ModPackColumn.Available);
        }
        else if (stop == before + 1)
        {
            this.Enter(ModPackColumn.Chosen);
        }
        else
        {
            this.Clear();
        }

        return stop;
    }

    /// <summary>Moves to <paramref name="column"/>, on its first showing row, unless it is empty or already there.</summary>
    public void Enter(ModPackColumn column)
    {
        IReadOnlyList<ModPackRow> rows = this.RowsOf(column);
        if (column != this.Column && rows.Count > 0)
        {
            this.Put(rows[this.RangeOf(column).First]);
        }
    }

    /// <summary>Moves up or down its column, going round at the ends, and scrolls to the row.</summary>
    public void Move(int step)
    {
        IReadOnlyList<ModPackRow> rows = this.RowsOf(this.Column);
        if (rows.Count == 0)
        {
            return;
        }

        int index = this.IndexIn(rows);
        index = index < 0 ? 0 : (index + step + rows.Count) % rows.Count;
        this.Put(rows[index]);
        _ = this.RangeOf(this.Column).Reveal(index);
    }

    /// <summary>
    /// Takes the four arrows: Left and Right change column, Up and Down move in it. Returns whether Left or Right left
    /// the cursor in a column.
    /// </summary>
    public bool Arrows(in KeyboardSnapshot keyboard)
    {
        bool entered = false;
        if (keyboard.IsKeyPressed(Key.Left) || keyboard.IsKeyPressed(Key.Right))
        {
            this.Enter(keyboard.IsKeyPressed(Key.Left) ? ModPackColumn.Available : ModPackColumn.Chosen);
            entered = this.Column != ModPackColumn.None;
        }

        if (keyboard.IsKeyPressed(Key.Up) || keyboard.IsKeyPressed(Key.Down))
        {
            this.Move(keyboard.IsKeyPressed(Key.Down) ? 1 : -1);
        }

        return entered;
    }

    /// <summary>Moves the pack under the cursor to the other column and goes with it; a locked pack stays.</summary>
    public bool Activate()
    {
        IReadOnlyList<ModPackRow> rows = this.RowsOf(this.Column);
        int index = this.IndexIn(rows);
        if (index < 0 || rows[index].IsLocked)
        {
            return false;
        }

        string id = rows[index].Id;
        if (!(this.Column == ModPackColumn.Available ? packs.Enable(id) : packs.Disable(id)))
        {
            return false;
        }

        this.Column = this.Column == ModPackColumn.Available ? ModPackColumn.Chosen : ModPackColumn.Available;
        IReadOnlyList<ModPackRow> moved = this.RowsOf(this.Column);
        _ = this.RangeOf(this.Column).Reveal(Math.Max(0, this.IndexIn(moved)));
        return true;
    }

    private int IndexIn(IReadOnlyList<ModPackRow> rows)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (this.IsSame(rows[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private bool IsSame(ModPackRow row) => row.Kind == _kind && string.Equals(row.Id, _id, StringComparison.Ordinal);

    private IReadOnlyList<ModPackRow> RowsOf(ModPackColumn column) => column switch
    {
        ModPackColumn.Available => packs.Available,
        ModPackColumn.Chosen => packs.Chosen,
        ModPackColumn.None or _ => [],
    };

    private ScrollRange RangeOf(ModPackColumn column) => column == ModPackColumn.Chosen ? packs.ChosenRows : packs.AvailableRows;
}
