// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Architecture.Tests.Documents;

/// <summary>The tree and its documents, read once for all facts.</summary>
public sealed class LivingDocumentFixture
{
    internal DocumentRules Rules { get; } = new(TrackedTree.OfRepository());
}
