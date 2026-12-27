// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>What the rules read of one document.</summary>
/// <param name="Path">Repository path with forward slashes.</param>
/// <param name="Spans">Every code span outside fenced blocks.</param>
/// <param name="Links">Every link and picture outside code.</param>
/// <param name="Headings">Every heading outside fenced blocks.</param>
/// <param name="Prose">Every line outside fenced blocks, as written.</param>
/// <param name="Mermaid">Every line inside a <c>mermaid</c> block.</param>
internal sealed record LivingDocument(
    string Path,
    IReadOnlyList<CodeSpan> Spans,
    IReadOnlyList<DocumentLink> Links,
    IReadOnlyList<Heading> Headings,
    IReadOnlyList<TextLine> Prose,
    IReadOnlyList<TextLine> Mermaid)
{
    /// <summary>The folder of the document, empty at the root.</summary>
    public string Folder => this.Path.Contains('/', System.StringComparison.Ordinal) ? this.Path[..this.Path.LastIndexOf('/')] : string.Empty;
}
