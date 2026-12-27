// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ArtStudio.Validation;

/// <summary>A single validation finding reported by <see cref="QualityAuditor"/>.</summary>
internal readonly record struct AuditFinding(AuditSeverity Severity, string Rule, string Message);
