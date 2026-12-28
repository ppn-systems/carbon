// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer.Deployment;

/// <summary>Progress update emitted by <see cref="InstallerWorkflow"/>.</summary>
public readonly record struct DeploymentProgress(
    DeploymentStage Stage,
    string Status,
    double Fraction,
    string Detail = "");
