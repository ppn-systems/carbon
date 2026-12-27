// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Architecture.Tests.Documents;

/// <summary>A link or picture of a document, as written.</summary>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Target">The target, with its anchor.</param>
internal readonly record struct DocumentLink(int Line, string Target);
