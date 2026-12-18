using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

class EffectInfo
{
    public byte Id;
    public string Name;
    public bool Color, Speed, Direction, Intensity;
    // Offers Solid: the colour as it is, instead of turning with height (Audio).
    public bool OffersSolid;
    public int MinPeriod, MaxPeriod, DefaultPeriod;
}

class Lighting
{
    public byte Effect = 0x01;
    public int Color = 0xFFFFFF, Period = 5000, Direction = 1, Dim = 50, Idle = 60, Sleep = 300, Intensity = 100;
    // A live effect's colour kept as it is (Audio's Solid).
    public bool Solid;
    public Lighting Clone() { return (Lighting)MemberwiseClone(); }

    // The intensity only when it isn't 100, and Solid only when on, so the text of a lighting and of older presets stays the same.
    public string ToText(int brightness)
    {
        return string.Join(",", Effect, Color.ToString("X6"), Period, Direction, Dim, Idle, Sleep, brightness)
            + (Intensity != 100 || Solid ? "," + Intensity : "") + (Solid ? ",1" : "");
    }

    public static Lighting FromText(string text, out int brightness)
    {
        var parts = text.Split(',');
        brightness = int.Parse(parts[7]);
        return new Lighting
        {
            Effect = byte.Parse(parts[0]), Color = int.Parse(parts[1], System.Globalization.NumberStyles.HexNumber),
            Period = int.Parse(parts[2]), Direction = int.Parse(parts[3]), Dim = int.Parse(parts[4]),
            Idle = int.Parse(parts[5]), Sleep = int.Parse(parts[6]), Intensity = parts.Length > 8 ? int.Parse(parts[8]) : 100,
            Solid = parts.Length > 9 && parts[9] == "1",
        };
    }
    public bool Same(Lighting other)
    {
        return other != null && Effect == other.Effect && Color == other.Color && Period == other.Period && Direction == other.Direction
            && Dim == other.Dim && Idle == other.Idle && Sleep == other.Sleep && Intensity == other.Intensity && Solid == other.Solid;
    }
}

// A 0x8101 directory: its CRC32, a count, then 10 bytes an entry: the entry's number (from 1), the feature whose file it is (8101 for
// a profile; 1B05 and 1B08 on the analog keyboards), 40 and the length, the file's CRC32, the file. The G515's lists one profile, the
// G512 X 75's 6 entries and the G515 RAPID TKL's 5 (docs/G515-RAPID.md).
class OnboardEntry
{
    // At: where the entry starts in the directory. Its number needn't be its place: a G515 whose remap G HUB rewrote lists entries
    // 01 and 03 (docs/G515.md).
    public int Number, Feature, Length, File, At;
    public uint Checksum;
    public bool IsProfile { get { return Feature == 0x8101; } }

    public static List<OnboardEntry> Read(byte[] directory)
    {
        var entries = new List<OnboardEntry>();
        if (directory == null || directory.Length < 15) return entries;
        for (int i = 0; i < directory[4]; i++)
        {
            int at = 5 + 10 * i;
            if (at + 10 > directory.Length || directory[at] == 0) break;
            entries.Add(new OnboardEntry
            {
                At = at, Number = directory[at], Feature = directory[at + 1] << 8 | directory[at + 2],
                Length = (directory[at + 3] & 0x0F) << 8 | directory[at + 4],
                Checksum = (uint)(directory[at + 5] << 24 | directory[at + 6] << 16 | directory[at + 7] << 8 | directory[at + 8]),
                File = directory[at + 9]
            });
        }
        return entries;
    }
}

static class G515Profile
{
    // The onboard files (0x8101), read off the G515: never write the factory ones (CLAUDE.md).
    const int UserDirFile = 0x0000, UserProfileFile = 0x0008, FactoryDirFile = 0x0100, FactoryProfileFile = 0x0101;

    // A profile file: `01 01`, the idle and sleep times in seconds (big-endian, FFFF for never), then four 11-byte lighting records: two
    // for the lighting, two for it dimmed. G HUB writes `00 01` and its name in bytes 6-29 (UTF-16 big endian, "PROFILE_NAM" on a
    // wired G515 TKL, docs/G515.md); a save keeps both. Each bit of the record choice picks the first of its pair (bit 0 the lighting, bit 1 the
    // dimmed); G-Lite writes the second of each and a choice of 0.
    const int ProfileLength = 99, IdleAt = 2, SleepAt = 4, RecordsAt = 30, RecordLength = 11, RecordChoiceAt = 74;

    // A directory file: its CRC32 over the rest (big-endian), a header, the profile's CRC32, the profile's file id, then FF. The factory
    // one, and the user one G-Lite builds when there is none; G HUB's user directory can list a 0x1B05 file after the profile (key
    // bindings), kept by every write (`ProfileEntry`, `WithChecksum`).
    const int DirLength = 16, DirChecksumAt = 0, DirHeaderAt = 4, DirProfileChecksumAt = 10, DirProfileFileAt = 14;

    public static readonly EffectInfo[] Effects =
    {
        new EffectInfo { Id = 0x00, Name = "Off" },
        new EffectInfo { Id = 0x01, Name = "Static", Color = true },
        new EffectInfo
        {
            Id = 0x0A, Name = "Breathe", Color = true, Speed = true, Intensity = true, MinPeriod = 1000, MaxPeriod = 20000,
            DefaultPeriod = 5000
        },
        new EffectInfo
        {
            Id = 0x15, Name = "Cycle", Speed = true, Intensity = true, MinPeriod = 1000, MaxPeriod = 20000, DefaultPeriod = 5000
        },
        new EffectInfo
        {
            Id = 0x16, Name = "Wave", Speed = true, Direction = true, Intensity = true, MinPeriod = 1000, MaxPeriod = 20000,
            DefaultPeriod = 5000
        },
        new EffectInfo { Id = 0x17, Name = "Ripple", Color = true, Speed = true, MinPeriod = 2, MaxPeriod = 200, DefaultPeriod = 20 },
    };

    public static EffectInfo EffectById(byte id) { return Effects.FirstOrDefault(effect => effect.Id == id); }

    static int Scale(int color, int percent)
    {
        return ((color >> 16 & 0xFF) * percent / 100) << 16 | ((color >> 8 & 0xFF) * percent / 100) << 8 | (color & 0xFF) * percent / 100;
    }

    public static byte[] Encode(Lighting lighting, int percent)
    {
        var parameters = new byte[10];
        int color = Scale(lighting.Color, percent), intensity = Math.Max(1, percent);
        Action putColor = () => { parameters[0] = (byte)(color >> 16); parameters[1] = (byte)(color >> 8); parameters[2] = (byte)color; };
        switch (lighting.Effect)
        {
            case 0x01: putColor(); parameters[3] = 0x02; break;
            case 0x0A:
                putColor();
                parameters[3] = (byte)(lighting.Period >> 8); parameters[4] = (byte)lighting.Period; parameters[6] = (byte)intensity;
                break;
            case 0x15:
            case 0x16:
                parameters[1] = 0xFF;
                parameters[6] = (byte)(lighting.Period >> 8); parameters[7] = (byte)lighting.Period; parameters[8] = (byte)intensity;
                if (lighting.Effect == 0x16) parameters[9] = (byte)lighting.Direction;
                break;
            case 0x17:
                putColor();
                parameters[3] = 0xFF; parameters[6] = (byte)(lighting.Period >> 8); parameters[7] = (byte)lighting.Period;
                break;
        }
        return parameters;
    }

    static int Rgb(byte[] bytes, int offset) { return bytes[offset] << 16 | bytes[offset + 1] << 8 | bytes[offset + 2]; }
    static int Max3(int color) { return Math.Max(color >> 16 & 0xFF, Math.Max(color >> 8 & 0xFF, color & 0xFF)); }
    static int ReadUInt16BigEndian(byte[] bytes, int offset) { return bytes[offset] << 8 | bytes[offset + 1]; }
    static void Put16(byte[] bytes, int offset, int value) { bytes[offset] = (byte)(value >> 8); bytes[offset + 1] = (byte)value; }
    static void Put32(byte[] bytes, int offset, uint value)
    {
        bytes[offset] = (byte)(value >> 24); bytes[offset + 1] = (byte)(value >> 16);
        bytes[offset + 2] = (byte)(value >> 8); bytes[offset + 3] = (byte)value;
    }

    static uint Get32(byte[] bytes, int offset)
    {
        return (uint)(bytes[offset] << 24 | bytes[offset + 1] << 16 | bytes[offset + 2] << 8 | bytes[offset + 3]);
    }

