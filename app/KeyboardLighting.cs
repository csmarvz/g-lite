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

    // A file's number is a sector of 128 bytes, and a longer file covers the next ones too; user files go from 08 (the directory has
    // the first eight) to 7F (docs/research/keyboards.md, "0x8101's storage").
    public const int SectorLength = 0x80, FirstFile = 0x08, LastFile = 0x7F;

    static int Sectors(int length) { return Math.Max(1, (length + SectorLength - 1) / SectorLength); }

    // Whether length bytes at file run into none of the entries' files.
    public static bool Fits(IEnumerable<OnboardEntry> entries, int file, int length)
    {
        int end = file + Sectors(length);
        return end <= LastFile + 1 && entries.All(entry => end <= entry.File || entry.File + Sectors(entry.Length) <= file);
    }

    // The lowest file from first with room for length bytes, as G HUB picks them.
    public static int FreeFile(ICollection<OnboardEntry> entries, int first, int length)
    {
        int file = Enumerable.Range(first, LastFile + 1 - first).FirstOrDefault(candidate => Fits(entries, candidate, length));
        if (file == 0) throw new RefusedException("Not enough room left in the keyboard's memory");
        return file;
    }

    // An entry's ten bytes; flags: 40 or 00, above the length.
    public static byte[] Build(int number, int feature, int flags, int file, byte[] data)
    {
        var entry = new byte[]
        {
            (byte)number, (byte)(feature >> 8), (byte)feature, (byte)(flags | data.Length >> 8), (byte)data.Length, 0, 0, 0, 0, (byte)file
        };
        G515Profile.Put32(entry, 5, G515Profile.Crc32(data));
        return entry;
    }

    // The directory with the entry added after its last one, before its FF; its CRC32 left to the caller.
    public static byte[] Added(byte[] directory, byte[] entry)
    {
        int end = 5 + 10 * directory[4];
        var changed = directory.Take(end).Concat(entry).Concat(directory.Skip(end)).ToArray();
        changed[4]++;
        return changed;
    }

    // The directory without this entry, which can have moved since it was read; its CRC32 left to the caller.
    public static byte[] Removed(byte[] directory, OnboardEntry removed)
    {
        int at = Read(directory).First(entry => entry.Number == removed.Number && entry.Feature == removed.Feature).At;
        var changed = directory.Take(at).Concat(directory.Skip(at + 10)).ToArray();
        changed[4]--;
        return changed;
    }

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
                Length = (directory[at + 3] & 0x3F) << 8 | directory[at + 4],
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
    public const int UserDirFile = 0x0000, UserProfileFile = 0x0008, FactoryDirFile = 0x0100, FactoryProfileFile = 0x0101;

    // A profile file: `01 01`, the idle and sleep times in seconds (big-endian, FFFF for never), then four 11-byte lighting records: two
    // for the lighting, two for it dimmed. G HUB writes `00 01` and its name in bytes 6-29 (UTF-16 big endian, "PROFILE_NAM" on a
    // wired G515 TKL, docs/G515.md); a save keeps both. Each bit of the record choice picks the first of its pair (bit 0 the lighting, bit 1 the
    // dimmed); G-Lite writes the second of each and a choice of 0.
    public const int ProfileLength = 99, IdleAt = 2, SleepAt = 4, RecordsAt = 30, RecordLength = 11, RecordChoiceAt = 74;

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
        new EffectInfo { Id = PulsarPoint, Name = "Pulsar Point" },
    };

    // The G515's factory effect, G HUB's Pulsar Point: 0x8071 lists it for all the lights (cluster FF), not on the keys' cluster
    // (docs/reports/g515-40b4-20270101-2328.txt). Its parameters: two colours, two bytes (00 32 from G HUB, 00 00 in the factory profile), the intensity.
    public const byte PulsarPoint = 0x18;
    // The factory profile's (docs/G515.md), for a profile that doesn't hold Pulsar Point yet.
    static readonly byte[] FactoryPulsar = { 0xFF, 0x00, 0x81, 0x80, 0xAA, 0xFF, 0x00, 0x00 };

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
            case PulsarPoint: parameters[8] = (byte)intensity; break;
        }
        return parameters;
    }

    static int Rgb(byte[] bytes, int offset) { return bytes[offset] << 16 | bytes[offset + 1] << 8 | bytes[offset + 2]; }
    static int Max3(int color) { return Math.Max(color >> 16 & 0xFF, Math.Max(color >> 8 & 0xFF, color & 0xFF)); }
    static int ReadUInt16BigEndian(byte[] bytes, int offset) { return bytes[offset] << 8 | bytes[offset + 1]; }
    static void Put16(byte[] bytes, int offset, int value) { bytes[offset] = (byte)(value >> 8); bytes[offset + 1] = (byte)value; }
    public static void Put32(byte[] bytes, int offset, uint value)
    {
        bytes[offset] = (byte)(value >> 24); bytes[offset + 1] = (byte)(value >> 16);
        bytes[offset + 2] = (byte)(value >> 8); bytes[offset + 3] = (byte)value;
    }

    static uint Get32(byte[] bytes, int offset)
    {
        return (uint)(bytes[offset] << 24 | bytes[offset + 1] << 16 | bytes[offset + 2] << 8 | bytes[offset + 3]);
    }

    // Returns null when the profile holds an effect this app doesn't know (the factory animation).
    // The light record the profile's choice picks (bit 0: the first of the pair).
    static int LightRecordAt(byte[] profile) { return RecordsAt + ((profile[RecordChoiceAt] & 1) != 0 ? 0 : RecordLength); }

    public static Lighting Decode(byte[] profile)
    {
        int choice = profile[RecordChoiceAt];
        int recordAt = LightRecordAt(profile);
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
            else if (record[0] == 0x15 || record[0] == 0x16 || record[0] == PulsarPoint) lighting.Dim = dim[9];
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
        // Pulsar Point goes in the first record of each pair with the choice 3, as G HUB and the factory profile put it: written in the
        // second (choice 0), where the other effects go, the keyboard turned its lights off (tried on a real one, 2026-12-18).
        bool first = lighting.Effect == PulsarPoint;
        int recordAt = RecordsAt + (first ? 0 : RecordLength), dimAt = RecordsAt + (first ? 2 : 3) * RecordLength;
        profile[recordAt] = lighting.Effect; Array.Copy(Encode(lighting, 100), 0, profile, recordAt + 1, 10);
        profile[dimAt] = lighting.Effect; Array.Copy(Encode(lighting, lighting.Dim), 0, profile, dimAt + 1, 10);
        // Pulsar Point keeps the colours it has (G HUB lets them be picked), else the factory's.
        if (lighting.Effect == PulsarPoint)
        {
            var held = HeldPulsar(baseProfile);
            Array.Copy(held, 0, profile, recordAt + 1, 8);
            Array.Copy(held, 0, profile, dimAt + 1, 8);
        }
        profile[RecordChoiceAt] = (byte)(first ? 3 : 0);
        return profile;
    }

    static byte[] HeldPulsar(byte[] profile)
    {
        int heldAt = LightRecordAt(profile);
        return profile[heldAt] == PulsarPoint ? profile.Skip(heldAt + 1).Take(8).ToArray() : FactoryPulsar;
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
    public static byte[] WithChecksum(byte[] directory, OnboardEntry entry, byte[] file)
    {
        var changed = (byte[])directory.Clone();
        Put32(changed, entry.At + 5, Crc32(file));
        Put32(changed, DirChecksumAt, Crc32(changed.Skip(DirHeaderAt).ToArray()));
        return changed;
    }

    // The G515's profile entry in a user directory read whole: its CRC32 checks, every entry it counts was read, and exactly one is a
    // profile, 0x0008 of 99 bytes. Null otherwise.
    public static OnboardEntry ProfileEntry(byte[] directory)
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

    public static byte[] ReadFile(Hidpp hidpp, int address, int size)
    {
        try { hidpp.Call(hidpp.FeatureIndex(0x8101), 8, (byte)(address >> 8), (byte)address, (byte)(size >> 8), (byte)size); }
        catch (HidppError ex) { if (ex.Code == 4 && address < FactoryDirFile) return null; throw; }
        return ReadBuffer(hidpp, size);
    }

    public static void SaveFile(Hidpp hidpp, int address, byte[] data, uint checksum)
    {
        if (address >= FactoryDirFile) throw new InvalidOperationException("refusing to write factory storage");
        byte feature = hidpp.FeatureIndex(0x8101);
        Stage(hidpp, data);
        var crc = new byte[4]; Put32(crc, 0, checksum);
        hidpp.Call(feature, 7, (byte)(address >> 8), (byte)address, (byte)(data.Length >> 8), (byte)data.Length, crc[0], crc[1], crc[2], crc[3]);
        if (!data.SequenceEqual(ReadFile(hidpp, address, data.Length) ?? new byte[0])) throw new IOException("Flash readback mismatch");
    }

    // The bytes into the keyboard's buffer (fn 2 the length, fn 3 16 bytes at a time), read back with fn 0xC: what fn 7 then writes to
    // a file, or fn 9 sets live (Analog.SendTag).
    public static void Stage(Hidpp hidpp, byte[] data)
    {
        byte feature = hidpp.FeatureIndex(0x8101);
        hidpp.Call(feature, 2, (byte)(data.Length >> 8), (byte)data.Length);
        for (int offset = 0; offset < data.Length; offset += 16) hidpp.Call(feature, 3, data.Skip(offset).Take(16).ToArray());
        if (!ReadBuffer(hidpp, data.Length).SequenceEqual(data)) throw new IOException("Staging buffer mismatch, nothing written");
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

    // Full power too (fn 8 01 01 00), as G915Lighting.Claim: the G515 turns its lights off on its own timer while G-Lite holds
    // them (power mode 2, read on a real one on 2026-12-18) and shows no effect until fn 8 sets full power again.
    public static void Claim(Hidpp hidpp)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8101), 6, 0x05);
        byte feature = hidpp.FeatureIndex(0x8071);
        hidpp.Call(feature, 5, 0x01, 0x03, 0x04);
        try { hidpp.Call(feature, 8, 0x01, 0x01, 0x00); } catch (HidppError) { }
    }

    public static void Release(Hidpp hidpp)
    {
        hidpp.Call(hidpp.FeatureIndex(0x8071), 5, 0x01, 0x00, 0x00);
        hidpp.Call(hidpp.FeatureIndex(0x8101), 6, 0x03);
    }

    public static void Preview(Hidpp hidpp, Lighting lighting) { Preview(hidpp, lighting, 100); }

    // Each effect's index on its cluster, looked up once per connection: a preview runs every 120 ms during a slider drag, and
    // the lookup took up to 16 calls each time.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Hidpp, Dictionary<byte, int>> EffectIndexes =
        new System.Runtime.CompilerServices.ConditionalWeakTable<Hidpp, Dictionary<byte, int>>();

    const byte AllLights = 0xFF;
    static byte ClusterOf(byte effect) { return effect == PulsarPoint ? AllLights : (byte)0; }

    public static bool PlaysLive(Hidpp hidpp, byte effect) { return EffectIndex(hidpp, effect) >= 0; }

    static int EffectIndex(Hidpp hidpp, byte effect)
    {
        byte feature = hidpp.FeatureIndex(0x8071), cluster = ClusterOf(effect);
        var known = EffectIndexes.GetOrCreateValue(hidpp);
        int index;
        lock (known)
            if (!known.TryGetValue(effect, out index))
            {
                index = -1;
                int count = cluster == AllLights ? hidpp.Call(feature, 0, AllLights, 0xFF, 0)[7] : 16;
                for (int effectIndex = 0; effectIndex < count && index < 0; effectIndex++)
                    if (hidpp.Call(feature, 0, cluster, (byte)effectIndex, 0)[3] == effect) index = effectIndex;
                if (index >= 0) known[effect] = index;
            }
        return index;
    }

    public static void Preview(Hidpp hidpp, Lighting lighting, int level)
    {
        int index = EffectIndex(hidpp, lighting.Effect);
        if (index < 0) throw new NotSupportedException("Effect not supported by this keyboard");
        var parameters = Encode(lighting, level);
        // In the colours a save would keep.
        if (lighting.Effect == PulsarPoint)
            Array.Copy(HeldPulsar(ReadFile(hidpp, UserProfileFile, ProfileLength) ?? ReadFile(hidpp, FactoryProfileFile, ProfileLength)),
                parameters, 8);
        hidpp.Call(hidpp.FeatureIndex(0x8071), 1,
            new byte[] { ClusterOf(lighting.Effect), (byte)index }.Concat(parameters).Concat(new byte[] { 0x01 }).ToArray());
    }

    public static void Store(Hidpp hidpp, Lighting lighting) { Store(hidpp, Snapshot(hidpp), lighting); }

    public static void Store(Hidpp hidpp, Files files, Lighting lighting)
    {
        var profile = BuildProfile(files.UserProfile ?? files.FactoryProfile, lighting);
        WriteFiles(hidpp, files, profile, DirectoryFor(files, profile));
    }

    // data: the backup's files; one with WholeMark is written back whole (RestoreWhole), one from before restores the lighting only.
    public static void Restore(Hidpp hidpp, Files backup, Dictionary<string, byte[]> data)
    {
        var now = Read(hidpp);
        if (!ValidProfile(now.FactoryProfile) || !ValidDir(now.FactoryDir))
            throw new RefusedException("Unknown onboard profile layout, not touching it");
        if (backup.FactoryProfile != null
            && (!backup.FactoryProfile.SequenceEqual(now.FactoryProfile) || !backup.FactoryDir.SequenceEqual(now.FactoryDir)))
            throw new RefusedException("This backup is from a different keyboard, not restoring it");
        if (data != null && data.ContainsKey(WholeMark)) { RestoreWhole(hidpp, now, backup.UserDir, data); return; }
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
        WriteFiles(hidpp, now, profile, DirectoryFor(now, profile));
    }

    // A backup's mark that it holds the user directory and every file it lists, the whole of what G-Lite may write (Whole). "1B05" from
    // the first builds, whose backups held every 0x1B05 file: all the G515 lists besides its profile. Not a file: user files are below
    // 0x0100.
    public const string WholeMark = "1B05";

    // For a backup: the factory files, to tell the keyboard, then the user directory and every file it lists, as read.
    public static Dictionary<string, byte[]> Whole(Hidpp hidpp)
    {
        var files = Read(hidpp);
        var data = Backups.FromFiles(files);
        if (files.UserDir != null)
            foreach (var entry in OnboardEntry.Read(files.UserDir).Where(entry => entry.File != UserDirFile && entry.File < FactoryDirFile))
                if (!data.ContainsKey(entry.File.ToString("X4"))) data[entry.File.ToString("X4")] = ReadFile(hidpp, entry.File, entry.Length);
        data[WholeMark] = new byte[] { 0x01 };
        return data;
    }

    // Each file the backup's directory lists, checked against its entry, written back where it was (only those that differ), then the
    // directory, then its profile runs. A restore that stops halfway leaves files the directory doesn't match, which the screen shows as
    // half written: the same restore again mends it, since it doesn't depend on what the keyboard holds. With no user directory in the
    // backup (nothing saved then), the keyboard goes back to its factory files.
    static void RestoreWhole(Hidpp hidpp, Files now, byte[] directory, Dictionary<string, byte[]> data)
    {
        if (directory == null)
        {
            var factory = (byte[])now.FactoryProfile.Clone();
            WriteFiles(hidpp, now, factory, BuildDirectory(now.FactoryDir, factory));
            return;
        }
        var profileEntry = ProfileEntry(directory);
        if (!ValidDirectory(directory) || profileEntry == null)
            throw new RefusedException("The backup's list of files isn't laid out the way G-Lite expects, not restoring it");
        var files = new Dictionary<int, byte[]>();
        foreach (var entry in OnboardEntry.Read(directory))
        {
            byte[] file;
            if (entry.File == UserDirFile || entry.File >= FactoryDirFile || files.ContainsKey(entry.File)
                || !data.TryGetValue(entry.File.ToString("X4"), out file) || file == null || file.Length != entry.Length
                || Crc32(file) != entry.Checksum)
                throw new RefusedException("The backup doesn't hold every file its list names, not restoring it");
            files[entry.File] = file;
        }
        foreach (var pair in files)
        {
            var current = ReadFile(hidpp, pair.Key, pair.Value.Length);
            if (current == null || !current.SequenceEqual(pair.Value)) SaveFile(hidpp, pair.Key, pair.Value, Crc32(pair.Value));
        }
        if (now.UserDir == null || !directory.SequenceEqual(now.UserDir)) SaveDirectory(hidpp, directory);
        Select(hidpp, profileEntry.Number, profileEntry.Length, profileEntry.Checksum);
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

    public static void FixChecksum(byte[] directory) { Put32(directory, DirChecksumAt, Crc32(directory.Skip(DirHeaderAt).ToArray())); }

    // The directory's file is written with its own CRC32, over the rest (DirHeaderAt on).
    public static void SaveDirectory(Hidpp hidpp, byte[] directory)
    {
        SaveFile(hidpp, UserDirFile, directory, Crc32(directory.Skip(DirHeaderAt).ToArray()));
    }

    static void WriteFiles(Hidpp hidpp, Files now, byte[] profile, byte[] directory)
    {
        if (now.UserProfile == null || !profile.SequenceEqual(now.UserProfile)) SaveFile(hidpp, UserProfileFile, profile, Crc32(profile));
        if (now.UserDir == null || !directory.SequenceEqual(now.UserDir)) SaveDirectory(hidpp, directory);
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
    // repairWith: a backup's profile about to replace this one whole, which then needn't match its entry, nor read (a save or a
    // restore that stopped while writing the profile, or before the directory).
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
        if (repairWith == null && (profile == null || Crc32(profile) != running.Checksum))
            throw new RefusedException("The keyboard's profile doesn't match its list, so a save may have stopped halfway."
                + " Restore the last backup from Backups.");
        return new RunningProfile { Entry = running, Directory = directory, Profile = profile ?? new byte[length] };
    }

    // The idle and sleep times stay as read: the keyboard has none to set. The PRO X TKL RAPID's light records are taken to be where
    // the G515 RAPID's are, which no report shows yet, so a profile that can't hold them there is refused (the effect ids seen end
    // at 0x19).
    public static byte[] BuildRapid(byte[] profile, Lighting lighting)
    {
        if (profile[RecordChoiceAt] > 3 || Enumerable.Range(0, 4).Any(i => profile[RecordsAt + i * RecordLength] > 0x19))
            throw new RefusedException("The keyboard's profile doesn't hold its lighting where G-Lite expects it, not touching it");
        var built = BuildProfile(profile, lighting);
        Array.Copy(profile, IdleAt, built, IdleAt, 4);
        return built;
    }

    // Writes the profile into the running entry's file, then the directory with only that entry's CRC32 and its own changed, then
    // runs it: the other files (profiles, analog settings) aren't touched. newDirectory: the directory with other entries added or
    // taken away (Analog.Prepare).
    public static void StoreRunning(Hidpp hidpp, RunningProfile running, byte[] profile, byte[] newDirectory = null)
    {
        var directory = newDirectory ?? running.Directory;
        directory = WithChecksum(directory, OnboardEntry.Read(directory).First(entry => entry.IsProfile && entry.Number == running.Entry.Number), profile);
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
    // format: KeyboardKinds.ProfileFormat. damagedToo: for a backup about to replace the profile whole, which mends one half written.
    public static byte[] ReadProfile(Hidpp hidpp, out int sector, out int buttons, int format = 4, bool damagedToo = false)
    {
        byte feature = hidpp.FeatureIndex(0x8100);
        if (hidpp.Call(feature, 2)[0] != 1) throw new RefusedException("The keyboard isn't on its onboard profiles");
        var info = hidpp.Call(feature, 0);
        buttons = info[5];
        int size = info[7] << 8 | info[8];
        if (info[1] != format || size < RecordsAt + RecordsLength + 2 || size > 0x1000)
            throw new RefusedException("Saving isn't supported on this keyboard (profile format " + info[1] + ")");
        var current = hidpp.Call(feature, 4);
        sector = current[0] << 8 | current[1];
        if (sector == 0 || sector >= 0x100) throw new RefusedException("The keyboard runs a factory profile");
        var profile = MouseProtocol.ReadSector(hidpp, sector, size);
        if (!damagedToo && !MouseProtocol.Valid(profile)) throw new RefusedException("The keyboard's profile has a bad checksum");
        return profile;
    }

    // The report rate in Hz, kept in the first byte as an interval in ms, as on the mice (set on a real PRO X TKL by
    // keyboard-protocol, docs/research/keyboards.md); 0 for an interval 0x8060 doesn't have.
    public static int ReportRate(byte[] profile)
    {
        int interval = profile[MouseProtocol.ReportIntervalAt];
        return interval >= 1 && interval <= 8 ? 1000 / interval : 0;
    }

    public static byte[] WithReportRate(byte[] profile, int rate)
    {
        var built = (byte[])profile.Clone();
        built[MouseProtocol.ReportIntervalAt] = (byte)(1000 / rate);
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    // The idle and off times in seconds, read apart too when the profile's effect is unknown. On format 5, 0 for FFFF (never), which
    // a saved G715 profile has and Build keeps.
    public static void ReadIdleTimes(byte[] profile, Lighting lighting, int format = 4)
    {
        lighting.Idle = profile[PowerSaveAt] | profile[PowerSaveAt + 1] << 8;
        lighting.Sleep = profile[OffAt] | profile[OffAt + 1] << 8;
        if (format != 5) return;
        if (lighting.Idle == 0xFFFF) lighting.Idle = 0;
        if (lighting.Sleep == 0xFFFF) lighting.Sleep = 0;
    }

    // Format 5 (the G715's, docs/research/keyboards.md): 0 when each record plays its effect, 3 in the factory profile, whose first
    // record then plays over all the lights: Static there left a real one dark.
    const int FlagsAt = MouseProtocol.LightFlagsAt;

    // Format 5 has the edge lights' record (cluster 1) before the keys' (cluster 0). That's G715Customizer's word alone, but both get
    // the same effect from G-Lite, except Ripple, which the edge hasn't.
    // The PRO X TKL has one cluster, and the same in both.
    static int RecordOf(int cluster, int format) { return format == 5 ? 1 - cluster : cluster; }

    // Returns null when the keys hold an effect this app doesn't know, or on format 5 when the other record holds another lighting
    // (but Static beside Ripple, as Build writes), which a save would replace. The intensity is read only when the screen shows it (else
    // G-Lite sends 100); G HUB saves 0, which shows as 100.
    public static Lighting Decode(byte[] profile, int keys, bool intensity = false, int format = 4)
    {
        if (format == 5 && profile[FlagsAt] != 0) return null;
        keys = RecordOf(keys, format);
        var record = profile.Skip(RecordsAt + RecordLength * keys).Take(RecordLength).ToArray();
        if (format == 5)
        {
            var other = profile.Skip(RecordsAt + RecordLength * (1 - keys)).Take(RecordLength).ToArray();
            if (!other.SequenceEqual(record) && !(record[0] == 0x17 && other[0] == 0x01)) return null;
        }
        var lighting = new Lighting { Color = record[1] << 16 | record[2] << 8 | record[3] };
        ReadIdleTimes(profile, lighting, format);
        switch (record[0])
        {
            case 0x00: lighting.Effect = 0x00; break;
            case 0x01: lighting.Effect = 0x01; break;
            case 0x0A: lighting.Effect = 0x0A; lighting.Period = record[4] << 8 | record[5]; break;
            case 0x03: lighting.Effect = 0x15; lighting.Period = record[6] << 8 | record[7]; break;
            case 0x04: lighting.Effect = 0x16; lighting.Period = record[10] << 8 | record[7]; lighting.Direction = record[8]; break;
            case 0x0B: lighting.Effect = 0x17; lighting.Period = record[5] << 8 | record[6]; break;
            // The newer ids, as the G515 keeps them.
            case 0x15:
            case 0x16:
            case 0x17:
                var effect = G515Profile.EffectById(record[0]);
                lighting.Effect = record[0];
                lighting.Period = Math.Min(effect.MaxPeriod, Math.Max(effect.MinPeriod, record[7] << 8 | record[8]));
                if (effect.Direction) lighting.Direction = record[10];
                break;
            default: return null;
        }
        if (lighting.Effect != 0x01 && lighting.Effect != 0x0A && lighting.Effect != 0x17) lighting.Color = 0xFFFFFF;
        bool hasIntensity = record[0] == 0x03 || record[0] == 0x04 || record[0] == 0x0A;
        if (intensity && hasIntensity && Level(record) > 0) lighting.Intensity = Math.Min(100, Level(record));
        var dim = profile.Skip(RecordsAt + RecordLength * (2 + keys)).Take(RecordLength).ToArray();
        lighting.Dim = dim[0] == record[0] && Level(record) > 0 ? Math.Min(100, (Level(dim) * 100 + Level(record) / 2) / Level(record)) : 50;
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

    // The G keys, then what each does in the G-Shift layer (docs/g-shift.md), where a format 4 mouse has it.
    public static byte[][] ReadLayers(byte[] profile, int count)
    {
        return ReadButtons(profile, count).Concat(MouseProtocol.LayerOf(profile, false).Take(count)).ToArray();
    }

    // ReadLayers' keys written, only those that differ from were, and the layer completed, M1 to M3's slots too, while a key is G-Shift.
    public static byte[] WithLayers(byte[] profile, byte[][] keys, byte[][] were)
    {
        int count = keys.Length / 2;
        var built = WithButtons(profile, keys.Take(count).ToArray(), were.Take(count).ToArray());
        var layer = MouseProtocol.LayerOf(profile, false);
        for (int i = 0; i < count; i++)
            if (!keys[count + i].SequenceEqual(were[count + i])) layer[i] = keys[count + i];
        MouseProtocol.WriteLayer(built, layer, -1, false);
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    public static byte[] Build(byte[] profile, List<byte[]> clusters, Lighting lighting, Lighting others, bool idleTimes, int format = 4)
    {
        if (clusters.Count != 2 && !(format == 5 && clusters.Count == 1))
            throw new RefusedException("Saving isn't supported on this keyboard (" + clusters.Count + " lighting clusters)");
        if (idleTimes && format != 5 && (lighting.Idle <= 0 || lighting.Sleep <= 0))
            throw new RefusedException("This keyboard can't keep its lighting on forever: 0 dims and turns it off at once");
        var built = (byte[])profile.Clone();
        int keys = Keys(clusters);
        for (int pair = 0; pair < 2; pair++)
        {
            int cluster = Math.Min(pair, clusters.Count - 1);
            var light = cluster == keys || others == null ? lighting : others;
            int effectIndex = Pick(light.Effect, clusters[cluster], cluster != keys);
            if (effectIndex < 0) throw new RefusedException("This keyboard doesn't have that effect");
            byte id = clusters[cluster][effectIndex];
            var parameters = Encode(id, light);
            int recordAt = RecordsAt + RecordLength * RecordOf(pair, format), dimAt = recordAt + 2 * RecordLength;
            built[recordAt] = id;
            parameters.CopyTo(built, recordAt + 1);
            built[dimAt] = id;
            Dimmed(id, parameters, idleTimes ? lighting.Dim : 100).CopyTo(built, dimAt + 1);
        }
        // A time of 0 only gets here on format 5, for one read as never: its bytes stay.
        if (idleTimes && lighting.Idle > 0) { built[PowerSaveAt] = (byte)lighting.Idle; built[PowerSaveAt + 1] = (byte)(lighting.Idle >> 8); }
        if (idleTimes && lighting.Sleep > 0) { built[OffAt] = (byte)lighting.Sleep; built[OffAt + 1] = (byte)(lighting.Sleep >> 8); }
        if (format == 5) built[FlagsAt] = 0;
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    // The profile with its first count buttons (the G keys) and its G-Shift layer as its factory copy has them; the rest stays.
    public static byte[] FactoryButtons(Hidpp hidpp, int sector, byte[] profile, int count)
    {
        var factory = MouseProtocol.ReadSector(hidpp, 0x100 + sector, profile.Length);
        var built = WithButtons(profile, FactoryKeys(factory, count));
        MouseProtocol.CopyLayer(factory, built);
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    // What Unbind gives ReadLayers' keys: the G keys' factory bindings, and unset in the G-Shift layer.
    public static byte[][] UnboundLayers(Hidpp hidpp, int sector, int size, int count)
    {
        return FactoryKeys(MouseProtocol.ReadSector(hidpp, 0x100 + sector, size), count)
            .Concat(Enumerable.Range(0, count).Select(i => (byte[])Bindings.Unset.Clone())).ToArray();
    }

    static byte[][] FactoryKeys(byte[] factory, int count)
    {
        var buttons = ReadButtons(factory, count);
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

    // The sectors free for new macros: those no profile of the directory nor its macros use, in either layer (G1-G5 at 0x20, G-Shift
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
    // `profile`. Only those: a whole factory profile would drop what else the user changed, like the G keys.
    public static byte[] FactoryLighting(Hidpp hidpp, int sector, byte[] profile, int format = 4)
    {
        var rom = MouseProtocol.ReadSector(hidpp, 0x100 + sector, profile.Length);
        if (rom.Skip(RecordsAt).Take(RecordsLength).All(value => value == 0xFF) || rom[PowerSaveAt] == 0xFF)
            throw new RefusedException("Couldn't read the keyboard's factory lighting");
        var built = (byte[])profile.Clone();
        Array.Copy(rom, PowerSaveAt, built, PowerSaveAt, IdleTimesLength);
        Array.Copy(rom, RecordsAt, built, RecordsAt, RecordsLength);
        if (format == 5) built[FlagsAt] = rom[FlagsAt];
        MouseProtocol.WriteChecksum(built);
        return built;
    }

    // A keyboard that refused the write's first call refuses this too, its profile untouched.
    static bool PutBack(Hidpp hidpp, int sector, byte[] asRead)
    {
        try { MouseProtocol.WriteSector(hidpp, sector, asRead); return true; }
        catch (Exception)
        {
            try { return MouseProtocol.ReadSector(hidpp, sector, asRead.Length).SequenceEqual(asRead); }
            catch (Exception) { return false; }
        }
    }

    // Writes the profile (MouseProtocol.WriteSector refuses 0000 and the factory sectors, and reads it back), loads it again and gives
    // the lighting back, so the keyboard runs it, its power save included.
    // The G815 acks fn 3 for the profile it runs but keeps running its old copy, until an M key is pressed. Leaving onboard mode and
    // coming back (fn 1 02, then 01) makes it read the profile again, with a barely visible flash of the M key (tested on a real
    // G815). Loading another profile and coming back also works, but flashes the other profile's M key.
    // asRead: the profile to put back when the write fails halfway; null to leave that to the backup.
    public static void Store(Hidpp hidpp, int sector, byte[] profile, bool reloadThroughHostMode = false, byte[] asRead = null)
    {
        try { MouseProtocol.WriteSector(hidpp, sector, profile); }
        catch (Exception ex)
        {
            if (asRead == null || !(ex is IOException || ex is HidppError || ex is TimeoutException)) throw;
            if (!PutBack(hidpp, sector, asRead))
                throw new IOException("Saving failed (" + ex.Message + ") and the profile couldn't be put back. Restore the last backup from Backups.", ex);
            throw;
        }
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

    // 0x40A2, F1–F12 as media keys (docs/research/ghub-calls.md): fn 0 b0 is 1 when they are, fn 1 sets it.
    public static bool MediaKeys(Hidpp hidpp) { return hidpp.Call(hidpp.FeatureIndex(0x40A2), 0)[0] == 1; }

    public static void SetMediaKeys(Hidpp hidpp, bool on) { hidpp.Call(hidpp.FeatureIndex(0x40A2), 1, (byte)(on ? 1 : 0)); }

    // 0x1004 fn 1 (Devices.UnifiedBattery); b2 charging.
    public static void Battery(Hidpp hidpp, out int level, out bool charging)
    {
        var reply = hidpp.CallUnlogged(hidpp.FeatureIndex(0x1004), 1);
        bool fromLevel;
        level = Devices.UnifiedBattery(reply, out fromLevel);
        charging = reply[2] != 0;
    }

    // 0x8060 fn 0: the report rates the keyboard takes, in Hz.
    public static int[] ReportRates(Hidpp hidpp) { return MouseProtocol.RateList(hidpp.Call(hidpp.FeatureIndex(0x8060), 0)[0]); }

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

    // fn 8's power mode is 1 (full power); true when the keyboard refuses the read.
    public static bool FullPower(Hidpp hidpp)
    {
        try { return hidpp.CallUnlogged(hidpp.FeatureIndex(0x8071), 8)[1] == 1; }
        catch (HidppError) { return true; }
    }

    // Claimed before: the software-control calls alone, unlogged (0x8101 fn 6 05 with profiles, 0x8071 fn 5 01 03 04, and without
    // profiles 0x8071 fn 8 01 01 00, which some refuse).
    public static void ClaimAgain(Hidpp hidpp, bool profiles)
    {
        if (profiles) hidpp.CallUnlogged(hidpp.FeatureIndex(0x8101), 6, 0x05);
        hidpp.CallUnlogged(hidpp.FeatureIndex(0x8071), 5, 0x01, 0x03, 0x04);
        if (!profiles) try { hidpp.CallUnlogged(hidpp.FeatureIndex(0x8071), 8, 0x01, 0x01, 0x00); } catch (HidppError) { }
    }
}
