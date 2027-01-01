using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class Settings
{
    static readonly string[] Defaults = { "check-updates=1", "auto-update=0", "skip-version=", "tray-tip-shown=0", "theme=system" };
    public static string Location = Locate();

    static string Locate()
    {
        var here = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.txt");
        if (Writable(here)) return here;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GLite");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "settings.txt");
    }

    public static bool Writable(string file)
    {
        try { using (new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite)) { } return true; }
        // Held by another program for a moment (ERROR_SHARING_VIOLATION, ERROR_LOCK_VIOLATION): still the one to use.
        catch (IOException ex) { int error = ex.HResult & 0xFFFF; return error == 32 || error == 33; }
        catch { return false; }
    }

    // The scan's thread changes settings too: a change is read and written by one thread at a time.
    static readonly object gate = new object();

    // The lines read last, for when the file can't be read; loaded once a read worked. Until then nothing is written: a change on top
    // of the defaults alone would replace every preset in the file.
    static string[] lastLines = new string[0];
    static bool loaded;

    // What the last read gave, with the file's size and time then: each device's screen reads dozens of settings, and the file is read
    // again only once it changed. Dropped at each write.
    static Dictionary<string, string> kept;
    static string keptStamp;

    static string Stamp()
    {
        var file = new FileInfo(Location);
        return Location + "|" + (file.Exists ? file.Length + "|" + file.LastWriteTimeUtc.Ticks : "");
    }

    // Another program can hold the file for a moment (an antivirus scan, a sync client): a read or write is tried again a few times,
    // and a read that still fails gives what was read last. A mouse screen's timer reading it threw out of G-Lite.
    static T Retry<T>(Func<T> action, T failed)
    {
        for (int attempt = 0; ; attempt++)
            try { return action(); }
            catch (IOException) { if (attempt == 4) return failed; System.Threading.Thread.Sleep(20); }
            catch (UnauthorizedAccessException) { if (attempt == 4) return failed; System.Threading.Thread.Sleep(20); }
    }

    // Shared by every read until the file changes: a change is made on a copy (Copy).
    static Dictionary<string, string> Read()
    {
        // Taken before the read, so a change made during it isn't missed.
        string stamp = Stamp();
        if (loaded && kept != null && stamp == keptStamp) return kept;
        kept = null;
        var settings = new Dictionary<string, string>();
        var lines = Retry(() =>
        {
            if (!loaded) Recover(Location);
            return File.Exists(Location) ? File.ReadAllLines(Location) : new string[0];
        }, null);
        if (lines == null) lines = lastLines;
        else { lastLines = lines; loaded = true; kept = settings; keptStamp = stamp; }
        foreach (var line in Defaults.Concat(lines))
        {
            int equalsAt = line.IndexOf('=');
            if (equalsAt > 0) settings[line.Substring(0, equalsAt).Trim()] = line.Substring(equalsAt + 1).Trim();
        }
        return settings;
    }

    static Dictionary<string, string> Copy() { return new Dictionary<string, string>(Read()); }

    static void Write(Dictionary<string, string> settings)
    {
        if (!loaded) return;
        kept = null;
        var lines = settings.Select(pair => pair.Key + "=" + pair.Value).ToArray();
        if (WriteLines(Location, lines)) lastLines = lines;
        // Not on this thread, which holds the lock: Log reads a setting when it's first used.
        else System.Threading.Tasks.Task.Run(() => Log.Add("", "error", "settings.txt couldn't be written"));
    }

    // To a new file that then takes the old one's place: G-Lite stopped halfway, or a power cut, leaves the old one whole. False when
    // it couldn't be written. In a folder that takes no new files, or doesn't let go of the old one, the file itself is written.
    public static bool WriteLines(string file, string[] lines)
    {
        return Retry(() =>
        {
            try
            {
                using (var stream = new FileStream(file + ".new", FileMode.Create))
                using (var writer = new StreamWriter(stream))
                {
                    foreach (var line in lines) writer.WriteLine(line);
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(file)) File.Replace(file + ".new", file, null, true);
                else File.Move(file + ".new", file);
            }
            catch (UnauthorizedAccessException)
            {
                File.WriteAllLines(file, lines);
                // Older from the next write on: Recover mustn't find it.
                try { File.Delete(file + ".new"); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return true;
        }, false);
    }

    // File.Replace isn't one step: G-Lite stopped inside it can leave only the new file, whole. Called before the first read. The file
    // may be there but empty: Locate makes it. One that fails throws, so the read fails too: a write would replace the new file.
    public static void Recover(string file)
    {
        var written = new FileInfo(file + ".new");
        if (!written.Exists || written.Length == 0 || File.Exists(file) && new FileInfo(file).Length > 0) return;
        File.Delete(file);
        written.MoveTo(file);
    }

    public static void Init()
    {
        lock (gate)
        {
            loaded = false;
            var settings = Read();
            if (!File.Exists(Location) || new FileInfo(Location).Length == 0) Write(settings);
        }
        try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\GLite", false); } catch { }
        Rename("set.", "profile.g515.");
    }

    public static void Rename(string from, string to)
    {
        lock (gate)
        {
            var settings = Copy();
            var old = settings.Keys.Where(key => key.StartsWith(from)).ToList();
            if (old.Count == 0) return;
            foreach (var key in old)
            {
                var newKey = to + key.Substring(from.Length);
                if (!settings.ContainsKey(newKey)) settings[newKey] = settings[key];
                settings.Remove(key);
            }
            Write(settings);
        }
    }

    public static string Get(string key)
    {
        string value;
        lock (gate) return Read().TryGetValue(key, out value) ? value : "";
    }

    public static List<string> Keys() { lock (gate) return Read().Keys.ToList(); }

    public static void Remove(string key)
    {
        lock (gate)
        {
            var settings = Copy();
            if (settings.Remove(key)) Write(settings);
        }
    }

    public static void Set(string key, string value)
    {
        lock (gate)
        {
            var settings = Copy();
            string was;
            if (settings.TryGetValue(key, out was) && was == value) return;
            settings[key] = value;
            Write(settings);
        }
    }
}