    // Returns null when the profile holds an effect this app doesn't know (the factory animation).
    public static Lighting Decode(byte[] profile)
    {
        int choice = profile[RecordChoiceAt];
        int recordAt = RecordsAt + ((choice & 1) != 0 ? 0 : RecordLength);
        int dimAt = RecordsAt + ((choice & 2) != 0 ? 2 * RecordLength : 3 * RecordLength);
        var record = profile.Skip(recordAt).Take(RecordLength).ToArray();
        var dim = profile.Skip(dimAt).Take(RecordLength).ToArray();
        var effect = EffectById(record[0]);
        if (effect == null) return null;
        var lighting = new Lighting { Effect = record[0] };
        ReadIdleTimes(profile, lighting);
        if (effect.Color) lighting.Color = Rgb(record, 1);
        if (effect.Speed)
            lighting.Period = Math.Min(effect.MaxPeriod,
                Math.Max(effect.MinPeriod, record[0] == 0x0A ? ReadUInt16BigEndian(record, 4) : ReadUInt16BigEndian(record, 7)));
        if (effect.Direction) lighting.Direction = record[10];
        if (dim[0] == record[0])
        {
            if (effect.Color && Max3(lighting.Color) > 0)
                lighting.Dim = (Max3(Rgb(dim, 1)) * 100 + Max3(lighting.Color) / 2) / Max3(lighting.Color);
            else if (record[0] == 0x15 || record[0] == 0x16) lighting.Dim = dim[9];
        }
        return lighting;
    }

    // The idle and sleep times in seconds, 0 for FFFF (never). Also read when the profile's effect is unknown (G HUB's own lights).
    public static void ReadIdleTimes(byte[] profile, Lighting lighting)
    {
        int idle = ReadUInt16BigEndian(profile, IdleAt), sleep = ReadUInt16BigEndian(profile, SleepAt);
        lighting.Idle = idle == 0xFFFF ? 0 : idle;
        lighting.Sleep = sleep == 0xFFFF ? 0 : sleep;
    }

    // BuildProfile for the G915 X: a time of 0 keeps its two bytes as read, since the screen offers no Never there (FFFF untried on
    // one, docs/G915X.md) and a 0 can only come from a profile read with FFFF or 0.
    public static byte[] BuildKeepingNever(byte[] profile, Lighting lighting)
    {
        var built = BuildProfile(profile, lighting);
        if (lighting.Idle <= 0) Array.Copy(profile, IdleAt, built, IdleAt, 2);
        if (lighting.Sleep <= 0) Array.Copy(profile, SleepAt, built, SleepAt, 2);
        return built;
    }

    public static byte[] BuildProfile(byte[] baseProfile, Lighting lighting)
    {
        var profile = (byte[])baseProfile.Clone();
        Put16(profile, IdleAt, lighting.Idle <= 0 ? 0xFFFF : lighting.Idle);
        Put16(profile, SleepAt, lighting.Sleep <= 0 ? 0xFFFF : lighting.Sleep);
        Array.Clear(profile, RecordsAt, 4 * RecordLength);
        int recordAt = RecordsAt + RecordLength, dimAt = RecordsAt + 3 * RecordLength;
        profile[recordAt] = lighting.Effect; Array.Copy(Encode(lighting, 100), 0, profile, recordAt + 1, 10);
        profile[dimAt] = lighting.Effect; Array.Copy(Encode(lighting, lighting.Dim), 0, profile, dimAt + 1, 10);
        profile[RecordChoiceAt] = 0;
        return profile;
    }

    public static byte[] BuildDirectory(byte[] factoryDir, byte[] profile)
    {
        var directory = (byte[])factoryDir.Clone();
        Put32(directory, DirProfileChecksumAt, Crc32(profile));
        directory[DirProfileFileAt] = UserProfileFile;
        Put32(directory, DirChecksumAt, Crc32(directory.Skip(DirHeaderAt).ToArray()));
        return directory;
    }

    // The directory with only the entry's CRC32 and its own changed: the other entries (G HUB's 0x1B05 key bindings, other profiles)
    // stay as read.
    static byte[] WithChecksum(byte[] directory, OnboardEntry entry, byte[] file)
    {
        var changed = (byte[])directory.Clone();
        Put32(changed, entry.At + 5, Crc32(file));
        Put32(changed, DirChecksumAt, Crc32(changed.Skip(DirHeaderAt).ToArray()));
        return changed;
    }

    // The G515's profile entry in a user directory read whole: its CRC32 checks, every entry it counts was read, and exactly one is a
    // profile, 0x0008 of 99 bytes. Null otherwise.
    static OnboardEntry ProfileEntry(byte[] directory)
    {
        if (!ValidDirectory(directory)) return null;
        var entries = OnboardEntry.Read(directory);
        var profiles = entries.Where(entry => entry.IsProfile).ToList();
        return entries.Count == directory[4] && profiles.Count == 1 && profiles[0].File == UserProfileFile
            && profiles[0].Length == ProfileLength && entries.Count(entry => entry.File == UserProfileFile) == 1 ? profiles[0] : null;
    }

    // The directory a G515 save writes: the user one with the profile's CRC32, or one built from the factory's when there is none.
    static byte[] DirectoryFor(Files files, byte[] profile)
    {
        return files.UserDir == null ? BuildDirectory(files.FactoryDir, profile)
            : WithChecksum(files.UserDir, ProfileEntry(files.UserDir), profile);
    }

    // The lighting a G-Lite save writes (the idle times, the four records and the record choice) taken from source into profile; the
    // rest of profile stays, such as G HUB's name and bytes 93-94, which point to its 0x1B05 entry (docs/G515.md).
    static byte[] WithLightingOf(byte[] profile, byte[] source)
    {
        var merged = (byte[])profile.Clone();
        Array.Copy(source, IdleAt, merged, IdleAt, 4);
        Array.Copy(source, RecordsAt, merged, RecordsAt, RecordChoiceAt + 1 - RecordsAt);
        return merged;
    }

