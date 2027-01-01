// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace Carbon.Runtime.Identity;

/// <summary>The files that hand an owner the first password: <c>owner-&lt;name&gt;.txt</c>, readable for the server's own user only.</summary>
internal sealed class OwnerPasswordFile(string directory)
{
    /// <summary>Writes <paramref name="password"/> for <paramref name="name"/>, replacing an older file, and returns its path.</summary>
    public string Write(string name, string password)
    {
        string path = this.PathOf(name);
        // Never written into a file that is already there: it may be readable for others.
        File.Delete(path);
        using FileStream stream = OperatingSystem.IsWindows() ? CreateForCurrentUser(path) : CreateForOwnerOnly(path);
        stream.Write(Encoding.UTF8.GetBytes(password + Environment.NewLine));
        return path;
    }

    /// <summary>Removes the file written for <paramref name="name"/>.</summary>
    public void Delete(string name) => File.Delete(this.PathOf(name));

    private string PathOf(string name) => Path.Combine(directory, $"owner-{name}.txt");

    [UnsupportedOSPlatform("windows")]
    private static FileStream CreateForOwnerOnly(string path) => new(path, new FileStreamOptions
    {
        Mode = FileMode.CreateNew,
        Access = FileAccess.Write,
        UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
    });

    [SupportedOSPlatform("windows")]
    private static FileStream CreateForCurrentUser(string path)
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        FileSecurity security = new();
        // Nothing is inherited from the folder.
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            identity.User ?? throw new InvalidOperationException("The server's user has no identifier."),
            FileSystemRights.FullControl,
            AccessControlType.Allow));
        return new FileInfo(path).Create(FileMode.CreateNew, FileSystemRights.Write, FileShare.None, 4096, FileOptions.None, security);
    }
}
