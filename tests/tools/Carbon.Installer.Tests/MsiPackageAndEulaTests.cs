// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Carbon.Testing;
using Xunit;

namespace Carbon.Installer.Tests;

public sealed class MsiPackageAndEulaTests
{
    [Fact]
    public void PackageWxs_InstallsToCanonicalProgramsCarbonAndLaunchesFromMsi()
    {
        string wxsPath = Path.Combine(RepositoryPaths.Root, "tools", "installer", "msi", "Package.wxs");
        Assert.True(File.Exists(wxsPath), $"Missing WiX definition at {wxsPath}");

        XDocument doc = XDocument.Load(wxsPath);
        XNamespace wixNs = "http://wixtoolset.org/schemas/v4/wxs";
        XNamespace uiNs = "http://wixtoolset.org/schemas/v4/wxs/ui";

        XElement? package = doc.Root?.Element(wixNs + "Package");
        Assert.NotNull(package);
        Assert.Equal("perUser", package.Attribute("Scope")?.Value);
        Assert.NotNull(package.Element(wixNs + "MajorUpgrade"));
        Assert.Contains(
            doc.Descendants(wixNs + "Property"),
            p => p.Attribute("Id")?.Value == "ARPSYSTEMCOMPONENT" && p.Attribute("Value")?.Value == "1");
        Assert.Contains(
            doc.Descendants(wixNs + "WixVariable"),
            v => v.Attribute("Id")?.Value == "WixUILicenseRtf");
        Assert.Contains(
            doc.Descendants(uiNs + "WixUI"),
            ui => ui.Attribute("Id")?.Value == "WixUI_InstallDir");

        XElement? programsDir = null;
        foreach (XElement dir in doc.Descendants(wixNs + "Directory"))
        {
            if (dir.Attribute("Id")?.Value == "ProgramsDir" && dir.Attribute("Name")?.Value == "Programs")
            {
                programsDir = dir;
                break;
            }
        }

        Assert.NotNull(programsDir);
        Assert.Contains(
            programsDir.Elements(wixNs + "Directory"),
            d => d.Attribute("Id")?.Value == "INSTALLFOLDER" && d.Attribute("Name")?.Value == "Carbon");

        Assert.Contains(
            doc.Descendants(wixNs + "CustomAction"),
            ca => ca.Attribute("Id")?.Value == "LaunchCarbonInstaller"
                && ca.Attribute("ExeCommand")?.Value == "--from-msi");

        Assert.Contains(
            doc.Descendants(wixNs + "RegistryValue"),
            rv => rv.Attribute("Key")?.Value == ProductIdentity.BootstrapperRegistryKeyPath
                && rv.Attribute("Name")?.Value == "ProductCode"
                && rv.Attribute("Value")?.Value == "[ProductCode]");

        byte[] seedBytes = Encoding.UTF8.GetBytes("ppn-systems.carbon.installer.msi");
        byte[] hash = SHA256.HashData(seedBytes);
        byte[] guidBytes = new byte[16];
        Array.Copy(hash, 0, guidBytes, 0, 16);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x40);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        string computedUpgradeCode = new Guid(guidBytes).ToString("B").ToUpperInvariant();
        Assert.Equal(ProductIdentity.BootstrapperMsiUpgradeCode, computedUpgradeCode);
    }

    [Fact]
    public void EulaRtfAndLegalTexts_UseTypesetRtfAndSingleCanonicalInstallPath()
    {
        string msiDir = Path.Combine(RepositoryPaths.Root, "tools", "installer", "msi");
        string rtfPath = Path.Combine(msiDir, "Eula.rtf");
        string viPath = Path.Combine(msiDir, "eula-and-privacy.vi.txt");
        string enPath = Path.Combine(msiDir, "eula-and-privacy.en.txt");

        Assert.True(File.Exists(rtfPath));
        Assert.True(File.Exists(viPath));
        Assert.True(File.Exists(enPath));

        string rtf = File.ReadAllText(rtfPath);
        Assert.StartsWith(@"{\rtf1\ansi", rtf, StringComparison.Ordinal);
        Assert.Contains(@"\colortbl", rtf, StringComparison.Ordinal);
        Assert.Contains(@"\f1\fnil\fcharset0 Consolas;", rtf, StringComparison.Ordinal);
        Assert.DoesNotContain("================", rtf, StringComparison.Ordinal);
        Assert.DoesNotContain("%ProgramFiles%", rtf, StringComparison.OrdinalIgnoreCase);

        foreach (string textPath in new[] { viPath, enPath })
        {
            string doc = File.ReadAllText(textPath);
            Assert.Contains(@"%LocalAppData%\Programs\Carbon", doc, StringComparison.Ordinal);
            Assert.DoesNotContain(@"%ProgramFiles%", doc, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("91/2025/QH15", doc, StringComparison.Ordinal);
            Assert.Contains("ppn.system@gmail.com", doc, StringComparison.Ordinal);
        }
    }
}