    public static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ (0xEDB88320 & (uint)-(int)(crc & 1));
        }
        return ~crc;
    }

    static readonly byte[] DirHeader = { 0x01, 0x01, 0x81, 0x01, 0x40, 0x63 };

    public static bool ValidProfile(byte[] profile)
    {
        return profile != null && profile.Length == ProfileLength && profile[0] <= 1 && profile[1] == 1;
    }

    static bool ValidDir(byte[] directory)
    {
        return directory != null && directory.Length == DirLength
            && directory.Skip(DirHeaderAt).Take(DirHeader.Length).SequenceEqual(DirHeader) && directory[DirLength - 1] == 0xFF
            && Crc32(directory.Skip(DirHeaderAt).ToArray()) == Get32(directory, DirChecksumAt);
    }

    // ---- device operations ----

    static byte[] ReadBuffer(Hidpp hidpp, int size)
    {
        var collected = new List<byte>();
        for (int offset = 0; offset < size; offset += 16)
            collected.AddRange(hidpp.Call(hidpp.FeatureIndex(0x8101), 0xC, (byte)(offset >> 8), (byte)offset));
        return collected.Take(size).ToArray();
    }

    static byte[] ReadFile(Hidpp hidpp, int address, int size)
    {
        try { hidpp.Call(hidpp.FeatureIndex(0x8101), 8, (byte)(address >> 8), (byte)address, (byte)(size >> 8), (byte)size); }
        catch (HidppError ex) { if (ex.Code == 4 && address < FactoryDirFile) return null; throw; }
        return ReadBuffer(hidpp, size);
    }

    static void SaveFile(Hidpp hidpp, int address, byte[] data, uint checksum)
    {
        if (address >= FactoryDirFile) throw new InvalidOperationException("refusing to write factory storage");
        byte feature = hidpp.FeatureIndex(0x8101);
        hidpp.Call(feature, 2, (byte)(data.Length >> 8), (byte)data.Length);
        for (int offset = 0; offset < data.Length; offset += 16) hidpp.Call(feature, 3, data.Skip(offset).Take(16).ToArray());
        if (!ReadBuffer(hidpp, data.Length).SequenceEqual(data)) throw new IOException("Staging buffer mismatch, nothing written");
        var crc = new byte[4]; Put32(crc, 0, checksum);
        hidpp.Call(feature, 7, (byte)(address >> 8), (byte)address, (byte)(data.Length >> 8), (byte)data.Length, crc[0], crc[1], crc[2], crc[3]);
        if (!data.SequenceEqual(ReadFile(hidpp, address, data.Length) ?? new byte[0])) throw new IOException("Flash readback mismatch");
    }

    public class Files { public byte[] FactoryProfile, FactoryDir, UserProfile, UserDir; }

    public static Files Read(Hidpp hidpp)
    {
        return new Files
        {
            FactoryProfile = ReadFile(hidpp, FactoryProfileFile, ProfileLength),
            FactoryDir = ReadFile(hidpp, FactoryDirFile, DirLength),
            UserProfile = ReadFile(hidpp, UserProfileFile, ProfileLength),
            UserDir = ReadDirectory(hidpp),
        };
    }

    public static void CheckFiles(Files files)
    {
        if (!ValidProfile(files.FactoryProfile) || !ValidDir(files.FactoryDir))
            throw new RefusedException("Unknown onboard profile layout, not touching it");
        if (files.UserProfile == null && files.UserDir == null) return;
        var entry = files.UserDir == null ? null : ProfileEntry(files.UserDir);
        bool ours = files.UserDir == null || entry != null;
        if (ours && (files.UserProfile == null || files.UserDir == null))
            throw new HalfWrittenException("User profile is half written, not touching it");
        if (!ours || !ValidProfile(files.UserProfile))
            throw new RefusedException("The profiles saved on the keyboard aren't laid out the way G-Lite writes them, not touching them");
        if (Crc32(files.UserProfile) != entry.Checksum)
            throw new HalfWrittenException("User profile doesn't match its directory entry, not touching it");
    }

    public static bool FilesAreValid(Files files)
    {
        try { CheckFiles(files); return true; } catch (RefusedException) { return false; }
    }

    public static Files Snapshot(Hidpp hidpp)
    {
        var files = Read(hidpp);
        CheckFiles(files);
        return files;
    }

    public static int Brightness(Hidpp hidpp)
    {
        var reply = hidpp.Call(hidpp.FeatureIndex(0x8040), 1);
        return ReadUInt16BigEndian(reply, 0);
    }
    public static void SetBrightness(Hidpp hidpp, int value) { hidpp.Call(hidpp.FeatureIndex(0x8040), 2, (byte)(value >> 8), (byte)value); }

    public static void Claim(Hidpp hidpp)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8101), 6, 0x05);
        hidpp.Call(hidpp.FeatureIndex(0x8071), 5, 0x01, 0x03, 0x04);
    }

    public static void Release(Hidpp hidpp)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8071), 5, 0x01, 0x00, 0x00);
        hidpp.Call(hidpp.FeatureIndex(0x8101), 6, 0x03);
    }

    public static void Preview(Hidpp hidpp, Lighting lighting) { Preview(hidpp, lighting, 100); }

    // Each effect's index on the keys' cluster, looked up once per connection: a preview runs every 120 ms during a slider drag, and
    // the lookup took up to 16 calls each time.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Hidpp, Dictionary<byte, int>> EffectIndexes =
        new System.Runtime.CompilerServices.ConditionalWeakTable<Hidpp, Dictionary<byte, int>>();

    public static void Preview(Hidpp hidpp, Lighting lighting, int level)
    {
        byte feature = hidpp.FeatureIndex(0x8071);
        var known = EffectIndexes.GetOrCreateValue(hidpp);
        int index;
        lock (known)
            if (!known.TryGetValue(lighting.Effect, out index))
            {
                index = -1;
                for (int effectIndex = 0; effectIndex < 16 && index < 0; effectIndex++)
                    if (hidpp.Call(feature, 0, 0, (byte)effectIndex, 0)[3] == lighting.Effect) index = effectIndex;
                if (index >= 0) known[lighting.Effect] = index;
            }
        if (index < 0) throw new NotSupportedException("Effect not supported by this keyboard");
        hidpp.Call(feature, 1, new byte[] { 0, (byte)index }.Concat(Encode(lighting, level)).Concat(new byte[] { 0x01 }).ToArray());
    }

    public static void Store(Hidpp hidpp, Lighting lighting) { Store(hidpp, Snapshot(hidpp), lighting); }

    public static void Store(Hidpp hidpp, Files files, Lighting lighting)
    {
        var profile = BuildProfile(files.UserProfile ?? files.FactoryProfile, lighting);
        WriteFiles(hidpp, files, profile, DirectoryFor(files, profile));
    }

    public static void Restore(Hidpp hidpp, Files backup) { Restore(hidpp, backup, null); }

    // data: the backup whole; one with KeyFilesMark puts back the key bindings and macros too (WithKeyFilesOf).
    public static void Restore(Hidpp hidpp, Files backup, Dictionary<string, byte[]> data)
    {
        var now = Read(hidpp);
        if (!ValidProfile(now.FactoryProfile) || !ValidDir(now.FactoryDir))
            throw new RefusedException("Unknown onboard profile layout, not touching it");
        if (backup.FactoryProfile != null
            && (!backup.FactoryProfile.SequenceEqual(now.FactoryProfile) || !backup.FactoryDir.SequenceEqual(now.FactoryDir)))
            throw new RefusedException("This backup is from a different keyboard, not restoring it");
        // Only the lighting a save writes goes back, into the profile as it is now, and the directory keeps its other entries: a
        // backup from before G HUB remapped a key would otherwise drop the remap (docs/G515.md). A profile that doesn't match its
        // entry (a save that stopped halfway) is mended the same way.
        if (now.UserDir != null && ProfileEntry(now.UserDir) == null)
            throw new RefusedException("The profiles saved on the keyboard aren't laid out the way G-Lite writes them, not touching them");
        if (now.UserProfile != null && !ValidProfile(now.UserProfile))
            throw new RefusedException("The profiles saved on the keyboard aren't laid out the way G-Lite writes them, not touching them");
        if (backup.UserProfile != null)
            CheckFiles(new Files
            {
                FactoryProfile = now.FactoryProfile, FactoryDir = now.FactoryDir,
                UserProfile = backup.UserProfile, UserDir = backup.UserDir
            });
        var source = backup.UserProfile ?? now.FactoryProfile;
        var profile = now.UserProfile == null ? (byte[])source.Clone() : WithLightingOf(now.UserProfile, source);
        var directory = DirectoryFor(now, profile);
        if (data != null && data.ContainsKey(KeyFilesMark))
        {
            var keyFiles = new Dictionary<int, byte[]>();
            directory = WithKeyFilesOf(directory, profile, backup.UserDir, data, keyFiles);
            directory = WithChecksum(directory, ProfileEntry(directory) ?? Unexpected(), profile);
            foreach (var pair in keyFiles) SaveFile(hidpp, pair.Key, pair.Value, Crc32(pair.Value));
        }
        WriteFiles(hidpp, now, profile, directory);
    }

    // A backup's mark that it holds every 0x1B05 file its directory listed (none too); a backup without it, from before, restores
    // the lighting only. Not a file: user files are below 0x0100.
    public const string KeyFilesMark = "1B05";

    // The files a backup holds: the lighting's, and every 0x1B05 file with KeyFilesMark.
    public static Dictionary<string, byte[]> WithKeyFiles(Hidpp hidpp, Files files)
    {
        var data = Backups.FromFiles(files);
        var keyFiles = KeyFiles(hidpp);
        if (keyFiles != null) foreach (var pair in keyFiles.Where(pair => pair.Key != "0000" && pair.Key != "0008")) data[pair.Key] = pair.Value;
        data[KeyFilesMark] = new byte[] { 0x01 };
        return data;
    }

    // The 0x1B05 entries backupDirectory lists (none without one) in place of directory's, each file written to one directory doesn't
    // list (into keyFiles, by file), so the files it lists stay whole until it is written; the bindings' macro pointers follow their
    // files, and profile's link (bytes 93-94) names the bindings' new entry, FF FF with none. Refuses a backup whose files don't
    // match its directory, and macros that jump, whose jumps name their file.
    static byte[] WithKeyFilesOf(byte[] directory, byte[] profile, byte[] backupDirectory, Dictionary<string, byte[]> data,
        Dictionary<int, byte[]> keyFiles)
    {
        var listed = OnboardEntry.Read(directory);
        if (listed.Any(entry => entry.Feature == 0x1B05 && entry.File < FirstBindingFile))
            throw new RefusedException("The keyboard's key bindings aren't laid out the way G-Lite expects, not touching them");
        var saved = backupDirectory == null ? new List<OnboardEntry>()
            : OnboardEntry.Read(backupDirectory).Where(entry => entry.Feature == 0x1B05).ToList();
        var contents = new Dictionary<int, byte[]>();
        foreach (var entry in saved)
        {
            byte[] file;
            if (entry.File < FirstBindingFile || !data.TryGetValue(entry.File.ToString("X4"), out file) || file == null
                || file.Length != entry.Length || Crc32(file) != entry.Checksum || contents.ContainsKey(entry.File))
                throw new RefusedException("The backup's key bindings don't match its list of files, not restoring it");
            contents[entry.File] = file;
        }
        var bindingEntries = saved.Where(entry => IsBindings(backupDirectory, entry)).ToList();
        if (bindingEntries.Count > 1) throw new RefusedException("The backup's key bindings aren't laid out the way G-Lite expects, not restoring it");
        if (bindingEntries.Count == 1)
            foreach (var binding in KeyBindings.Records(contents[bindingEntries[0].File]).Select(KeyBindings.Binding).Where(Macros.IsMacro))
            {
                byte[] macroFile;
                if (!contents.TryGetValue(binding[1], out macroFile)) continue;
                // Macros.Steps reads a file once, then once more for each jump it follows.
                int reads = 0;
                Macros.Steps(file => { reads++; return file == binding[1] ? macroFile.Concat(new byte[] { 0xFF, 0xFF }).ToArray() : null; },
                    binding[1], binding[2] << 8 | binding[3]);
                if (reads > 1) throw new RefusedException("The backup has macros that jump, which G-Lite doesn't move, not restoring it");
            }
        foreach (var entry in listed.Where(entry => entry.Feature == 0x1B05).OrderByDescending(entry => entry.At))
        {
            directory = directory.Take(entry.At).Concat(directory.Skip(entry.At + 10)).ToArray();
            directory[4]--;
        }
        var taken = new HashSet<int>(listed.Select(entry => entry.File));
        var moved = new Dictionary<int, int>();
        int candidate = FirstBindingFile;
        foreach (var entry in saved)
        {
            while (taken.Contains(candidate)) candidate++;
            if (candidate > 0xFF) Unexpected();
            moved[entry.File] = candidate++;
        }
        int link = 0xFFFF;
        foreach (var entry in saved)
        {
            var file = (byte[])contents[entry.File].Clone();
            bool bindings = IsBindings(backupDirectory, entry);
            if (bindings)
                for (int at = KeyBindings.HeaderLength; at + KeyBindings.RecordLength <= file.Length; at += KeyBindings.RecordLength)
                    if (file[at + 3] == 0x00 && file[at + 7] == 0x00 && moved.ContainsKey(file[at + 8])) file[at + 8] = (byte)moved[file[at + 8]];
            int number;
            directory = WithEntry(directory, OnboardEntry.Read(directory), backupDirectory[entry.At + 3] & 0xF0, moved[entry.File], file, out number);
            if (bindings) link = number;
            keyFiles[moved[entry.File]] = file;
        }
        profile[BindingsLinkAt] = (byte)(link >> 8);
        profile[BindingsLinkAt + 1] = (byte)link;
        FixChecksum(directory);
        return directory;
    }

    // ---- G HUB's key bindings, a 0x1B05 file the directory lists (docs/G515.md) ----

    // The profile's bytes 93-94: `00 <number>` of the directory's 0x1B05 entry, FF FF with none (G HUB with no key bound, and the factory
    // profile; docs/G515.md).
    const int BindingsLinkAt = 93;
    // The first file id G HUB used for key bindings and macros; it takes the lowest free one from there (0x0009, 0x000A, 0x000B seen).
    const int FirstBindingFile = 0x0009;
    // An entry's length: its low 12 bits (its byte 3's high bits are flags: 40 the bindings, 00 the macros).
    const int MaxFileLength = 0xFFF;

    static int FreeFile(List<OnboardEntry> entries)
    {
        int file = Enumerable.Range(FirstBindingFile, 0x100 - FirstBindingFile).FirstOrDefault(candidate => entries.All(entry => entry.File != candidate));
        if (file == 0) Unexpected();
        return file;
    }

    static void SetLength(byte[] directory, int at, int length)
    {
        directory[at + 3] = (byte)(directory[at + 3] & 0xF0 | length >> 8);
        directory[at + 4] = (byte)length;
    }

    static void FixChecksum(byte[] directory) { Put32(directory, DirChecksumAt, Crc32(directory.Skip(DirHeaderAt).ToArray())); }

    // A new 0x1B05 entry before the directory's FF: number one past the highest, flags 40 for the bindings, 00 for the macros.
    static byte[] WithEntry(byte[] directory, List<OnboardEntry> entries, int flags, int file, byte[] data, out int number)
    {
        number = entries.Max(entry => entry.Number) + 1;
        var entryBytes = new byte[] { (byte)number, 0x1B, 0x05, (byte)(flags | data.Length >> 8), (byte)data.Length, 0, 0, 0, 0, (byte)file };
        Put32(entryBytes, 5, Crc32(data));
        int end = 5 + 10 * entries.Count;
        var changed = directory.Take(end).Concat(entryBytes).Concat(directory.Skip(end)).ToArray();
        changed[4]++;
        return changed;
    }

    // Entry is null when the directory lists no key bindings: Data is then an empty file. Macros: the other 0x1B05 files (the macros,
    // flag 00 where the bindings' is 40), by file, those whose CRC32 checks.
    public class BindingFile
    {
        public byte[] Directory, Profile, Data;
        public OnboardEntry Entry;
        public Dictionary<int, byte[]> Macros = new Dictionary<int, byte[]>();
    }

    static bool IsBindings(byte[] directory, OnboardEntry entry) { return (directory[entry.At + 3] & 0xF0) == 0x40; }

    // The directory, the profile and the directory's one 0x1B05 entry and its file, each checked against the CRC32 its entry lists, and
    // the profile's link to the entry; null when there is no user directory (nothing saved yet). A link to no entry, or FF FF beside a
    // bindings entry, is a save that stopped between the profile and the directory (once the profile's CRC32 is mended by a restore):
    // read, and the next save sets it.
    public static BindingFile ReadBindings(Hidpp hidpp)
    {
        var directory = ReadDirectory(hidpp);
        if (directory == null) return null;
        var profileEntry = ProfileEntry(directory);
        if (profileEntry == null)
            throw new RefusedException("The keyboard's list of files isn't laid out the way G-Lite expects, not touching it");
        var profile = ReadFile(hidpp, UserProfileFile, ProfileLength);
        if (profile == null || !ValidProfile(profile) || Crc32(profile) != profileEntry.Checksum)
            throw new RefusedException("The keyboard's profile doesn't match its list of files, not touching its key bindings");
        var all = OnboardEntry.Read(directory).Where(entry => entry.Feature == 0x1B05).ToList();
        var entries = all.Where(entry => IsBindings(directory, entry)).ToList();
        int link = profile[BindingsLinkAt] << 8 | profile[BindingsLinkAt + 1];
        var found = new BindingFile { Directory = directory, Profile = profile, Data = KeyBindings.File(new byte[0][]) };
        foreach (var macro in all.Where(entry => !IsBindings(directory, entry)))
        {
            var macroData = ReadFile(hidpp, macro.File, macro.Length);
            if (macroData != null && Crc32(macroData) == macro.Checksum) found.Macros[macro.File] = macroData;
        }
        bool linkStale = link == 0xFFFF || OnboardEntry.Read(directory).All(entry => entry.Number != link);
        if (entries.Count == 0)
        {
            if (!linkStale) throw new RefusedException("The keyboard's profile points to key bindings it doesn't list, not touching them");
            return found;
        }
        var listed = entries[0];
        if (entries.Count > 1 || listed.File < FirstBindingFile || listed.Length < 2 || link != listed.Number && !linkStale)
            throw new RefusedException("The keyboard's key bindings aren't laid out the way G-Lite expects, not touching them");
        var data = ReadFile(hidpp, listed.File, listed.Length);
        if (data == null || Crc32(data) != listed.Checksum)
            throw new RefusedException("The keyboard's key bindings don't match its list of files, not touching them");
        found.Entry = listed;
        found.Data = data;
        return found;
    }

    // As G HUB leaves them (docs/G515.md): the bindings in a file the directory doesn't list (the lowest free from 0x0009), so the one
    // it lists stays whole until the directory moves to the new one; the first ones with a new entry, the profile pointing to it; none,
    // no entry and the profile's link FF FF. An entry keeps its number, so the profile changes only with the first and the last
    // binding. Then the profile's CRC32 and the directory's, and the profile runs so the keyboard reads them again.
    public static void StoreBindings(Hidpp hidpp, BindingFile read, byte[] data)
    {
        if (data.Length < 2 || data.Length > MaxFileLength) throw new RefusedException("Too many key bindings");
        bool none = KeyBindings.Records(data).Count == 0;
        var directory = (byte[])read.Directory.Clone();
        var profile = (byte[])read.Profile.Clone();
        var entries = OnboardEntry.Read(directory);
        int file = -1, number = -1;
        if (none)
        {
            if (read.Entry != null)
            {
                directory = directory.Take(read.Entry.At).Concat(directory.Skip(read.Entry.At + 10)).ToArray();
                directory[4]--;
            }
        }
        else
        {
            file = FreeFile(entries);
            if (read.Entry == null) directory = WithEntry(directory, entries, 0x40, file, data, out number);
            else
            {
                number = read.Entry.Number;
                directory[read.Entry.At + 9] = (byte)file;
                SetLength(directory, read.Entry.At, data.Length);
                Put32(directory, read.Entry.At + 5, Crc32(data));
            }
        }
        profile[BindingsLinkAt] = (byte)(none ? 0xFF : 0x00);
        profile[BindingsLinkAt + 1] = (byte)(none ? 0xFF : number);
        if (none && read.Entry == null && profile.SequenceEqual(read.Profile)) return;
        FixChecksum(directory);
        directory = WithChecksum(directory, ProfileEntry(directory) ?? Unexpected(), profile);
        if (file >= 0) SaveFile(hidpp, file, data, Crc32(data));
        if (!profile.SequenceEqual(read.Profile)) SaveFile(hidpp, UserProfileFile, profile, Crc32(profile));
        SaveFile(hidpp, UserDirFile, directory, Crc32(directory.Skip(DirHeaderAt).ToArray()));
        Select(hidpp, ProfileEntry(directory).Number, ProfileLength, Crc32(profile));
    }

    static OnboardEntry Unexpected() { throw new RefusedException("The key bindings' new list of files didn't check, not writing it"); }

    // The keys by slot, the control index (KeyBindings.Slots): a new macro (Macros.IsNew) goes at the end of the macro file, the
    // directory's 0x1B05 entry of flags 00, made when there is none, and its key then points to it (`00 <file> <offset BE16>`, as G
    // HUB places them back to back, docs/G515.md); keys is changed so. The file is written over in place, as G HUB does, which keeps
    // its listed bytes as they were: a save that stops before the directory leaves the list, read at its length, as it was. Then the bindings (StoreBindings), a key unchanged since the
    // read (keysWere) keeping its record. Everything it changes is backed up first.
    public static void StoreKeys(Hidpp hidpp, byte[][] keys, byte[][] keysWere, Action<Dictionary<string, byte[]>> backup)
    {
        var read = ReadBindings(hidpp);
        if (read == null) throw new RefusedException("Save to the keyboard once first: the key bindings go with its profile");
        backup(WithKeyFiles(hidpp, Read(hidpp)));
        var recordsRead = KeyBindings.Records(read.Data);
        var newSlots = Enumerable.Range(0, keys.Length).Where(slot => Macros.IsNew(keys[slot])).ToList();
        if (newSlots.Count > 0)
        {
            var directory = (byte[])read.Directory.Clone();
            var entries = OnboardEntry.Read(directory);
            var macroEntries = entries.Where(entry => entry.Feature == 0x1B05 && !IsBindings(directory, entry)).ToList();
            if (macroEntries.Count > 1) throw new RefusedException("The keyboard lists more than one macro file, not adding to them");
            var macroEntry = macroEntries.FirstOrDefault();
            if (macroEntry != null && (!read.Macros.ContainsKey(macroEntry.File) || macroEntry.File < FirstBindingFile
                || read.Entry != null && macroEntry.File == read.Entry.File))
                throw new RefusedException("The keyboard's macros don't match its list of files, not adding to them");
            var data = macroEntry == null ? new List<byte>() : read.Macros[macroEntry.File].ToList();
            int file = macroEntry != null ? macroEntry.File : FreeFile(entries);
            var placed = new Dictionary<string, int>();
            foreach (int slot in newSlots)
            {
                var body = Macros.NewBody(keys[slot]);
                // As Macros.Place: two of the list with the same steps each get their own place, which MacroList tells apart.
                string bodyKey = Macros.NewNumber(keys[slot]) + ":" + Macros.Key(body);
                int offset;
                if (!placed.TryGetValue(bodyKey, out offset)) { offset = data.Count; data.AddRange(body); placed[bodyKey] = offset; }
                keys[slot] = new byte[] { 0x00, (byte)file, (byte)(offset >> 8), (byte)offset };
            }
            if (data.Count > MaxFileLength) throw new RefusedException("Not enough room on the keyboard for these macros");
            var macroData = data.ToArray();
            if (macroEntry != null)
            {
                SetLength(directory, macroEntry.At, macroData.Length);
                Put32(directory, macroEntry.At + 5, Crc32(macroData));
            }
            else
            {
                int number;
                directory = WithEntry(directory, entries, 0x00, file, macroData, out number);
            }
            FixChecksum(directory);
            SaveFile(hidpp, file, macroData, Crc32(macroData));
            var macros = new Dictionary<int, byte[]>(read.Macros);
            macros[file] = macroData;
            read = new BindingFile
            {
                Directory = directory, Profile = read.Profile, Data = read.Data, Macros = macros,
                Entry = OnboardEntry.Read(directory).FirstOrDefault(entry => entry.Feature == 0x1B05 && IsBindings(directory, entry))
            };
        }
        StoreBindings(hidpp, read, KeyBindings.File(KeyBindings.FromSlots(keys, keysWere, recordsRead)));
    }

    // The macros the keys point to, by Macros.Key: their steps from the macro files read.
    public static Dictionary<string, byte[]> MacrosOf(BindingFile read, byte[][] keys)
    {
        var bodies = new Dictionary<string, byte[]>();
        foreach (var binding in keys.Where(Macros.IsMacro))
        {
            byte[] data;
            if (!read.Macros.TryGetValue(binding[1], out data)) continue;
            // Macros.Steps reads a sector, whose last two bytes are its CRC.
            var steps = Macros.Steps(file => file == binding[1] ? data.Concat(new byte[] { 0xFF, 0xFF }).ToArray() : null, binding[1],
                binding[2] << 8 | binding[3]);
            if (steps != null) bodies[Macros.Key(binding)] = Macros.Body(steps);
        }
        return bodies;
    }

    // The directory, the profile and every 0x1B05 file the directory lists, as read and by file as "0009", for a backup; null with no
    // user directory.
    public static Dictionary<string, byte[]> KeyFiles(Hidpp hidpp)
    {
        var directory = ReadDirectory(hidpp);
        if (directory == null) return null;
        var files = new Dictionary<string, byte[]> { { "0000", directory } };
        var profile = ReadFile(hidpp, UserProfileFile, ProfileLength);
        if (profile != null) files["0008"] = profile;
        foreach (var entry in OnboardEntry.Read(directory).Where(entry => entry.Feature == 0x1B05 && entry.File >= FirstBindingFile))
        {
            var data = ReadFile(hidpp, entry.File, entry.Length);
            if (data != null) files[entry.File.ToString("X4")] = data;
        }
        return files;
    }

    // The keyboard's onboard memory as it came: the factory profile whole in 0x0008, and a directory built from the factory one that
    // lists only it, so key bindings G HUB saved (its 0x1B05 entry) are dropped too. Only the factory files are needed, so a user
    // directory G-Lite doesn't know is reset as well.
    public static void FactoryReset(Hidpp hidpp)
    {
        var now = Read(hidpp);
        if (!ValidProfile(now.FactoryProfile) || !ValidDir(now.FactoryDir))
            throw new RefusedException("Unknown onboard profile layout, not touching it");
        var profile = (byte[])now.FactoryProfile.Clone();
        WriteFiles(hidpp, now, profile, BuildDirectory(now.FactoryDir, profile));
    }

    static void WriteFiles(Hidpp hidpp, Files now, byte[] profile, byte[] directory)
    {
        if (now.UserProfile == null || !profile.SequenceEqual(now.UserProfile)) SaveFile(hidpp, UserProfileFile, profile, Crc32(profile));
        if (now.UserDir == null || !directory.SequenceEqual(now.UserDir))
            SaveFile(hidpp, UserDirFile, directory, Crc32(directory.Skip(DirHeaderAt).ToArray()));
        Select(hidpp, ProfileEntry(directory).Number, ProfileLength, Crc32(profile));
    }

    // Runs a directory entry: fn 9 `81 01 01 00 <entry> <length BE16> <CRC32>`, with the CRC its entry lists, then the state (fn 6 `00`)
    // names the entry (docs/G915X.md). The keyboard's own lighting comes back with it.
    public static void Select(Hidpp hidpp, int entry, int length, uint checksum)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8071), 5, 0x01, 0x00, 0x00);
        byte feature = hidpp.FeatureIndex(0x8101);
        hidpp.Call(feature, 6, 0x0B);
        var config = new byte[] { 0x81, 0x01, 0x01, 0x00, (byte)entry, (byte)(length >> 8), (byte)length, 0, 0, 0, 0 };
        Put32(config, 7, checksum);
        hidpp.Call(feature, 9, config);
        var reply = hidpp.Call(feature, 6, 0x00);
        if ((reply[0] & 1) == 0 || reply[1] != 0 || reply[2] != entry)
            throw new IOException(string.Format("Unexpected state {0:x2} {1:x2} {2:x2} after activating", reply[0], reply[1], reply[2]));
    }

    // The user directory, whole: 16 bytes hold one entry, so a directory that counts more is read again at its entries' length (5 + 10
    // bytes an entry), then with the FF that ends the G515's (6 +) when its CRC32 doesn't check without it. The entries first: a read
    // longer than the file may be refused or not answered, and that one is only tried.
    public static byte[] ReadDirectory(Hidpp hidpp)
    {
        var head = ReadFile(hidpp, UserDirFile, 16);
        if (head == null || head[4] < 2 || head[4] > 24) return head;
        var entries = ReadFile(hidpp, UserDirFile, 5 + 10 * head[4]);
        if (entries == null || ValidDirectory(entries)) return entries ?? head;
        try
        {
            var withEnd = ReadFile(hidpp, UserDirFile, 6 + 10 * head[4]);
            if (ValidDirectory(withEnd)) return withEnd;
        }
        catch (HidppError) { }
        catch (TimeoutException) { }
        return entries;
    }

    // A directory whose CRC32 (big-endian, at 0) is over the rest, as the G515's: it was read whole, and as G-Lite expects.
    public static bool ValidDirectory(byte[] directory)
    {
        return directory != null && directory.Length >= 16 && Crc32(directory.Skip(4).ToArray()) == Get32(directory, 0);
    }

    // ---- the profile the keyboard runs, among several ----

    // A G515 RAPID TKL profile (0x6D bytes; docs/G515-RAPID.md): the G515's layout for its first 99 bytes (idle and sleep times, FFFF
    // on this wired keyboard, the name, the four light records from 0x1E, the record choice at 0x4A), then 10 bytes that look like
    // its analog settings. A save changes the records and the choice only.
    public const int RapidLength = 0x6D;
    // A G915 X profile: the G515's 99 bytes, as the full size's report (#33) reads its three (docs/G915X.md).
    public const int G515Length = ProfileLength;

    public class RunningProfile { public OnboardEntry Entry; public byte[] Directory, Profile; }

    // The profile the keyboard runs, read and checked before anything is written: the directory's CRC32, the entry (a profile of
    // length bytes, in user storage, its file listed once), the profile's CRC32 against the entry's. expected is the entry the
    // screen shows (0 when none): a keyboard that switched since is refused, and one whose state names none only with one profile.
    // repairWith: a backup's profile that may replace one that doesn't match its entry, when it matches the entry itself (a save
    // that stopped after writing the profile, before the directory).
    public static RunningProfile ReadRunning(Hidpp hidpp, int expected, int length, byte[] repairWith = null)
    {
        int now = KeyboardCalls.RunningFile(hidpp);
        if (now != 0 && expected != 0 && now != expected)
            throw new RefusedException("The keyboard switched profiles: read it again before saving");
        var directory = ReadDirectory(hidpp);
        if (!ValidDirectory(directory))
            throw new RefusedException("The keyboard's list of profiles isn't laid out the way G-Lite expects, not touching it");
        var entries = OnboardEntry.Read(directory);
        var profiles = entries.Where(entry => entry.IsProfile).ToList();
        if (now == 0 && profiles.Count == 1) now = profiles[0].Number;
        if (now == 0) throw new RefusedException("The keyboard doesn't say which profile it runs, not touching it");
        var running = profiles.FirstOrDefault(entry => entry.Number == now);
        if (running == null || running.Length != length || running.File == 0
            || entries.Count(entry => entry.File == running.File) != 1)
            throw new RefusedException("The keyboard's profile isn't laid out the way G-Lite expects, not touching it");
        var profile = ReadFile(hidpp, running.File, running.Length);
        bool repairing = repairWith != null && Crc32(repairWith) == running.Checksum;
        if (profile == null || (Crc32(profile) != running.Checksum && !repairing))
            throw new RefusedException("The keyboard's profile doesn't match its list, so a save may have stopped halfway."
                + " Restore the last backup from Backups.");
        return new RunningProfile { Entry = running, Directory = directory, Profile = profile };
    }

    // The idle and sleep times stay as read: the keyboard has none to set.
    public static byte[] BuildRapid(byte[] profile, Lighting lighting)
    {
        var built = BuildProfile(profile, lighting);
        Array.Copy(profile, IdleAt, built, IdleAt, 4);
        return built;
    }

    // Writes the profile into the running entry's file, then the directory with only that entry's CRC32 and its own changed, then
    // runs it: the other files (profiles, analog settings) aren't touched.
    public static void StoreRunning(Hidpp hidpp, RunningProfile running, byte[] profile)
    {
        var directory = WithChecksum(running.Directory, running.Entry, profile);
        if (!profile.SequenceEqual(running.Profile)) SaveFile(hidpp, running.Entry.File, profile, Crc32(profile));
        if (!directory.SequenceEqual(running.Directory)) SaveFile(hidpp, UserDirFile, directory, Crc32(directory.Skip(4).ToArray()));
        Select(hidpp, running.Entry.Number, running.Entry.Length, Crc32(profile));
    }

    // The profile's idle and sleep times set at once with 0x8071 fn 7 `01 00 00 <power-save s BE16> <off s BE16>`: OpenGHub found
    // them taken live on a G915 X, kept until a power cycle (docs/G915X.md), so they don't wait on the keyboard reading the profile.
    // Not sent when either is 0 or FFFF: live, FFFF would be 18 hours rather than never.
    public static void SetIdleTimes(Hidpp hidpp, byte[] profile)
    {
        int idle = ReadUInt16BigEndian(profile, IdleAt), sleep = ReadUInt16BigEndian(profile, SleepAt);
        if (idle == 0 || idle == 0xFFFF || sleep == 0 || sleep == 0xFFFF) return;
        hidpp.Call(hidpp.FeatureIndex(0x8071), 7, 0x01, 0x00, 0x00,
            profile[IdleAt], profile[IdleAt + 1], profile[SleepAt], profile[SleepAt + 1]);
    }
}

