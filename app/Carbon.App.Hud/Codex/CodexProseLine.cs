// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Codex;

/// <summary>One line of a <see cref="CodexProse"/>: a part of a text, set in by its indent, with a label on the left or none.</summary>
internal readonly record struct CodexProseLine(string Text, int Start, int Length, float Indent, string? Label);
