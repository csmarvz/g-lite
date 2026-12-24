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

    // Another program can hold the file for a moment (an antivirus scan, a sync client): a read or write is tried again a few times,
    // and a read that still fails gives what was read last. A mouse screen's timer reading it threw out of G-Lite.
    static T Retry<T>(Func<T> action, T failed)
    {
        for (int attempt = 0; ; attempt++)
            try { return action(); }
            catch (IOException) { if (attempt == 4) return failed; System.Threading.Thread.Sleep(20); }
            catch (UnauthorizedAccessException) { if (attempt == 4) return failed; System.Threading.Thread.Sleep(20); }
    }

    static Dictionary<string, string> Read()
    {
        var settings = new Dictionary<string, string>();
        var lines = Retry(() => File.Exists(Location) ? File.ReadAllLines(Location) : new string[0], null);
        if (lines == null) lines = lastLines;
        else { lastLines = lines; loaded = true; }
        foreach (var line in Defaults.Concat(lines))
        {
            int equalsAt = line.IndexOf('=');
            if (equalsAt > 0) settings[line.Substring(0, equalsAt).Trim()] = line.Substring(equalsAt + 1).Trim();
        }
        return settings;
    }

    static void Write(Dictionary<string, string> settings)
    {
        if (!loaded) return;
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
            catch (UnauthorizedAccessException) { File.WriteAllLines(file, lines); }
            return true;
        }, false);
    }

    public static void Init()
    {
        lock (gate)
            if (!File.Exists(Location) || new FileInfo(Location).Length == 0) Write(Read());
        try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\GLite", false); } catch { }
        Rename("set.", "profile.g515.");
    }

    public static void Rename(string from, string to)
    {
        lock (gate)
        {
            var settings = Read();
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
        return All().TryGetValue(key, out value) ? value : "";
    }

    public static IEnumerable<string> Keys() { return All().Keys; }

    public static Dictionary<string, string> All() { lock (gate) return Read(); }

    public static void Remove(string key)
    {
        lock (gate)
        {
            var settings = Read();
            if (settings.Remove(key)) Write(settings);
        }
    }

    public static void Set(string key, string value)
    {
        lock (gate)
        {
            var settings = Read();
            string was;
            if (settings.TryGetValue(key, out was) && was == value) return;
            settings[key] = value;
            Write(settings);
        }
    }
}