static class G915Lighting
{
    static readonly Dictionary<byte, byte[]> Alike = new Dictionary<byte, byte[]>
    {
        { 0x00, new byte[] { 0x00 } },
        { 0x01, new byte[] { 0x01 } },
        { 0x0A, new byte[] { 0x0A } },
        { 0x15, new byte[] { 0x15, 0x03 } },
        { 0x16, new byte[] { 0x16, 0x04 } },
        { 0x17, new byte[] { 0x17, 0x0B } },
    };

    static readonly Dictionary<byte, byte> Instead = new Dictionary<byte, byte> { { 0x16, 0x15 }, { 0x17, 0x01 } };

    public static List<byte[]> Clusters(Hidpp hidpp)
    {
        bool verticalWave;
        return Clusters(hidpp, out verticalWave);
    }

    // verticalWave: a Wave (0x0016) lists a vertical direction among its capabilities (bytes 4-5): 0x0040 vertical (direction 2,
    // Down) or 0x0800 reverse vertical (7, Up), per Logitech's x8071 spec as PeriHub reads it. The G815 lists both and goes up and
    // down (tried); the G515, G915 TKL and G512 X 75 list them too (their reports: DC E1); the G213 and G560 don't.
    public static List<byte[]> Clusters(Hidpp hidpp, out bool verticalWave)
    {
        byte feature = hidpp.FeatureIndex(0x8071);
        var all = new List<byte[]>();
        verticalWave = false;
        for (int cluster = 0; cluster < 8; cluster++)
        {
            var ids = new List<byte>();
            for (int effectIndex = 0; effectIndex < 32; effectIndex++)
            {
                byte[] info;
                try { info = hidpp.CallUnlogged(feature, 0, (byte)cluster, (byte)effectIndex, 0); }
                catch (HidppError) { break; }
                ids.Add(info[3]);
                if (info[2] == 0x00 && info[3] == 0x16 && ((info[4] << 8 | info[5]) & 0x0840) != 0) verticalWave = true;
            }
            if (ids.Count == 0) break;
            all.Add(ids.ToArray());
        }
        if (all.Count == 0) throw new NotSupportedException("The keyboard lists no lighting effects");
        return all;
    }

