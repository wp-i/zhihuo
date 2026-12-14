using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

internal static class InstallFile
{
    private static string Digest(string path)
    {
        using (var input = File.OpenRead(path))
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
    }

    private static Version FileVersion(string path)
    {
        var info = FileVersionInfo.GetVersionInfo(path);
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
    }

    private static bool IsOpen(string target)
    {
        foreach (var process in Process.GetProcessesByName("ZhiHuo"))
        {
            using (process)
            {
                try
                {
                    if (String.Equals(process.MainModule.FileName, target, StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch (InvalidOperationException) { /* Process exited during the check. */ }
                catch (Win32Exception) { /* A different Windows account may also run the app. */ }
            }
        }
        return false;
    }

    private static int Install(string source, string target, string digest)
    {
        if (Digest(source) != digest) return 2;
        if (File.Exists(target))
        {
            if (Digest(target) == digest) return 0;
            if (FileVersion(target) > FileVersion(source)) return 4;
            if (IsOpen(target)) return 3;
        }
        var folder = Path.GetDirectoryName(target);
        Directory.CreateDirectory(folder);
        var staged = Path.Combine(folder, "zhihuo-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.Copy(source, staged);
            if (Digest(staged) != digest) return 2;
            if (File.Exists(target)) File.Replace(staged, target, null);
            else File.Move(staged, target);
            return Digest(target) == digest ? 0 : 2;
        }
        finally { if (File.Exists(staged)) File.Delete(staged); }
    }

    private static int Main(string[] args)
    {
        if (args.Length != 3 || !String.Equals(Path.GetFileName(args[1]), "ZhiHuo.exe", StringComparison.OrdinalIgnoreCase)) return 1;
        try
        {
            bool owner;
            using (var mutex = new Mutex(true, @"Local\ZhihuoWorkshopSetup", out owner))
            {
                if (!owner) return 5;
                try { return Install(args[0], Path.GetFullPath(args[1]), args[2]); }
                finally { mutex.ReleaseMutex(); }
            }
        }
        catch (IOException) { return 1; }
        catch (UnauthorizedAccessException) { return 1; }
        catch (Win32Exception) { return 1; }
    }
}
