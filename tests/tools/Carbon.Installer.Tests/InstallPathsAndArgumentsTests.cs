// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Installer.Catalog;
using Carbon.Installer.Localization;
using Carbon.Installer.Platform;
using Carbon.Installer.Ui;
using Xunit;

namespace Carbon.Installer.Tests;

public sealed class InstallPathsAndArgumentsTests
{
    [Fact]
    public void InstallPaths_UsesSingleCanonicalInstallDirectory()
    {
        string canonicalDir = InstallPaths.InstallDirectory();
        Assert.EndsWith(Path.Combine("Programs", "Carbon"), canonicalDir, StringComparison.Ordinal);

        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PPNSystems.carbon", InstallPaths.UninstallRegistryKeyPath());
        Assert.Equal(@"Local\PPNSystems.Installer.carbon", InstallPaths.MutexName());
        Assert.EndsWith(".extract", InstallPaths.ExtractDirectory(canonicalDir), StringComparison.Ordinal);
        Assert.EndsWith("mods", InstallPaths.ModsDirectory(canonicalDir), StringComparison.Ordinal);
        Assert.EndsWith("Uninstall Carbon.lnk", InstallPaths.StartMenuUninstallShortcutPath(), StringComparison.Ordinal);
    }

    [Fact]
    public void InstallPaths_ValidateTargetDirectory_RejectsDriveRootAndPlayerDataOverlap()
    {
        string playerData = Path.Combine(Path.GetTempPath(), "CarbonPlayerData");
        string safeTarget = Path.Combine(Path.GetTempPath(), "CarbonInstall");
        string validated = InstallPaths.ValidateTargetDirectory(safeTarget, playerData);
        Assert.EndsWith("CarbonInstall", validated, StringComparison.Ordinal);

        string? driveRoot = Path.GetPathRoot(Path.GetTempPath());
        _ = Assert.Throws<InvalidOperationException>(() => InstallPaths.ValidateTargetDirectory(driveRoot, playerData));
        _ = Assert.Throws<InvalidOperationException>(() => InstallPaths.ValidateTargetDirectory(playerData, playerData));
        _ = Assert.Throws<InvalidOperationException>(() =>
            InstallPaths.ValidateTargetDirectory(Path.Combine(playerData, "worlds"), playerData));
    }

    [Fact]
    public void CommandArguments_Parse_SupportsMsiStagedAndUninstallFlags()
    {
        string canonical = InstallPaths.InstallDirectory();

        CommandArguments install = CommandArguments.Parse(
            ["--install", "--from-msi", "--silent", "--no-launch", "--version", "1.2.3", "--github-token", "tok_test"],
            canonical);
        Assert.Equal(CommandMode.Install, install.Mode);
        Assert.True(install.FromMsi);
        Assert.True(install.Silent);
        Assert.False(install.LaunchAfter);
        Assert.Equal(canonical, install.InstallDir);
        Assert.Equal("1.2.3", install.TargetVersion);
        Assert.Equal("tok_test", install.GitHubToken);

        CommandArguments staged = CommandArguments.Parse(
            ["--apply-staged", "--staged-zip", @"C:\tmp\u.zip", "--wait-pid", "4321", "--version", "2.0.0"],
            canonical);
        Assert.Equal(CommandMode.ApplyStaged, staged.Mode);
        Assert.Equal(@"C:\tmp\u.zip", staged.StagedZipPath);
        Assert.Equal(4321, staged.WaitPid);

        CommandArguments autoUninstall = CommandArguments.Parse([], canonical, executableName: "Uninstall.exe");
        Assert.Equal(CommandMode.Uninstall, autoUninstall.Mode);
        Assert.False(autoUninstall.LaunchAfter);
        Assert.False(autoUninstall.PurgeMods);
        Assert.False(autoUninstall.PurgePlayerData);

        CommandArguments purgeUninstall = CommandArguments.Parse(
            ["--uninstall", "--confirmed", "--purge-mods", "--purge-user-data", "1", "--lang", "en"],
            canonical);
        Assert.True(purgeUninstall.Confirmed);
        Assert.True(purgeUninstall.PurgeMods);
        Assert.True(purgeUninstall.PurgePlayerData);
        Assert.Equal(UiLanguage.English, purgeUninstall.Language);
    }

    [Fact]
    public void SystemThemeAndColorRef_AdaptLightAndDarkModes()
    {
        SystemTheme light = SystemTheme.Light(0x00D47800u);
        Assert.False(light.IsDark);
        Assert.Equal(0x00F3F3F3u, light.Surface);
        Assert.Equal(0x00FFFFFFu, light.Card);
        Assert.Equal(0x001A1A1Au, light.Ink);
        Assert.Equal(0x00D47800u, light.Accent);

        SystemTheme dark = SystemTheme.Dark(0x00D47800u);
        Assert.True(dark.IsDark);
        Assert.Equal(0x00202020u, dark.Surface);
        Assert.Equal(0x002B2B2Bu, dark.Card);
        Assert.Equal(0x00FFFFFFu, dark.Ink);
        Assert.Equal(0x00D47800u, dark.Accent);

        Assert.Equal(0x00FFCE60u, SystemTheme.NormalizeAccent(0x00050505u, isDark: true));
        Assert.Equal(0x00D47800u, SystemTheme.NormalizeAccent(0x00FAFAFAu, isDark: false));
        Assert.Equal(0x0041A4D9u, ColorRef.FromHex("#D9A441", fallback: 0));
        Assert.True(LocalizedText.IsVietnameseLocale(0x042A));
        Assert.False(LocalizedText.IsVietnameseLocale(0x0409));
        Assert.True(SemanticVersion.TryParse("v1.2.3", out SemanticVersion v1));
        Assert.True(SemanticVersion.TryParse("v1.2.4-beta", out SemanticVersion v2));
        Assert.True(v1 < v2);
    }

