// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Runs one rule over documents and says where each fault stands.</summary>
internal static class ReferenceRuleExtensions
{
    public static IEnumerable<string> Faults(this IReferenceRule rule, IEnumerable<LivingDocument> documents)
    {
        foreach (LivingDocument document in documents)
        {
            foreach (Reference reference in rule.References(document))
            {
                if (rule.Fault(document, reference) is { } fault)
                {
                    yield return $"{document.Path}:{reference.Line}: {fault}";
                }
            }
        }
    }
}
