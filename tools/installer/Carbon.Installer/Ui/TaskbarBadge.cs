// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Carbon.Installer.Ui;

/// <summary>Native AOT-safe COM vtable wrapper for <c>ITaskbarList3</c> progress indicators.</summary>
[SupportedOSPlatform("windows")]
internal sealed partial class TaskbarBadge : IDisposable
{
    private static readonly Guid s_clsidTaskbarList = new("56FDF344-FD6D-11d0-958A-006097C9A090");
    private static readonly Guid s_iidTaskbarList3 = new("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF");
    private const uint ClsctxInprocServer = 1;
    private const int TbpfNoProgress = 0;
    private const int TbpfNormal = 2;
    private const int TbpfError = 4;

    private nint _taskbarPtr;

    internal void Attach()
    {
        if (!OperatingSystem.IsWindows() || _taskbarPtr != 0)
        {
            return;
        }

        Guid clsid = s_clsidTaskbarList;
        Guid iid = s_iidTaskbarList3;
        if (CoCreateInstance(in clsid, 0, ClsctxInprocServer, in iid, out nint ptr) == 0 && ptr != 0)
        {
            unsafe
            {
                void*** vtbl = (void***)ptr;
                delegate* unmanaged[Stdcall]<void*, int> hrInit = (delegate* unmanaged[Stdcall]<void*, int>)(*vtbl)[3];
                if (hrInit(vtbl) == 0)
                {
                    _taskbarPtr = ptr;
                    return;
                }

                delegate* unmanaged[Stdcall]<void*, uint> release = (delegate* unmanaged[Stdcall]<void*, uint>)(*vtbl)[2];
                _ = release(vtbl);
            }
        }
    }

    internal void SetProgress(nint hwnd, double fraction)
    {
        if (_taskbarPtr == 0 || hwnd == 0)
        {
            return;
        }

        ulong completed = (ulong)Math.Clamp(Math.Round(fraction * 1000d), 0d, 1000d);
        unsafe
        {
            void*** vtbl = (void***)_taskbarPtr;
            delegate* unmanaged[Stdcall]<void*, nint, int, int> setState =
                (delegate* unmanaged[Stdcall]<void*, nint, int, int>)(*vtbl)[10];
            _ = setState(vtbl, hwnd, TbpfNormal);

            delegate* unmanaged[Stdcall]<void*, nint, ulong, ulong, int> setValue =
                (delegate* unmanaged[Stdcall]<void*, nint, ulong, ulong, int>)(*vtbl)[9];
            _ = setValue(vtbl, hwnd, completed, 1000UL);
        }
    }

    internal void SetError(nint hwnd)
    {
        if (_taskbarPtr == 0 || hwnd == 0)
        {
            return;
        }

        unsafe
        {
            void*** vtbl = (void***)_taskbarPtr;
            delegate* unmanaged[Stdcall]<void*, nint, int, int> setState =
                (delegate* unmanaged[Stdcall]<void*, nint, int, int>)(*vtbl)[10];
            _ = setState(vtbl, hwnd, TbpfError);
        }
    }

    internal void Clear(nint hwnd)
    {
        if (_taskbarPtr == 0 || hwnd == 0)
        {
            return;
        }

        unsafe
        {
            void*** vtbl = (void***)_taskbarPtr;
            delegate* unmanaged[Stdcall]<void*, nint, int, int> setState =
                (delegate* unmanaged[Stdcall]<void*, nint, int, int>)(*vtbl)[10];
            _ = setState(vtbl, hwnd, TbpfNoProgress);
        }
    }

    public void Dispose()
    {
        if (_taskbarPtr != 0)
        {
            unsafe
            {
                void*** vtbl = (void***)_taskbarPtr;
                delegate* unmanaged[Stdcall]<void*, uint> release = (delegate* unmanaged[Stdcall]<void*, uint>)(*vtbl)[2];
                _ = release(vtbl);
            }

            _taskbarPtr = 0;
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(
        in Guid rclsid,
        nint pUnkOuter,
        uint dwClsContext,
        in Guid riid,
        out nint ppv);
}
