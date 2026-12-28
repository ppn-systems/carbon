// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Carbon.Installer.Platform;

/// <summary>Creates and removes per-user Start Menu and Desktop shortcuts using Native AOT COM vtables.</summary>
public sealed partial class WindowsShortcutStore : IShortcutStore
{
    private static readonly Guid s_clsidShellLink = new("00021401-0000-0000-C000-000000000046");
    private static readonly Guid s_iidShellLinkW = new("000214F9-0000-0000-C000-000000000046");
    private static readonly Guid s_iidPersistFile = new("0000010b-0000-0000-C000-000000000046");
    private static readonly Guid s_iidPropertyStore = new("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
    private static readonly Guid s_pkeyAppUserModelIdFmtId = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
    private const uint PkeyAppUserModelIdPid = 5;
    private const ushort VtLpWstr = 31;
    private const uint ClsctxInprocServer = 1;

    /// <inheritdoc />
    public void CreateShortcuts(
        string displayName,
        string clientExePath,
        string uninstallExePath,
        string installDir,
        string? appUserModelId,
        bool createStartMenu,
        bool createDesktop)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        if (createStartMenu)
        {
            string startMenuLink = InstallPaths.StartMenuShortcutPath(displayName);
            string? startMenuDir = Path.GetDirectoryName(startMenuLink);
            if (!string.IsNullOrEmpty(startMenuDir))
            {
                _ = Directory.CreateDirectory(startMenuDir);
            }

            TryCreateShortcut(startMenuLink, clientExePath, string.Empty, installDir, displayName, appUserModelId);

            if (File.Exists(uninstallExePath))
            {
                string uninstallLink = InstallPaths.StartMenuUninstallShortcutPath(displayName);
                string appWizPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "appwiz.cpl");
                string uninstallIcon = File.Exists(appWizPath) ? appWizPath : uninstallExePath;
                TryCreateShortcut(
                    uninstallLink,
                    uninstallExePath,
                    $"--uninstall --install-dir \"{installDir}\"",
                    installDir,
                    $"Uninstall {displayName}",
                    appUserModelId: null,
                    iconLocation: uninstallIcon);
            }
        }

