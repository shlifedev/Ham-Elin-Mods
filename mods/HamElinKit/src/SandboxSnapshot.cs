using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;

namespace HamElinKit {
    internal static class SandboxSnapshot {
        // Map.Save catches individual IO.WriteLZ4 failures internally. Verify all
        // expected layers in a fresh directory before replacing any staged map.
        static readonly string[] Layers = { "objVals", "blocks", "blockMats", "floors", "floorMats", "objs",
            "objMats", "decal", "flags", "flags2", "dirs", "heights", "bridges", "bridgeMats", "bridgeHeights",
            "bridgePillars", "roofBlocks", "roofBlockMats", "roofBlockDirs", "decos", "decoMats" };

        internal static T ShallowCopy<T>(T value) where T : class =>
            (T)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(value, null);

        internal static void Capture(Game game, string source, string stage, string work) {
            if (EClass.ui.IsDragging || game.player.simulatingZone || game.isLoading || game.isKilling)
                throw new InvalidOperationException("물건 끌기나 지역 전환을 마친 다음 복제하세요.");
            // New games can have only a Temp directory and no completed game.txt.
            if (Directory.Exists(source)) SandboxFiles.CopySlot(source, stage, game.isCloud, false);
            Directory.CreateDirectory(work);
            var transient = new List<Zone>();
            var oldBits = new List<int>();
            var version = game.version;
            float angle = game.player.angle;
            var windowData = game.player.dataWindow;
            try {
                foreach (Zone z in game.spatials.Zones) {
                    string uid = z.uid.ToString(CultureInfo.InvariantCulture);
                    string target = SandboxFiles.Child(stage, uid);
                    if (z.map == null) {
                        if (z.isGenerated && !File.Exists(Path.Combine(target, "map")))
                            throw new IOException("불러오지 않은 지역의 지도 파일이 없습니다. 지역 " + uid);
                        continue;
                    }
                    // Use the same public serialization path as GameIO.SaveGameCopy
                    // without its recursive copy, which omits archive-only zones and
                    // follows unmanaged directory links. Keep Map.Save's mutable
                    // sorting and serialization scratch collections off the live map.
                    var map = ShallowCopy(z.map);
                    map.things = new List<Thing>(z.map.things);
                    map.serializedCharas = new List<Chara>();
                    map.cellWidths = new Dictionary<string,int>();
                    map.cellEffects = new Dictionary<int,CellEffect>();
                    string generated = SandboxFiles.Child(work, uid);
                    Directory.CreateDirectory(generated);
                    map.Save(generated + "/");
                    VerifyMap(map, generated);
                    Directory.CreateDirectory(target);
                    foreach (string path in Directory.GetFiles(generated)) {
                        string dest = SandboxFiles.Child(target, Path.GetFileName(path));
                        if (File.Exists(dest)) File.Delete(dest);
                        File.Move(path, dest);
                    }
                    if (!z.isMapSaved) {
                        // Zone._OnBeforeSave promotes imported texture overrides and
                        // records bit 8. Game.Load clears Temp before activating maps.
                        SandboxFiles.DeleteOwned(target, "Texture Replace");
                        SandboxFiles.CopyTextures(Path.Combine(z.pathTemp, "Texture Replace"), Path.Combine(target, "Texture Replace"));
                        transient.Add(z);
                        oldBits.Add(z._bits);
                        z.isMapSaved = true;
                    }
                }
                game.version = EClass.core.version;
                game.player.angle = EClass.pc.angle;
                game.player.dataWindow = Window.dictData;
                GameIO.WriteGame(stage + "/");
            } finally {
                game.version = version;
                game.player.angle = angle;
                game.player.dataWindow = windowData;
                for (int i = 0; i < transient.Count; i++) {
                    transient[i].isMapSaved = false;
                    transient[i]._bits = oldBits[i];
                }
            }
            SandboxFiles.DeleteOwned(Path.GetDirectoryName(work), Path.GetFileName(work));
        }

        static void VerifyMap(Map map, string path) {
            var info = new FileInfo(Path.Combine(path, "map"));
            if (!info.Exists || info.Length == 0) throw new IOException("지도 정보를 저장하지 못했습니다.");
            foreach (string layer in Layers) {
                if (!map.cellWidths.TryGetValue(layer, out int width)) width = 1;
                string name = width == 1 ? layer : layer + ".w" + width;
                string file = Path.Combine(path, name);
                int size = checked(map.Size * map.Size * width);
                // ReadLZ4 also tries .b1-.b4. Promote the successful fresh file
                // to the primary name so an older baseline file cannot mask it.
                if (!File.Exists(file)) {
                    for (int i = 1; i <= 4; i++) {
                        string alternate = file + ".b" + i;
                        if (File.Exists(alternate)) { File.Move(alternate, file); break; }
                    }
                }
                byte[] bytes = IO.ReadLZ4(file, size, map.compression);
                if (bytes == null || bytes.Length != size) throw new IOException("지도를 검증하지 못했습니다. " + name);
            }
        }
    }
}
