// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>What the card of one item says: its head, the groups that are not empty and what a click does.</summary>
internal sealed class ItemCardContent
{
    private readonly List<ItemCardRow> _rows = new(24);
    private readonly List<(string Key, string Label)> _actions = new(3);
    private bool _ruleWaits;

    public string Name { get; private set; } = string.Empty;

    public ColorRgba NameColor { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public uint ItemId { get; private set; }

    public byte Level { get; private set; }

    public EnchantGlow Glow { get; private set; }

    /// <summary>Gets the colour of the bar and of the icon's well.</summary>
    public ColorRgba Accent { get; private set; }

    public IReadOnlyList<ItemCardRow> Rows => _rows;

    public IReadOnlyList<(string Key, string Label)> Actions => _actions;

    /// <summary>Gets whether a stat row carries a difference, so the card keeps a column for it.</summary>
    public bool Compares { get; private set; }

    /// <summary>Gets a number that changes whenever the card was filled again.</summary>
    public int Version { get; private set; }

    public bool IsEmpty => this.Name.Length == 0;

    public void Clear()
    {
        _rows.Clear();
        _actions.Clear();
        _ruleWaits = false;
        this.Name = string.Empty;
        this.Kind = string.Empty;
        this.ItemId = 0;
        this.Compares = false;
        this.Version++;
    }

    public void SetHead(string name, ColorRgba nameColor, string kind, uint itemId, byte level, EnchantGlow glow, ColorRgba accent)
    {
        this.Name = name;
        this.NameColor = nameColor;
        this.Kind = kind;
        this.ItemId = itemId;
        this.Level = level;
        this.Glow = glow;
        this.Accent = accent;
    }

    /// <summary>Appends the card as plain wrapped lines, for a page that shows it as part of itself.</summary>
    public void CopyLines(List<UiTextLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        lines.Clear();
        if (this.IsEmpty)
        {
            return;
        }

        lines.Add(new UiTextLine(this.Name, this.NameColor));
        lines.Add(new UiTextLine(this.Kind, UiPalette.TextMuted));
        foreach (ItemCardRow row in _rows)
        {
            if (row.Kind == ItemCardRowKind.Stat)
            {
                string delta = row.Sign == 0 ? string.Empty : (row.Sign > 0 ? "  (+" : "  (-") + row.Delta + ")";
                lines.Add(new UiTextLine(row.Text + "  " + row.Value + delta, row.Color, GameFontRole.Numeric));
            }
            else if (row.Kind != ItemCardRowKind.Rule)
            {
                lines.Add(new UiTextLine(row.Text, row.Color));
            }
        }
    }

    /// <summary>Opens a group: its hairline is added with its first row, so an empty group leaves nothing.</summary>
    public void Group() => _ruleWaits = true;

    public void Note(string text, ColorRgba color) => this.Add(new ItemCardRow(ItemCardRowKind.Note, text, color));

    /// <summary>Puts a note above the rows added since the card held <paramref name="from"/> of them, under their hairline.</summary>
    public void NoteAbove(int from, string text, ColorRgba color)
    {
        if (from >= _rows.Count)
        {
            this.Note(text, color);
            return;
        }

        _rows.Insert(_rows[from].Kind == ItemCardRowKind.Rule ? from + 1 : from, new ItemCardRow(ItemCardRowKind.Note, text, color));
    }

    public void Text(string text, ColorRgba color) => this.Add(new ItemCardRow(ItemCardRowKind.Text, text, color));

    public void Stat(string label, string value, ColorRgba color, string delta = "", int sign = 0, bool better = false)
    {
        this.Compares |= sign != 0;
        this.Add(new ItemCardRow(ItemCardRowKind.Stat, label, color, value, delta, sign, better));
    }

    public void Action(string key, string label)
    {
        if (_actions.Count < 3)
        {
            _actions.Add((key, label));
        }
    }

    private void Add(in ItemCardRow row)
    {
        if (_ruleWaits)
        {
            _rows.Add(new ItemCardRow(ItemCardRowKind.Rule, string.Empty, default));
            _ruleWaits = false;
        }

        _rows.Add(row);
    }
}