        if (createDesktop)
        {
            TryCreateShortcut(
                InstallPaths.DesktopShortcutPath(displayName),
                clientExePath,
                string.Empty,
                installDir,
                displayName,
                appUserModelId: null);
        }
    }

    /// <inheritdoc />
    public void RemoveShortcuts(string displayName)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        TryDeleteFile(InstallPaths.DesktopShortcutPath(displayName));

        string startMenuLink = InstallPaths.StartMenuShortcutPath(displayName);
        string uninstallLink = InstallPaths.StartMenuUninstallShortcutPath(displayName);
        TryDeleteFile(startMenuLink);
        TryDeleteFile(uninstallLink);
        string? startMenuDir = Path.GetDirectoryName(startMenuLink);
        if (!string.IsNullOrEmpty(startMenuDir) && Directory.Exists(startMenuDir))
        {
            try
            {
                if (Directory.GetFileSystemEntries(startMenuDir).Length == 0)
                {
                    Directory.Delete(startMenuDir, recursive: false);
                }
            }
            catch (IOException)
            {
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void TryCreateShortcut(
        string shortcutPath,
        string targetExePath,
        string arguments,
        string workingDir,
        string description,
        string? appUserModelId,
        string? iconLocation = null)
    {
        void*** shellLink = null;
        void*** propertyStore = null;
        void*** persistFile = null;
        try
        {
            Guid clsid = s_clsidShellLink;
            Guid iidShellLink = s_iidShellLinkW;
            int hr = CoCreateInstance(in clsid, 0, ClsctxInprocServer, in iidShellLink, out nint unkPtr);
            if (hr != 0 || unkPtr == 0)
            {
                return;
            }

            shellLink = (void***)unkPtr;

            string effectiveIcon = string.IsNullOrWhiteSpace(iconLocation) ? targetExePath : iconLocation;
            fixed (char* pTarget = targetExePath)
            fixed (char* pArgs = arguments)
            fixed (char* pWorkDir = workingDir)
            fixed (char* pDesc = description)
            fixed (char* pIcon = effectiveIcon)
            {
                delegate* unmanaged[Stdcall]<void*, char*, int> setPath =
                    (delegate* unmanaged[Stdcall]<void*, char*, int>)(*shellLink)[20];
                _ = setPath(shellLink, pTarget);

                if (!string.IsNullOrEmpty(arguments))
                {
                    delegate* unmanaged[Stdcall]<void*, char*, int> setArgs =
                        (delegate* unmanaged[Stdcall]<void*, char*, int>)(*shellLink)[11];
                    _ = setArgs(shellLink, pArgs);
                }

                delegate* unmanaged[Stdcall]<void*, char*, int> setWorkDir =
                    (delegate* unmanaged[Stdcall]<void*, char*, int>)(*shellLink)[9];
                _ = setWorkDir(shellLink, pWorkDir);

                delegate* unmanaged[Stdcall]<void*, char*, int> setDesc =
                    (delegate* unmanaged[Stdcall]<void*, char*, int>)(*shellLink)[7];
                _ = setDesc(shellLink, pDesc);

                delegate* unmanaged[Stdcall]<void*, char*, int, int> setIcon =
                    (delegate* unmanaged[Stdcall]<void*, char*, int, int>)(*shellLink)[17];
                _ = setIcon(shellLink, pIcon, 0);
            }

            delegate* unmanaged[Stdcall]<void*, Guid*, void**, int> queryInterface =
                (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)(*shellLink)[0];

            if (!string.IsNullOrWhiteSpace(appUserModelId))
            {
                Guid iidPropStore = s_iidPropertyStore;
                void* propRaw = null;
                if (queryInterface(shellLink, &iidPropStore, &propRaw) == 0 && propRaw != null)
                {
                    propertyStore = (void***)propRaw;
                    PROPERTYKEY pkey = new()
                    {
                        fmtid = s_pkeyAppUserModelIdFmtId,
                        pid = PkeyAppUserModelIdPid,
                    };

                    fixed (char* pAppId = appUserModelId)
                    {
                        PROPVARIANT propVar = new()
                        {
                            vt = VtLpWstr,
                            ptrVal = (nint)pAppId,
                        };

                        delegate* unmanaged[Stdcall]<void*, PROPERTYKEY*, PROPVARIANT*, int> setValue =
                            (delegate* unmanaged[Stdcall]<void*, PROPERTYKEY*, PROPVARIANT*, int>)(*propertyStore)[6];
                        if (setValue(propertyStore, &pkey, &propVar) == 0)
                        {
                            delegate* unmanaged[Stdcall]<void*, int> commit =
                                (delegate* unmanaged[Stdcall]<void*, int>)(*propertyStore)[7];
                            _ = commit(propertyStore);
                        }
                    }
                }
            }

            Guid iidPersist = s_iidPersistFile;
            void* persistRaw = null;
            if (queryInterface(shellLink, &iidPersist, &persistRaw) == 0 && persistRaw != null)
            {
                persistFile = (void***)persistRaw;
                fixed (char* pShortcutPath = shortcutPath)
                {
                    delegate* unmanaged[Stdcall]<void*, char*, int, int> save =
                        (delegate* unmanaged[Stdcall]<void*, char*, int, int>)(*persistFile)[6];
                    _ = save(persistFile, pShortcutPath, 1);
                }
            }
        }
        finally
        {
            if (persistFile != null)
            {
                delegate* unmanaged[Stdcall]<void*, uint> releasePersist =
                    (delegate* unmanaged[Stdcall]<void*, uint>)(*persistFile)[2];
                _ = releasePersist(persistFile);
            }

            if (propertyStore != null)
            {
                delegate* unmanaged[Stdcall]<void*, uint> releaseStore =
                    (delegate* unmanaged[Stdcall]<void*, uint>)(*propertyStore)[2];
                _ = releaseStore(propertyStore);
            }

            if (shellLink != null)
            {
                delegate* unmanaged[Stdcall]<void*, uint> releaseShell =
                    (delegate* unmanaged[Stdcall]<void*, uint>)(*shellLink)[2];
                _ = releaseShell(shellLink);
            }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPVARIANT
    {
        public ushort vt;
        public ushort wReserved1;
        public ushort wReserved2;
        public ushort wReserved3;
        public nint ptrVal;
        public nint ptrVal2;
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(
        in Guid rclsid,
        nint pUnkOuter,
        uint dwClsContext,
        in Guid riid,
        out nint ppv);
}
