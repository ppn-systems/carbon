// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Carbon.Economy.Rules;

/// <summary>One rule that is a number of a config document (ADR-202 D2): it changes the document before it is read.</summary>
internal interface IDocumentRule
{
    /// <summary>Gets the name of the document it changes.</summary>
    string Document { get; }

    /// <summary>Changes <paramref name="root"/>, the parsed document.</summary>
    /// <param name="root">The document.</param>
    /// <param name="documents">Every document, for a rule that must read another.</param>
    void Apply(JsonNode root, IReadOnlyDictionary<string, byte[]> documents);
}
