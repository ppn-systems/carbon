// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Codex;

/// <summary>
/// One line of a <see cref="CodexProse"/>: a part of a text, set in by its indent, with a label on the left or none. A line
/// that names an item or a monster opens its page.
/// </summary>
internal readonly record struct CodexProseLine(
    string Text, int Start, int Length, float Indent, string? Label, ushort Item = 0, ushort Monster = 0)
{
    public bool IsLink => this.Item != 0 || this.Monster != 0;
}
