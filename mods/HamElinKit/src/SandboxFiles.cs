using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace HamElinKit {
    // All destinations are fresh directories. Never ask Elin to unpack a cloud slot:
    // its native loader moves the user's archive and deletes the original directory.
    internal static class SandboxFiles {
        internal const string Marker = ".elin-lab-slot";
        internal static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        internal static string Full(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        internal static bool Same(string a, string b) => Names.Equals(Full(a), Full(b));

        internal static string Child(string root, string name) {
            if (string.IsNullOrWhiteSpace(name) || name == "." || name == ".." ||
                name.EndsWith(".") || name.EndsWith(" ") || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.Contains("/") || name.Contains("\\") || name.Contains(":"))
                throw new IOException("잘못된 저장 경로 이름입니다.");
            string device = name.Split('.')[0].ToUpperInvariant();
            if (device == "NUL" || device == "PRN" || device == "CON" || device == "AUX" ||
                System.Text.RegularExpressions.Regex.IsMatch(device, @"^(COM|LPT)[0-9¹²³]$"))
                throw new IOException("사용할 수 없는 파일 이름입니다.");
            string path = Path.Combine(Full(root), name);
            if (!Same(Path.GetDirectoryName(path), root)) throw new IOException("저장 경로를 벗어났습니다.");
            return path;
        }

        internal static void NoLinks(string path) {
            // Elin performs recursive deletes on Temp, so a junction anywhere in
            // a copied slot must never become part of the writable workspace.
            for (string p = Path.GetFullPath(path); p != null; p = Path.GetDirectoryName(p))
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("연결된 파일이나 폴더를 사용할 수 없습니다. " + p);
        }

        static bool Skip(string name) => Names.Equals(name, "Temp") || Names.Equals(name, "cloud.zip") || Names.Equals(name, Marker);

        internal static void CopySlot(string source, string emptyDestination, bool cloud, bool requireSavedWorld = true) {
            NoLinks(source);
            NoLinks(emptyDestination);
            if (Directory.EnumerateFileSystemEntries(emptyDestination).Any() || Same(source, emptyDestination) ||
                Full(emptyDestination).StartsWith(Full(source) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("복제본은 원본과 분리된 빈 폴더에만 만들 수 있습니다.");
            string archive = Child(source, "cloud.zip");
            if (File.Exists(archive) && (cloud || !File.Exists(Child(source, "game.txt")))) {
                NoLinks(archive);
                using (var input = File.OpenRead(archive))
                using (var zip = new ZipArchive(input, ZipArchiveMode.Read)) {
                    foreach (ZipArchiveEntry entry in zip.Entries) {
                        string[] parts = entry.FullName.Replace('\\', '/').Split('/');
                        bool directory = parts[parts.Length - 1].Length == 0;
                        string path = emptyDestination;
                        for (int i = 0; i < parts.Length - (directory ? 1 : 0); i++)
                            path = Child(path, parts[i]);
                        if (Skip(parts[0])) continue;
                        if (directory) Directory.CreateDirectory(path);
                        else {
                            Directory.CreateDirectory(Path.GetDirectoryName(path));
                            using (var from = entry.Open())
                            using (var to = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                                from.CopyTo(to);
                                if (to.Length != entry.Length) throw new InvalidDataException("클라우드 파일 길이가 다릅니다.");
                            }
                        }
                    }
                }
            } else CopyTree(source, emptyDestination, true);
            if (!requireSavedWorld) return;
            foreach (string name in new[]{"index.txt", "game.txt"}) {
                var file = new FileInfo(Child(emptyDestination, name));
                if (!file.Exists || file.Length == 0)
                    throw new IOException("완료된 저장 파일을 찾지 못했습니다. 게임에서 한 번 저장한 후 다시 시도하세요. (" + name + ")");
            }
        }

        internal static void CopyTextures(string source, string destination) {
            if (!Directory.Exists(source)) return;
            NoLinks(source);
            Directory.CreateDirectory(destination);
            CopyTree(source, destination, false);
        }

        static void CopyTree(string source, string dest, bool root) {
            foreach (string path in Directory.EnumerateFileSystemEntries(source)) {
                string name = Path.GetFileName(path);
                if (root && Skip(name)) continue;
                var flags = File.GetAttributes(path);
                if ((flags & FileAttributes.ReparsePoint) != 0) throw new IOException("연결된 저장 파일입니다. " + name);
                string target = Child(dest, name);
                if ((flags & FileAttributes.Directory) != 0) {
                    Directory.CreateDirectory(target);
                    CopyTree(path, target, false);
                } else {
                    // A new stream creates independent file content even for a hardlinked source.
                    using (var from = File.OpenRead(path))
                    using (var to = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                        from.CopyTo(to);
                        if (to.Length != from.Length) throw new IOException("복사한 파일 길이가 다릅니다. " + name);
                    }
                }
            }
        }

        internal static void InspectTree(string root) {
            NoLinks(root);
            InspectChildren(root);
        }

        static void InspectChildren(string root) {
            foreach (string p in Directory.EnumerateFileSystemEntries(root)) {
                var attrs = File.GetAttributes(p);
                if ((attrs & FileAttributes.ReparsePoint) != 0) throw new IOException("연결된 경로가 있습니다. " + p);
                if ((attrs & FileAttributes.Directory) != 0) InspectChildren(p);
            }
        }

        internal static void DeleteOwned(string parent, string name) {
            string path = Child(parent, name);
            if (!Directory.Exists(path)) return;
            InspectTree(path);
            Directory.Delete(path, true);
        }
    }
}