    public static int Keys(List<byte[]> clusters)
    {
        int largestIndex = 0;
        for (int cluster = 1; cluster < clusters.Count; cluster++)
            if (clusters[cluster].Length > clusters[largestIndex].Length) largestIndex = cluster;
        return largestIndex;
    }

    public static int Pick(byte want, byte[] has, bool loose)
    {
        while (true)
        {
            byte[] ids;
            if (Alike.TryGetValue(want, out ids))
                foreach (var id in ids)
                {
                    int index = Array.IndexOf(has, id);
                    if (index >= 0) return index;
                }
            if (!loose || !Instead.TryGetValue(want, out want)) return -1;
        }
    }

    public static byte[] Encode(byte id, Lighting lighting)
    {
        var parameters = new byte[10];
        // 0 shows as 100 on the G815, so the slider's 0 is sent as 1.
        int color = lighting.Color, intensity = Math.Max(1, Math.Min(100, lighting.Intensity));
        switch (id)
        {
            case 0x03:
                parameters[5] = (byte)(lighting.Period >> 8); parameters[6] = (byte)lighting.Period; parameters[7] = (byte)intensity;
                return parameters;
            case 0x04:
                parameters[6] = (byte)lighting.Period; parameters[7] = (byte)lighting.Direction; parameters[8] = (byte)intensity;
                parameters[9] = (byte)(lighting.Period >> 8);
                return parameters;
            case 0x0A:
                parameters[0] = (byte)(color >> 16); parameters[1] = (byte)(color >> 8); parameters[2] = (byte)color;
                parameters[3] = (byte)(lighting.Period >> 8); parameters[4] = (byte)lighting.Period; parameters[6] = (byte)intensity;
                return parameters;
            case 0x0B:
                parameters[0] = (byte)(color >> 16); parameters[1] = (byte)(color >> 8); parameters[2] = (byte)color;
                parameters[4] = (byte)(lighting.Period >> 8); parameters[5] = (byte)lighting.Period;
                return parameters;
        }
        var copy = lighting.Clone();
        copy.Effect = id;
        return G515Profile.Encode(copy, 100);
    }

