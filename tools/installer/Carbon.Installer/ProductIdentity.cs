// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer;

/// <summary>Compile-time constants identifying the Carbon product and release endpoints.</summary>
public static class ProductIdentity
{
    /// <summary>Normalized product slug.</summary>
    public const string Slug = "carbon";

    /// <summary>Human-readable product display name.</summary>
    public const string DisplayName = "Carbon";

    /// <summary>Publisher name written to Windows Uninstall metadata.</summary>
    public const string Publisher = "PPN Systems";

    /// <summary>Primary game client executable name.</summary>
    public const string ClientExeName = "Carbon.exe";

    /// <summary>Local singleplayer server executable relative path.</summary>
    public const string LocalHostRelativePath = @"host\Carbon.Host.exe";

    /// <summary>Standalone installer executable filename.</summary>
    public const string InstallerExeName = "Installer.exe";

    /// <summary>Standalone uninstaller executable filename.</summary>
    public const string UninstallerExeName = "Uninstall.exe";

    /// <summary>Windows AppUserModelID applied to Start Menu shortcuts.</summary>
    public const string AppUserModelId = "com.ppnsys.carbon";

    /// <summary>GitHub repository URL hosting official releases.</summary>
    public const string RepositoryUrl = "https://github.com/ppn-systems/carbon";

    /// <summary>Base HTTPS URL for optional signed stable-channel manifests.</summary>
    public const string StableChannelBaseUrl = "https://github.com/ppn-systems/carbon/releases/download/channel-stable";

    /// <summary>Optional base64-encoded SubjectPublicKeyInfo ECDSA P-256 public key for manifest verification.</summary>
    public const string PublicKeySpkiBase64 = "";

    /// <summary>Legal and licensing contact email.</summary>
    public const string ContactEmail = "ppn.system@gmail.com";

    /// <summary>Deterministic WiX v5 UpgradeCode GUID for the per-user Carbon bootstrapper MSI.</summary>
    public const string BootstrapperMsiUpgradeCode = "{7EFE8501-F2F3-C949-A6B0-646C5B226FD6}";

    /// <summary>Per-user (<c>HKCU</c>) registry subkey recording bootstrapper MSI metadata.</summary>
    public const string BootstrapperRegistryKeyPath = @"Software\PPNSystems\carbon\Bootstrapper";
}
