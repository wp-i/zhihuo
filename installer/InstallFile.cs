using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32;
using Zhihuo;

// Extracted by Setup into its private directory. The destination and the list
// of files are fixed. Neither installation nor removal opens a learner profile.
internal static class InstallFile
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ZhiHuoWorkshop";
    const string Title = "枝火 · 前端工坊";
    const string Project = "https://github.com/wp-i/zhihuo";
    static readonly string Home = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\ZhiHuo");
    static readonly string App = Path.Combine(Home, "ZhiHuo.exe");
    static readonly string Source = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string[] Files = { "ZhiHuo.exe", "Uninstall.exe", "LICENSE.txt", "THIRD-PARTY-NOTICES.txt" };

    static string Digest(string path)
    {
        using (var input = File.OpenRead(path))
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
    }

    static Version FileVersion(string path)
    {
        var info = FileVersionInfo.GetVersionInfo(path);
        if (info.ProductName != "枝火" || info.FileDescription != Title)
            throw new InvalidDataException();
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
    }

    static bool IsOpen()
    {
        if (!File.Exists(App)) return false;
        try { using (File.Open(App, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false; }
        catch (IOException) { return true; }
    }

    static bool Redirected(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    static DesktopEntry Link(Environment.SpecialFolder location)
    {
        return new DesktopEntry(App, Environment.GetFolderPath(location));
    }

    static void Register(Version version, string digest)
    {
        var uninstall = "\"" + Path.Combine(Home, "Uninstall.exe") + "\"";
        long size = 0;
        foreach (string name in Files) size += new FileInfo(Path.Combine(Home, name)).Length;
        using (var key = Registry.CurrentUser.CreateSubKey(Key))
        {
            key.SetValue("InstallLocation", Home);
            key.SetValue("DisplayName", Title);
            key.SetValue("DisplayVersion", version.ToString(3));
            key.SetValue("Publisher", "wp-i");
            key.SetValue("DisplayIcon", App);
            key.SetValue("UninstallString", uninstall);
            key.SetValue("QuietUninstallString", uninstall + " /S");
            key.SetValue("URLInfoAbout", Project);
            key.SetValue("URLUpdateInfo", Project + "/releases/latest");
            key.SetValue("EstimatedSize", (int)((size + 1023) / 1024));
            key.SetValue("NoModify", 1);
            key.SetValue("NoRepair", 1);
            key.SetValue("PackageSha256", digest);
        }
    }

    // Prepare the complete payload on the destination volume. Keep backups
    // until both the checked EXE and Windows' uninstall entry are committed.
    static void Commit(bool remove, bool existing, string digest, Version version)
    {
        string stage = Path.Combine(Home, ".setup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        var changed = new Stack<string>();
        bool canClean = false;
        try
        {
            if (!remove)
            {
                foreach (string name in Files)
                    File.Copy(Path.Combine(Source, name), Path.Combine(stage, name));
                if (Digest(Path.Combine(stage, "ZhiHuo.exe")) != digest) throw new InvalidDataException();
            }
            foreach (string name in Files)
            {
                string dest = Path.Combine(Home, name), temp = Path.Combine(stage, name);
                string old = temp + ".old";
                if (remove)
                {
                    if (!File.Exists(dest)) continue;
                    File.Move(dest, old);
                }
                else if (File.Exists(dest))
                {
                    if (!existing) throw new IOException();
                    File.Replace(temp, dest, old);
                }
                else File.Move(temp, dest);
                changed.Push(name);
            }
            if (remove) Registry.CurrentUser.DeleteSubKey(Key);
            else
            {
                if (Digest(App) != digest) throw new InvalidDataException();
                Register(version, digest);
            }
            canClean = true;
        }
        catch
        {
            while (changed.Count > 0)
            {
                string name = changed.Pop();
                string dest = Path.Combine(Home, name), old = Path.Combine(stage, name + ".old");
                if (!File.Exists(old)) File.Delete(dest);
                else if (File.Exists(dest)) File.Replace(old, dest, null);
                else File.Move(old, dest);
            }
            if (!existing) Registry.CurrentUser.DeleteSubKey(Key, false);
            canClean = true;
            throw;
        }
        finally
        {
            // Do not discard the backup if a locked file also prevented rollback.
            if (canClean)
            {
                try
                {
                    foreach (string name in Files)
                    {
                        File.Delete(Path.Combine(stage, name));
                        File.Delete(Path.Combine(stage, name + ".old"));
                    }
                    Directory.Delete(stage);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    static int Apply(bool remove, bool desktop, string digest)
    {
        if (!Path.IsPathRooted(Home) || Redirected(Home) || Redirected(Path.GetDirectoryName(Home))) return 6;
        bool existing;
        string previous;
        using (var key = Registry.CurrentUser.OpenSubKey(Key))
        {
            existing = key != null;
            previous = existing ? key.GetValue("PackageSha256") as string : null;
            if (existing && (String.IsNullOrEmpty(previous) ||
                !String.Equals(key.GetValue("InstallLocation") as string, Home, StringComparison.OrdinalIgnoreCase)))
                return 6;
        }
        if (remove && previous != digest) return 6;
        foreach (string name in Files)
        {
            string path = Path.Combine(Home, name);
            if (Redirected(path) || Directory.Exists(path) || (!existing && File.Exists(path))) return 6;
        }
        if (IsOpen()) return 3;
        var start = Link(Environment.SpecialFolder.Programs);
        var icon = Link(Environment.SpecialFolder.DesktopDirectory);
        if (remove)
        {
            bool startOurs = start.Inspect() == "linked", iconOurs = icon.Inspect() == "linked";
            Commit(true, true, digest, null);
            if (startOurs) File.Delete(start.Link);
            if (iconOurs) File.Delete(icon.Link);
            // Never recurse into the install directory. Leave unrelated files intact.
            try { Directory.Delete(Home); } catch (IOException) { }
            return 0;
        }
        string payload = Path.Combine(Source, "ZhiHuo.exe");
        if (Digest(payload) != digest) return 2;
        Version version = FileVersion(payload);
        if (File.Exists(App) && FileVersion(App) > version) return 4;
        Commit(false, existing, digest, version);
        bool menu = start.EnsureShortcut() == "linked";
        bool shortcut = !desktop || icon.EnsureShortcut() == "linked";
        return menu && shortcut ? 0 : 7;
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 4 || (args[0] != "install" && args[0] != "remove")
            || !String.Equals(args[1], Home, StringComparison.OrdinalIgnoreCase)) return 1;
        try
        {
            bool owner;
            using (var mutex = new Mutex(true, @"Local\ZhihuoWorkshopSetup", out owner))
            {
                if (!owner) return 5;
                try { return Apply(args[0] == "remove", args[3] == "1", args[2]); }
                finally { mutex.ReleaseMutex(); }
            }
        }
        catch (InvalidDataException) { return 2; }
        catch (IOException) { return 1; }
        catch (UnauthorizedAccessException) { return 1; }
        catch (System.Security.SecurityException) { return 1; }
        catch (System.ComponentModel.Win32Exception) { return 1; }
    }
}