    // The G915 TKL turns itself off after its timeout even while G-Lite holds the power modes, and wakes in mode 3 (off) on its own
    // lighting, ignoring effects until fn 8 sets full power again (tested on a real keyboard).
    public static void Claim(Hidpp hidpp)
    {
        byte feature = hidpp.FeatureIndex(0x8071);
        hidpp.Call(feature, 5, 0x01, 0x03, 0x04);
        try { hidpp.Call(feature, 8, 0x01, 0x01, 0x00); } catch (HidppError) { }
    }

    public static void Release(Hidpp hidpp) { hidpp.Call(hidpp.FeatureIndex(0x8071), 5, 0x01, 0x00, 0x00); }

    // The onboard profile, format 4, from a G915 TKL's report (docs/G815-G915.md): power save and off after (seconds, little-endian), then four
    // 11-byte lighting records: one per cluster, then the same dimmed for power save. The CRC is in the last two bytes, as on the mice.
    const int PowerSaveAt = 0x1C, OffAt = 0x1E, IdleTimesLength = 4, RecordsAt = 0xD0, RecordLength = 11, RecordsLength = 4 * RecordLength;

    // The enabled profiles' sectors, from the directory (sector 0000: `00 <sector> <enabled> FF` each, then FF FF), and the one
    // running (fn 4). Sector N is the key MN (docs/on-board-memory.md). Empty when the keyboard isn't in onboard mode.
    public static List<int> Slots(Hidpp hidpp, out int running, out bool onboard)
    {
        byte feature = hidpp.FeatureIndex(0x8100);
        running = 0;
        var slots = new List<int>();
        onboard = hidpp.Call(feature, 2)[0] == 1;
        if (!onboard) return slots;
        var current = hidpp.Call(feature, 4);
        running = current[0] << 8 | current[1];
        for (int offset = 0; offset < 64; offset += 16)
        {
            var chunk = hidpp.Call(feature, 5, 0, 0, 0, (byte)offset);
            for (int at = 0; at < 16; at += 4)
            {
                if (chunk[at] == 0xFF) return slots;
                int sector = chunk[at] << 8 | chunk[at + 1];
                if (chunk[at + 2] != 0 && sector > 0 && sector < 0x100) slots.Add(sector);
            }
        }
        return slots;
    }

