// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Architecture.Tests.Documents;

/// <summary>One line of a text with its number, counted from 1.</summary>
internal readonly record struct TextLine(int Line, string Text);
