// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Text between backticks, outside every fenced block.</summary>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Text">The text without its backticks.</param>
internal readonly record struct CodeSpan(int Line, string Text);