    public static byte[] ReadProfile(Hidpp hidpp, out int sector)
    {
        int buttons;
        return ReadProfile(hidpp, out sector, out buttons);
    }

    // buttons: the profile's button slots, from 0x8100 fn 0 byte 5 (8 on the G815: G1-G5 and M1-M3; 15 on the G915 TKL).
    public static byte[] ReadProfile(Hidpp hidpp, out int sector, out int buttons)
    {
        byte feature = hidpp.FeatureIndex(0x8100);
        if (hidpp.Call(feature, 2)[0] != 1) throw new RefusedException("The keyboard isn't on its onboard profiles");
        var info = hidpp.Call(feature, 0);
        buttons = info[5];
        int size = info[7] << 8 | info[8];
        if (info[1] != 4 || size < RecordsAt + RecordsLength + 2 || size > 0x1000)
            throw new RefusedException("Saving isn't supported on this keyboard (profile format " + info[1] + ")");
        var current = hidpp.Call(feature, 4);
        sector = current[0] << 8 | current[1];
        if (sector == 0 || sector >= 0x100) throw new RefusedException("The keyboard runs a factory profile");
        var profile = MouseProtocol.ReadSector(hidpp, sector, size);
        if (!MouseProtocol.Valid(profile)) throw new RefusedException("The keyboard's profile has a bad checksum");
        return profile;
    }

    // Returns null when the keys hold an effect this app doesn't know. The intensity is read only when the screen shows it (else
    // G-Lite sends 100); G HUB saves 0, which shows as 100.
    public static Lighting Decode(byte[] profile, int keys, bool intensity = false)
    {
        var record = profile.Skip(RecordsAt + RecordLength * keys).Take(RecordLength).ToArray();
        var lighting = new Lighting
        {
            Idle = profile[PowerSaveAt] | profile[PowerSaveAt + 1] << 8, Sleep = profile[OffAt] | profile[OffAt + 1] << 8,
            Color = record[1] << 16 | record[2] << 8 | record[3]
        };
        switch (record[0])
        {
            case 0x00: lighting.Effect = 0x00; break;
            case 0x01: lighting.Effect = 0x01; break;
            case 0x0A: lighting.Effect = 0x0A; lighting.Period = record[4] << 8 | record[5]; break;
            case 0x03: lighting.Effect = 0x15; lighting.Period = record[6] << 8 | record[7]; break;
            case 0x04: lighting.Effect = 0x16; lighting.Period = record[10] << 8 | record[7]; lighting.Direction = record[8]; break;
            case 0x0B: lighting.Effect = 0x17; lighting.Period = record[5] << 8 | record[6]; break;
            default: return null;
        }
        if (lighting.Effect != 0x01 && lighting.Effect != 0x0A && lighting.Effect != 0x17) lighting.Color = 0xFFFFFF;
        bool hasIntensity = record[0] == 0x03 || record[0] == 0x04 || record[0] == 0x0A;
        if (intensity && hasIntensity && Level(record) > 0) lighting.Intensity = Math.Min(100, Level(record));
        var dim = profile.Skip(RecordsAt + RecordLength * (2 + keys)).Take(RecordLength).ToArray();
        lighting.Dim = dim[0] == record[0] && Level(record) > 0 ? Math.Min(100, Level(dim) * 100 / Level(record)) : 50;
        return lighting;
    }

    static int Level(byte[] record)
    {
        switch (record[0])
        {
            case 0x03: return record[8];
            case 0x04:
            case 0x15:
            case 0x16: return record[9];
            case 0x0A: return record[7];
            default: return Math.Max(record[1], Math.Max(record[2], record[3]));
        }
    }

    // The dimmed records keep the colour and lower the intensity, as the keyboard's own profiles do, to percent of the normal one;
    // Static and Ripple have no intensity, so their colour is scaled.
    public static byte[] Dimmed(byte id, byte[] parameters, int percent)
    {
        parameters = (byte[])parameters.Clone();
        switch (id)
        {
            case 0x03: parameters[7] = (byte)Math.Max(1, parameters[7] * percent / 100); break;
            case 0x04: parameters[8] = (byte)Math.Max(1, parameters[8] * percent / 100); break;
            case 0x0A: parameters[6] = (byte)Math.Max(1, parameters[6] * percent / 100); break;
            // The configurable cycle and wave (21, 22 in OMM's table): saturation at 1, intensity at 8.
            case 0x15:
            case 0x16: parameters[8] = (byte)Math.Max(1, parameters[8] * percent / 100); break;
            default: for (int i = 0; i < 3; i++) parameters[i] = (byte)(parameters[i] * percent / 100); break;
        }
        return parameters;
    }

    // The G keys are the profile's first buttons, 4 bytes each from 0x20, in the mice's format (Bindings); M1-M3 follow them
    // (docs/G815-G915.md).
    const int ButtonsAt = 0x20;

    public static byte[][] ReadButtons(byte[] profile, int count)
    {
        return Enumerable.Range(0, count).Select(i => profile.Skip(ButtonsAt + 4 * i).Take(4).ToArray()).ToArray();
    }

