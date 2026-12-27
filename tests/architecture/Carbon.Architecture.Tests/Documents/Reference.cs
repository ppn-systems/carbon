// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Something a document names that the repository must hold.</summary>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Name">The name as two documents of one subject would both write it.</param>
internal readonly record struct Reference(int Line, string Name);
