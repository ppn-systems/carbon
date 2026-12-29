// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace Carbon.Installer.Platform;

/// <summary>Registers and removes the per-user (<c>HKCU</c>) Windows Installed Apps entry for Carbon.</summary>
public sealed partial class WindowsUninstallStore : IUninstallStore
{
    /// <inheritdoc />
    public void Register(
        string slug,
        string displayName,
        string publisherName,
        string version,
        string installDir,
        string clientExePath,
        string uninstallExePath,
        string repositoryUrl,
        DateTimeOffset installedAtUtc)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string keyPath = InstallPaths.UninstallRegistryKeyPath(slug);
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
        key.SetValue("DisplayName", displayName, RegistryValueKind.String);
        key.SetValue("DisplayVersion", version, RegistryValueKind.String);
        key.SetValue("Publisher", publisherName, RegistryValueKind.String);
        key.SetValue("DisplayIcon", clientExePath, RegistryValueKind.String);
        key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
        key.SetValue("InstallDate", installedAtUtc.ToString("yyyyMMdd", CultureInfo.InvariantCulture), RegistryValueKind.String);
        if (!string.IsNullOrWhiteSpace(repositoryUrl))
        {
            key.SetValue("URLInfoAbout", repositoryUrl, RegistryValueKind.String);
        }

        key.SetValue("UninstallString", $"\"{uninstallExePath}\" --uninstall --install-dir \"{installDir}\"", RegistryValueKind.String);
        key.SetValue("QuietUninstallString", $"\"{uninstallExePath}\" --uninstall --silent --install-dir \"{installDir}\"", RegistryValueKind.String);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", EstimateDirectoryKilobytes(installDir), RegistryValueKind.DWord);
    }

    /// <inheritdoc />
    public void Remove(string slug)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string keyPath = InstallPaths.UninstallRegistryKeyPath(slug);
        Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);

        if (string.Equals(slug, ProductIdentity.Slug, StringComparison.OrdinalIgnoreCase))
        {
            UninstallBootstrapperMsi();
        }
    }

    internal static bool TryNormalizeProductCode(string? candidate, out string normalized)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            normalized = string.Empty;
            return false;
        }

        if (Guid.TryParseExact(candidate.Trim(), "B", out Guid parsed) && parsed != Guid.Empty)
        {
            normalized = parsed.ToString("B").ToUpperInvariant();
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void UninstallBootstrapperMsi()
    {
        HashSet<string> productCodes = new(StringComparer.OrdinalIgnoreCase);

        try
        {
            using RegistryKey? bootstrapKey = Registry.CurrentUser.OpenSubKey(ProductIdentity.BootstrapperRegistryKeyPath, writable: false);
            if (bootstrapKey?.GetValue("ProductCode") is string regCode
                && TryNormalizeProductCode(regCode, out string normalizedRegCode))
            {
                _ = productCodes.Add(normalizedRegCode);
            }
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
        }

        try
        {
            char* buffer = stackalloc char[39];
            for (uint index = 0; index < 16; index++)
            {
                uint status = MsiEnumRelatedProductsW(ProductIdentity.BootstrapperMsiUpgradeCode, 0, index, (nint)buffer);
                if (status != 0)
                {
                    break;
                }

                string rawCode = new(buffer);
                if (TryNormalizeProductCode(rawCode, out string normalizedEnumCode))
                {
                    _ = productCodes.Add(normalizedEnumCode);
                }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }

        if (productCodes.Count > 0)
        {
            string msiExecPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe");
            foreach (string productCode in productCodes)
            {
                try
                {
                    ProcessStartInfo startInfo = new()
                    {
                        FileName = msiExecPath,
                        WorkingDirectory = Path.GetTempPath(),
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden,
                    };
                    startInfo.ArgumentList.Add("/x");
                    startInfo.ArgumentList.Add(productCode);
                    startInfo.ArgumentList.Add("/qn");
                    startInfo.ArgumentList.Add("/norestart");

                    using Process? process = Process.Start(startInfo);
                    _ = process?.WaitForExit(20_000);
                }
                catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
                {
                }
            }
        }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(ProductIdentity.BootstrapperRegistryKeyPath, throwOnMissingSubKey: false);
            PruneEmptyRegistrySubKey($@"Software\PPNSystems\{ProductIdentity.Slug}");
            PruneEmptyRegistrySubKey(@"Software\PPNSystems");
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
        }
    }

    [SupportedOSPlatform("windows")]
    private static void PruneEmptyRegistrySubKey(string subKeyPath)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(subKeyPath, writable: false);
        if (key is null || key.SubKeyCount != 0 || key.ValueCount != 0)
        {
            return;
        }

        Registry.CurrentUser.DeleteSubKey(subKeyPath, throwOnMissingSubKey: false);
    }

    [LibraryImport("msi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint MsiEnumRelatedProductsW(
        string lpUpgradeCode,
        uint dwReserved,
        uint iProductIndex,
        nint lpProductBuf);

    /// <inheritdoc />
    public string? FindInstallLocation(string slug)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        string keyPath = InstallPaths.UninstallRegistryKeyPath(slug);
        using RegistryKey? hkcuKey = Registry.CurrentUser.OpenSubKey(keyPath, writable: false);
        if (hkcuKey?.GetValue("InstallLocation") is string userDir && !string.IsNullOrWhiteSpace(userDir))
        {
            return userDir;
        }

        return null;
    }

    private static int EstimateDirectoryKilobytes(string installDir)
    {
        if (!Directory.Exists(installDir))
        {
            return 0;
        }

        long totalBytes = 0;
        foreach (string file in Directory.EnumerateFiles(installDir, "*", SearchOption.AllDirectories))
        {
            try
            {
                totalBytes += new FileInfo(file).Length;
            }
            catch (IOException)
            {
            }
        }

        return (int)Math.Clamp(totalBytes / 1024L, 0L, int.MaxValue);
    }
}
