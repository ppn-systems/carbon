// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>One kind of reference: where a document names it and what is wrong with a name.</summary>
internal interface IReferenceRule
{
    /// <summary>The references of this kind in <paramref name="document"/>.</summary>
    IEnumerable<Reference> References(LivingDocument document);

    /// <summary>What is wrong and what to write instead, or <see langword="null"/> when the reference holds.</summary>
    string? Fault(LivingDocument document, Reference reference);
}
