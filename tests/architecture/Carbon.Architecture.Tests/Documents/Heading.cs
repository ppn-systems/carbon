// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A heading of a document.</summary>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Level">The number of <c>#</c> signs.</param>
/// <param name="Anchor">The anchor a link names it by.</param>
internal readonly record struct Heading(int Line, int Level, string Anchor);