    // Only the buttons that differ from were (null: all), so a change made elsewhere since the read, to another key, stays.
    public static byte[] WithButtons(byte[] profile, byte[][] buttons, byte[][] were = null)
    {
        var built = (byte[])profile.Clone();
        for (int i = 0; i < buttons.Length; i++)
            if (were == null || i >= were.Length || !buttons[i].SequenceEqual(were[i])) buttons[i].CopyTo(built, ButtonsAt + 4 * i);
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    public static byte[] Build(byte[] profile, List<byte[]> clusters, Lighting lighting, Lighting others, bool idleTimes)
    {
        if (clusters.Count != 2)
            throw new RefusedException("Saving isn't supported on this keyboard (" + clusters.Count + " lighting clusters)");
        if (idleTimes && (lighting.Idle <= 0 || lighting.Sleep <= 0))
            throw new RefusedException("This keyboard can't keep its lighting on forever: 0 dims and turns it off at once");
        var built = (byte[])profile.Clone();
        int keys = Keys(clusters);
        for (int cluster = 0; cluster < 2; cluster++)
        {
            var light = cluster == keys || others == null ? lighting : others;
            int effectIndex = Pick(light.Effect, clusters[cluster], cluster != keys);
            if (effectIndex < 0) throw new RefusedException("This keyboard doesn't have that effect");
            byte id = clusters[cluster][effectIndex];
            var parameters = Encode(id, light);
            int recordAt = RecordsAt + RecordLength * cluster, dimAt = RecordsAt + RecordLength * (2 + cluster);
            built[recordAt] = id;
            parameters.CopyTo(built, recordAt + 1);
            built[dimAt] = id;
            Dimmed(id, parameters, idleTimes ? lighting.Dim : 100).CopyTo(built, dimAt + 1);
        }
        if (idleTimes)
        {
            built[PowerSaveAt] = (byte)lighting.Idle; built[PowerSaveAt + 1] = (byte)(lighting.Idle >> 8);
            built[OffAt] = (byte)lighting.Sleep; built[OffAt + 1] = (byte)(lighting.Sleep >> 8);
        }
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    // The profile with its first count buttons (the G keys) as its factory copy has them; the rest stays.
    public static byte[] FactoryButtons(Hidpp hidpp, int sector, byte[] profile, int count)
    {
        return WithButtons(profile, ReadFactoryButtons(hidpp, sector, profile.Length, count));
    }

    public static byte[][] ReadFactoryButtons(Hidpp hidpp, int sector, int size, int count)
    {
        var buttons = ReadButtons(MouseProtocol.ReadSector(hidpp, 0x100 + sector, size), count);
        if (buttons.Any(binding => binding.All(value => value == 0xFF)))
            throw new RefusedException("Couldn't read the keyboard's factory G keys");
        return buttons;
    }

    // Macro format 1 (0x8100 fn 0 byte 2), as on the mice, with more than the directory's sector and one profile (byte 6).
    public static bool TakesMacros(Hidpp hidpp)
    {
        var info = hidpp.Call(hidpp.FeatureIndex(0x8100), 0);
        return info[2] == 1 && info[6] > 2;
    }

    // The sectors free for new macros: those no profile of the directory nor its macros use, in either layer (G1-G5 at 0x20, G-shift
    // at 0x60, where G HUB puts a second copy of each macro, docs/G815-G915.md), as on a mouse of format 4.
    public static List<int> FreeMacroSectors(Hidpp hidpp, int sector, byte[] profile, IEnumerable<byte[]> kept = null)
    {
        var info = hidpp.Call(hidpp.FeatureIndex(0x8100), 0);
        if (info[2] != 1) throw new RefusedException("This keyboard can't save macros");
        return MouseProtocol.FreeSectors(hidpp, sector, profile.Length, info[6], false, profile, kept);
    }

    // Writes the new macros among buttons to free sectors, after backup gets those sectors as they were, and puts pointers to them
    // in buttons' place: before the profile that points to them is written, as on a mouse.
    public static void PlaceMacros(Hidpp hidpp, int sector, byte[] profile, byte[][] buttons, Action<Dictionary<string, byte[]>> backup)
    {
        if (!buttons.Any(Macros.IsNew)) return;
        MouseProtocol.WriteMacros(hidpp, FreeMacroSectors(hidpp, sector, profile, buttons), profile.Length, buttons, backup);
    }

    // The lighting and idle times of the factory copy of the profile at `sector` (0101 for 0001 on the G915 TKL), into a copy of
    // `profile`. Only those: a whole factory profile would drop what else the user changed, like G-shift macros.
    public static byte[] FactoryLighting(Hidpp hidpp, int sector, byte[] profile)
    {
        var rom = MouseProtocol.ReadSector(hidpp, 0x100 + sector, profile.Length);
        if (rom.Skip(RecordsAt).Take(RecordsLength).All(value => value == 0xFF) || rom[PowerSaveAt] == 0xFF)
            throw new RefusedException("Couldn't read the keyboard's factory lighting");
        var built = (byte[])profile.Clone();
        Array.Copy(rom, PowerSaveAt, built, PowerSaveAt, IdleTimesLength);
        Array.Copy(rom, RecordsAt, built, RecordsAt, RecordsLength);
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    // Writes the profile (MouseProtocol.WriteSector refuses 0000 and the factory sectors, and reads it back), loads it again and gives
    // the lighting back, so the keyboard runs it, its power save included.
    // The G815 acks fn 3 for the profile it runs but keeps running its old copy, until an M key is pressed. Leaving onboard mode and
    // coming back (fn 1 02, then 01) makes it read the profile again, with a barely visible flash of the M key (tested on a real
    // G815). Loading another profile and coming back also works, but flashes the other profile's M key.
    public static void Store(Hidpp hidpp, int sector, byte[] profile, bool reloadThroughHostMode = false)
    {
        MouseProtocol.WriteSector(hidpp, sector, profile);
        byte feature = hidpp.FeatureIndex(0x8100);
        try { hidpp.Call(feature, 3, (byte)(sector >> 8), (byte)sector); }
        catch (HidppError) { }
        Release(hidpp);
        if (!reloadThroughHostMode) return;
        try { hidpp.Call(feature, 1, 0x02); }
        finally { hidpp.Call(feature, 1, 0x01); }
    }

    public static void Preview(Hidpp hidpp, List<byte[]> clusters, Lighting lighting, Lighting others = null)
    {
        byte feature = hidpp.FeatureIndex(0x8071);
        int keys = Keys(clusters);
        if (Pick(lighting.Effect, clusters[keys], false) < 0) throw new RefusedException("This keyboard doesn't have that effect");
        for (int cluster = 0; cluster < clusters.Count; cluster++)
        {
            var light = cluster == keys || others == null ? lighting : others;
            int effectIndex = Pick(light.Effect, clusters[cluster], cluster != keys);
            if (effectIndex < 0) continue;
            hidpp.Call(feature, 1, new byte[] { (byte)cluster, (byte)effectIndex }
                .Concat(Encode(clusters[cluster][effectIndex], light))
                .Concat(new byte[] { 0x01 })
                .ToArray());
        }
    }
}

// The keyboard screens' calls that aren't a lighting effect: its layout, battery, which onboard profile runs, whether it took its
// lighting back, and claiming it again without the full claim.
static class KeyboardCalls
{
    // 0x4540 fn 0 b0 (KeyLayout.IsIso).
    public static int LayoutCode(Hidpp hidpp) { return hidpp.Call(hidpp.FeatureIndex(0x4540), 0)[0]; }

    // 0x1004 fn 1: b0 the level, b2 charging.
    public static void Battery(Hidpp hidpp, out int level, out bool charging)
    {
        var reply = hidpp.CallUnlogged(hidpp.FeatureIndex(0x1004), 1);
        level = reply[0];
        charging = reply[2] != 0;
    }

    // 0x8100 fn 4: the onboard profile running, 0 for none; then host says whether fn 2 b0 isn't 1, the PC running the lighting.
    public static int RunningSector(Hidpp hidpp, out bool host)
    {
        byte feature = hidpp.FeatureIndex(0x8100);
        var reply = hidpp.CallUnlogged(feature, 4);
        int sector = reply[0] << 8 | reply[1];
        host = sector == 0 && hidpp.CallUnlogged(feature, 2)[0] != 1;
        return sector;
    }

    // 0x8100 fn 3: run that onboard profile.
    public static void RunSector(Hidpp hidpp, int sector) { hidpp.Call(hidpp.FeatureIndex(0x8100), 3, (byte)(sector >> 8), (byte)sector); }

    // A 0x8101 keyboard's profiles, from its directory, and the entry that runs (fn 6 `00`: `<mode> 00 <entry>`).
    public static List<OnboardEntry> ProfileFiles(Hidpp hidpp, out int running)
    {
        running = RunningFile(hidpp);
        return OnboardEntry.Read(G515Profile.ReadDirectory(hidpp)).Where(entry => entry.IsProfile).ToList();
    }

    public static int RunningFile(Hidpp hidpp) { return hidpp.Call(hidpp.FeatureIndex(0x8101), 6, 0x00)[2]; }

    public static void RunFile(Hidpp hidpp, OnboardEntry entry) { G515Profile.Select(hidpp, entry.Number, entry.Length, entry.Checksum); }

    // 0x8071 fn 5 00: b1 is 0 once the keyboard runs its own lighting again (docs/G815-G915.md).
    public static bool StillClaimed(Hidpp hidpp) { return hidpp.CallUnlogged(hidpp.FeatureIndex(0x8071), 5, 0x00)[1] != 0; }

    // Claimed before: the software-control calls alone, unlogged (0x8101 fn 6 05 with profiles, 0x8071 fn 5 01 03 04, and without
    // profiles 0x8071 fn 8 01 01 00, which some refuse).
    public static void ClaimAgain(Hidpp hidpp, bool profiles)
    {
        if (profiles) hidpp.CallUnlogged(hidpp.FeatureIndex(0x8101), 6, 0x05);
        hidpp.CallUnlogged(hidpp.FeatureIndex(0x8071), 5, 0x01, 0x03, 0x04);
        if (!profiles) try { hidpp.CallUnlogged(hidpp.FeatureIndex(0x8071), 8, 0x01, 0x01, 0x00); } catch (HidppError) { }
    }
}
