using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace network.alicelab.unityutils.workspace
{
    public enum ImportCollision { Skip, Rename, Replace }
    public sealed class ImportFile
    {
        public string RelativePath;
        public long Bytes;
        internal string Source;
    }
    public sealed class LocalImportPlan
    {
        public string Source;
        public bool IsZip;
        public List<ImportFile> Files = new List<ImportFile>();
        public long Bytes => Files.Sum(x => x.Bytes);
    }
    public sealed class LocalImportResult
    {
        public string Destination { get; internal set; }
        public int Copied { get; internal set; }
        public int Skipped { get; internal set; }
        public override string ToString() => WorkspaceText.Format("importResult", Destination, Copied, Skipped);
    }
    public static class LocalLibraryImport
    {
        private static readonly StringComparison PathComparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        public static string SafeTarget(string root, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\') || relative.Contains(':') || relative.StartsWith("/", StringComparison.Ordinal)) throw new InvalidDataException(WorkspaceText.Get("ja_039b1c8bf9e4") + relative);
            var parts = relative.Split('/');
            if (parts.Any(x => x == ".." || x == "." || string.IsNullOrEmpty(x) || x.EndsWith(".", StringComparison.Ordinal) || x.EndsWith(" ", StringComparison.Ordinal) || x.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new InvalidDataException(WorkspaceText.Get("ja_f0dc2e856d6e") + relative);
            foreach (var part in parts)
            {
                string stem = part.Split('.')[0].ToUpperInvariant();
                if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && stem[3] >= '1' && stem[3] <= '9')) throw new InvalidDataException(WorkspaceText.Get("ja_b6178d74bb13") + part);
            }
            var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var target = Path.GetFullPath(Path.Combine(fullRoot, relative));
            if (!target.StartsWith(fullRoot, PathComparison)) throw new InvalidDataException(WorkspaceText.Get("ja_be939b9b341e"));
            RejectLinks(target);
            return target;
        }
        public static void RejectLinks(string path)
        {
            for (var part = Path.GetFullPath(path); !string.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
                if ((File.Exists(part) || Directory.Exists(part)) && (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException(WorkspaceText.Get("ja_a62026c7eb44") + part);
        }
        public static LocalImportPlan Inspect(string source, int maxEntries, long maxBytes, float maxRatio)
        {
            if (maxEntries < 1 || maxBytes < 1 || maxRatio < 1) throw new ArgumentOutOfRangeException(WorkspaceText.Get("ja_0a37f04c9b30"));
            source = Path.GetFullPath(source);
            RejectLinks(source);
            var plan = new LocalImportPlan { Source = source, IsZip = string.Equals(Path.GetExtension(source), ".zip", StringComparison.OrdinalIgnoreCase) };
            long bytes = 0;
            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string, long, string> add = (relative, size, origin) =>
            {
                SafeTarget(Path.Combine(Path.GetTempPath(), "AliceImportValidation"), relative);
                if (!unique.Add(relative)) throw new InvalidDataException(WorkspaceText.Get("ja_2f4892bd851e") + relative);
                bytes = checked(bytes + size);
                if (size < 0 || bytes > maxBytes || plan.Files.Count >= maxEntries) throw new InvalidDataException(WorkspaceText.Get("ja_d52f5f980898"));
                plan.Files.Add(new ImportFile { RelativePath = relative, Bytes = size, Source = origin });
            };
            if (plan.IsZip)
            {
                using (var archive = ZipFile.OpenRead(source))
                {
                    if (archive.Entries.Count > maxEntries) throw new InvalidDataException(WorkspaceText.Get("ja_d4b851afa5e7"));
                    foreach (var entry in archive.Entries)
                    {
                        int mode = (entry.ExternalAttributes >> 16) & 0xf000;
                        if (mode == 0xa000 || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0) throw new InvalidDataException(WorkspaceText.Get("ja_521626d75e34"));
                        var name = entry.FullName.TrimEnd('/');
                        SafeTarget(Path.Combine(Path.GetTempPath(), "AliceImportValidation"), name);
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        if (entry.Length > maxBytes || (double)entry.Length / Math.Max(1, entry.CompressedLength) > maxRatio) throw new InvalidDataException(WorkspaceText.Get("ja_cf19174b0990"));
                        add(entry.FullName, entry.Length, entry.FullName);
                    }
                }
            }
            else if (Directory.Exists(source))
            {
                var pending = new Stack<string>();
                pending.Push(source);
                int folders = 0;
                while (pending.Count > 0)
                {
                    var dir = pending.Pop();
                    RejectLinks(dir);
                    if (++folders > maxEntries) throw new InvalidDataException(WorkspaceText.Get("ja_fb3b68217b8c"));
                    foreach (var child in Directory.EnumerateDirectories(dir)) { RejectLinks(child); pending.Push(child); }
                    foreach (var file in Directory.EnumerateFiles(dir))
                    {
                        RejectLinks(file);
                        add(file.Substring(source.TrimEnd(Path.DirectorySeparatorChar).Length + 1).Replace('\\', '/'), new FileInfo(file).Length, file);
                    }
                }
            }
            else throw new InvalidDataException(WorkspaceText.Get("ja_3ff8c7fe7121"));
            return plan;
        }
        public static LocalImportResult Execute(LocalImportPlan plan, string assetsRoot, string relativeDestination, ImportCollision collision)
        {
            RejectLinks(plan.Source);
            string destination = SafeTarget(assetsRoot, relativeDestination);
            if (plan.Source.Equals(destination, PathComparison) || destination.StartsWith(plan.Source.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, PathComparison)) throw new InvalidDataException(WorkspaceText.Get("ja_d1544922bc4b"));
            if (collision == ImportCollision.Rename)
            {
                string initial = destination;
                for (int i = 1; Directory.Exists(destination) || File.Exists(destination) || File.Exists(destination + ".meta"); i++) destination = initial + " " + i;
            }
            foreach (var file in plan.Files) SafeTarget(destination, file.RelativePath);
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in plan.Files)
            {
                string target = SafeTarget(destination, file.RelativePath);
                string asset = target.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) ? target.Substring(0, target.Length - 5) : target;
                if (File.Exists(asset) || Directory.Exists(asset) || File.Exists(asset + ".meta")) skip.Add(asset);
            }
            string stage = Path.Combine(Path.GetTempPath(), "AliceImport-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            int copied = 0, skipped = 0;
            try
            {
                using (var archive = plan.IsZip ? ZipFile.OpenRead(plan.Source) : null)
                {
                    foreach (var file in plan.Files)
                    {
                        var staged = SafeTarget(stage, file.RelativePath);
                        Directory.CreateDirectory(Path.GetDirectoryName(staged));
                        if (!plan.IsZip) RejectLinks(file.Source);
                        using (var input = plan.IsZip ? archive.GetEntry(file.Source)?.Open() : File.OpenRead(file.Source))
                        using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write))
                        {
                            if (input == null) throw new InvalidDataException(WorkspaceText.Get("ja_3119cc5ed025"));
                            long total = 0;
                            var buffer = new byte[81920];
                            int count;
                            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                total += count;
                                if (total > file.Bytes) throw new InvalidDataException(WorkspaceText.Get("ja_0dd692930344"));
                                output.Write(buffer, 0, count);
                            }
                            if (total != file.Bytes) throw new InvalidDataException(WorkspaceText.Get("ja_3edc4abf5834"));
                        }
                    }
                }
                foreach (var file in plan.Files)
                {
                    string target = SafeTarget(destination, file.RelativePath);
                    bool meta = target.EndsWith(".meta", StringComparison.OrdinalIgnoreCase);
                    string asset = meta ? target.Substring(0, target.Length - 5) : target;
                    if ((collision == ImportCollision.Skip && skip.Contains(asset)) || (collision == ImportCollision.Replace && meta && File.Exists(target))) { skipped++; continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    RejectLinks(target);
                    File.Copy(SafeTarget(stage, file.RelativePath), target, collision == ImportCollision.Replace);
                    copied++;
                }
            }
            finally { Directory.Delete(stage, true); }
            return new LocalImportResult { Destination = destination, Copied = copied, Skipped = skipped };
        }
    }
}