    [Fact]
    public void TempUninstallRelauncher_AndFromTempArguments_BehaveSafely()
    {
        string root = Path.Combine(Path.GetTempPath(), "carbon-temp-relaunch-" + Guid.NewGuid().ToString("N"));
        string installDir = Path.Combine(root, "Programs", "Carbon");
        string playerDataDir = Path.Combine(root, "LocalAppData", "Carbon");
        string tempDir = Path.Combine(root, "Temp");
        _ = Directory.CreateDirectory(installDir);

        try
        {
            string installedUninstaller = Path.Combine(installDir, ProductIdentity.UninstallerExeName);
            File.WriteAllText(installedUninstaller, "stub-binary");

            CommandArguments interactiveUninstall = CommandArguments.Parse(
                ["--lang", "en", "--purge-mods", "1"],
                installDir,
                executableName: "Uninstall.exe");
            Assert.False(interactiveUninstall.FromTemp);

            Assert.True(TempUninstallRelauncher.ShouldRelaunchFromTemp(
                interactiveUninstall,
                installedUninstaller,
                playerDataDir,
                tempDir));

            Assert.True(TempUninstallRelauncher.ShouldRelaunchFromTemp(
                interactiveUninstall,
                Path.Combine(playerDataDir, "Uninstall.exe"),
                playerDataDir,
                tempDir));

            CommandArguments alreadyFromTemp = CommandArguments.Parse(
                ["--uninstall", "--from-temp", "--confirmed", "--purge-user-data", "1", "--lang", "vi"],
                installDir);
            Assert.True(alreadyFromTemp.FromTemp);
            Assert.False(TempUninstallRelauncher.ShouldRelaunchFromTemp(
                alreadyFromTemp,
                installedUninstaller,
                playerDataDir,
                tempDir));

            CommandArguments silentUninstall = interactiveUninstall with { Silent = true };
            Assert.False(TempUninstallRelauncher.ShouldRelaunchFromTemp(
                silentUninstall,
                installedUninstaller,
                playerDataDir,
                tempDir));

            CommandArguments installMode = CommandArguments.Parse(["--install"], installDir);
            Assert.False(TempUninstallRelauncher.ShouldRelaunchFromTemp(
                installMode,
                installedUninstaller,
                playerDataDir,
                tempDir));

            string tempExe = Path.Combine(tempDir, "Carbon-Uninstall-test.exe");
            Assert.False(TempUninstallRelauncher.ShouldRelaunchFromTemp(
                interactiveUninstall,
                tempExe,
                playerDataDir,
                tempDir));

            string[] relaunchArgs = interactiveUninstall.ToTempRelaunchArguments(9876, installDir);
            CommandArguments roundTripped = CommandArguments.Parse(relaunchArgs, installDir);
            Assert.Equal(CommandMode.Uninstall, roundTripped.Mode);
            Assert.True(roundTripped.FromTemp);
            Assert.Equal(9876, roundTripped.WaitPid);
            Assert.Equal(installDir, roundTripped.InstallDir);
            Assert.Equal(UiLanguage.English, roundTripped.Language);
            Assert.True(roundTripped.PurgeMods);
            Assert.False(roundTripped.PurgePlayerData);

            string stagedClone = TempUninstallRelauncher.StageCloneBinary(installedUninstaller, tempDir);
            Assert.True(File.Exists(stagedClone));
            Assert.True(InstallPaths.IsPathInsideDirectory(stagedClone, tempDir));
            Assert.Equal("stub-binary", File.ReadAllText(stagedClone));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void WindowsUninstallStore_TryNormalizeProductCode_ValidatesBracedGuids()
    {
        Assert.True(WindowsUninstallStore.TryNormalizeProductCode(
            " {7efe8501-f2f3-c949-a6b0-646c5b226fd6} ",
            out string normalized));
        Assert.Equal("{7EFE8501-F2F3-C949-A6B0-646C5B226FD6}", normalized);

        Assert.False(WindowsUninstallStore.TryNormalizeProductCode(null, out _));
        Assert.False(WindowsUninstallStore.TryNormalizeProductCode(string.Empty, out _));
        Assert.False(WindowsUninstallStore.TryNormalizeProductCode("{00000000-0000-0000-0000-000000000000}", out _));
        Assert.False(WindowsUninstallStore.TryNormalizeProductCode("7EFE8501-F2F3-C949-A6B0-646C5B226FD6", out _));
        Assert.False(WindowsUninstallStore.TryNormalizeProductCode("{7EFE8501-F2F3-C949-A6B0-646C5B226FD6} & calc.exe", out _));
    }
}
