using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HamElinKit {
    internal static class SandboxGuard {
        internal const string Prefix = "elinlab_";
        internal static string Records => Path.Combine(CorePath.RootData, "ElinDevTools", "sandboxes");
        internal static string Record(string id) => SandboxFiles.Child(Records, id);
        internal static string Slot(string id) => SandboxFiles.Child(CorePath.RootSave, id);
        internal static bool Reserved(string id) => id != null && id.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParseExact(id.Substring(Prefix.Length), "N", out _);

        static Game loaded;
        static string activeId, activePath, tempShared, tempExport;
        static CoreConfig originalConfig;
        static CoreConfig nextConfig;
        static Game previousInstance;
        static string nextId;
        static Dictionary<string,string> originalFallback;
        static bool installed, completedLoad;
        internal static string InstallError { get; private set; }
        internal static bool Isolated => originalConfig != null;

        internal static void VerifyOwner(string id, string path) {
            if (!Reserved(id) || !SandboxFiles.Same(path, Slot(id)))
                throw new IOException("실험용 로컬 슬롯 경로가 다릅니다.");
            string key = Path.Combine(Record(id), "key");
            string marker = Path.Combine(path, SandboxFiles.Marker);
            SandboxFiles.NoLinks(key);
            SandboxFiles.NoLinks(marker);
            string token = File.ReadAllText(key);
            if (!Guid.TryParseExact(token, "N", out _) || token != File.ReadAllText(marker))
                throw new IOException("복제본 등록 정보가 일치하지 않습니다.");
        }

        internal static bool Active(Game game) => installed && completedLoad && Identity(game);

        static bool Identity(Game game) => Isolated && loaded != null && ReferenceEquals(game, loaded) &&
            ReferenceEquals(Game.Instance, loaded) && !game.isCloud && Game.id == activeId;

        internal static void Install() {
            if (installed || InstallError != null) return;
            var h = new Harmony("local.elin.devtools.sandbox");
            try {
                // Install these independently of the visibility of the lab window,
                // including when the game itself reopens a registered clone.
                Hook(h, typeof(Game), nameof(Game.Load), nameof(BeforeLoad), nameof(AfterLoad), nameof(LoadFinished));
                Hook(h, typeof(GameIO), nameof(GameIO.LoadGame), nameof(BeforeRead), nameof(AfterRead));
                Hook(h, typeof(Game), nameof(Game.Kill), null, nameof(AfterKill));
                Hook(h, typeof(Game), nameof(Game.Save), nameof(BeforeSave));
                Hook(h, typeof(CoreDebug), nameof(CoreDebug.UpdateInput), nameof(AllowDebugInput));
                // Scene's permadeath flow normally deletes the slot and every
                // backup. Leave the working clone available for checkpoint replay.
                Hook(h, typeof(GameIO), nameof(GameIO.DeleteGame), nameof(AllowDelete));
                Hook(h, typeof(GameIO), nameof(GameIO.MakeBackup), nameof(AllowBackup));
                Hook(h, typeof(GameIO), nameof(GameIO.PrepareSteamCloud), nameof(AllowGlobalWrite));
                Hook(h, typeof(GameIO), nameof(GameIO.DeleteEmptyGameFolders), nameof(AllowGlobalWrite));
                Hook(h, typeof(GameIO), "get_pathCurrentSave", nameof(ResolveSave));
                Hook(h, typeof(CorePath), "get_Temp", nameof(ResolveSharedTemp));
                Hook(h, typeof(IO), "get_TempPath", nameof(ResolveExportTemp));
                Hook(h, typeof(Core), nameof(Core.SaveElinIni), nameof(AllowGlobalWrite));
                foreach (string method in new[]{nameof(Steam.GetAchievement), nameof(Steam.ResetAchievement), nameof(Steam.ResetAllAchievement)})
                    Hook(h, typeof(Steam), method, nameof(AllowGlobalWrite));
                Hook(h, typeof(CoreConfig), nameof(CoreConfig.Save), nameof(AllowGlobalWrite));
                // Online posting (chat, vote, book, uploader). Nightly EA 23.365 dropped the
                // four named methods, so take whatever Send*/Upload* methods Net has instead
                // of naming them: a build without them has nothing to block here.
                foreach (MethodInfo method in NetWrites())
                    h.Patch(method, Patch(nameof(AllowGlobalWrite)));
                installed = true;
            } catch (Exception e) {
                h.UnpatchSelf();
                InstallError = e.GetBaseException().Message;
            }
        }

        static void Hook(Harmony h, Type type, string name, string prefix = null, string postfix = null, string finalizer = null) {
            MethodInfo target = AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);
            h.Patch(target, Patch(prefix), Patch(postfix), finalizer: Patch(finalizer));
        }

        internal static IEnumerable<MethodInfo> NetWrites() =>
            typeof(Net).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsGenericMethodDefinition && (m.Name.StartsWith("Send", StringComparison.Ordinal) || m.Name.StartsWith("Upload", StringComparison.Ordinal)));

        static HarmonyMethod Patch(string name) => name == null ? null : new HarmonyMethod(typeof(SandboxGuard), name);
        static bool AllowGlobalWrite() => !Isolated;
        // Built-in debug F5 deletes the unrelated "quick" slot and reassigns
        // Game.id before calling Save. Stop that specific key path at entry.
        static bool AllowDebugInput() => !Isolated || !Input.GetKeyDown(KeyCode.F5);
        // The game's load menu stays usable while a clone is open, and its own safety steps act on
        // the save the player picked there, not on the clone: "restore backup" deletes that save
        // before it copies the backup in, and loading a save from an older game version backs it
        // up first and then marks it as backed up. Blocking those two for other saves merged the
        // backup over the newer files and left the old-version save without its backup for good.
        // Only the clone's own slot is guarded here.
        static bool OwnSlot(string id) => string.Equals(id, activeId, StringComparison.OrdinalIgnoreCase);
        static bool AllowDelete(string id) => !Isolated || !OwnSlot(id);
        static bool AllowBackup(GameIndex index) => !Isolated || !OwnSlot(index.id) || (!index.cloud && Identity(EClass.game));
        static bool ResolveSave(ref string __result) { if (!Isolated) return true; __result = activePath; return false; }
        static bool ResolveSharedTemp(ref string __result) { if (!Isolated) return true; __result = tempShared; return false; }
        static bool ResolveExportTemp(ref string __result) { if (!Isolated) return true; __result = tempExport; return false; }

        static void BeforeLoad(string id, bool cloud) {
            if (!Reserved(id)) return;
            if (cloud) throw new IOException("실험 복제본은 로컬 저장 목록에서 여세요.");
            VerifyOwner(id, Slot(id));
            SandboxFiles.InspectTree(Slot(id));
            Lab.CheckSandboxSave(Slot(id));
            // Preflight the profile before Game.Load kills the running world.
            var profile = originalConfig ?? EClass.core.config;
            var plain = SandboxSnapshot.ShallowCopy(profile);
            plain.customFonts = null;
            var detached = IO.DeepCopy(plain);
            detached.customFonts = profile.customFonts == null ? null : new List<FontSource>(profile.customFonts);
            detached.cloud = false;
            detached.net.sendEvent = false;
            if (detached.input?.keys == null) throw new IOException("실험용 입력 환경설정을 준비하지 못했습니다.");
            previousInstance = EClass.game;
            nextId = id;
            nextConfig = detached;
        }

        static void BeforeRead(string id, string root, bool cloud) {
            if (!Reserved(id)) return;
            if (cloud || EClass.game != null || Isolated || id != nextId || nextConfig == null)
                throw new InvalidOperationException("이전 세계가 종료된 뒤에만 실험 복제본을 열 수 있습니다.");
            VerifyOwner(id, root);
            var fallback = new Dictionary<string,string>(ModUtil.fallbackTypes);
            activePath = Slot(id) + "/";
            tempShared = SandboxFiles.Child(Record(id), "ui-temp") + "/";
            tempExport = SandboxFiles.Child(Record(id), "export-temp");
            Directory.CreateDirectory(tempShared);
            SandboxFiles.NoLinks(tempShared);
            Directory.CreateDirectory(tempExport);
            SandboxFiles.NoLinks(tempExport);
            originalFallback = ModUtil.fallbackTypes;
            originalConfig = EClass.core.config;
            activeId = id;
            EClass.core.config = nextConfig;
            ModUtil.fallbackTypes = fallback;
            EInput.SetKeyMap(nextConfig.input.keys);
        }

        static void AfterRead(string id, Game __result) {
            if (Isolated && id == activeId) loaded = __result;
        }
        static void AfterLoad(string id) {
            if (Isolated && id == activeId && !ReferenceEquals(previousInstance, loaded) && Identity(EClass.game)) completedLoad = true;
        }
        static Exception LoadFinished(Exception __exception) {
            // Game.Load may fail after replacing core.game. Keep partial clones isolated
            // until they are killed, but never grant write permission to that instance.
            nextConfig = null;
            nextId = null;
            previousInstance = null;
            if (__exception != null && Isolated) {
                if (EClass.game == null) Restore();
            }
            return __exception;
        }
        static void AfterKill() { if (Isolated) Restore(); }

        static void Restore() {
            EClass.core.config = originalConfig;
            ModUtil.fallbackTypes = originalFallback;
            originalConfig = null;
            originalFallback = null;
            activeId = null;
            activePath = tempShared = tempExport = null;
            loaded = null;
            completedLoad = false;
            EInput.SetKeyMap(EClass.core.config.input.keys);
        }

        static bool BeforeSave(Game __instance) {
            if (!Isolated) return true;
            // Game.Save also gets called inside Scene.Init, before Game.Load returns.
            if (!Identity(__instance) || !ReferenceEquals(EClass.game, __instance)) return false;
            try {
                VerifyOwner(activeId, GameIO.pathCurrentSave);
                return true;
            } catch (Exception e) { Debug.LogError("실험 슬롯 저장 차단 · " + e.Message); return false; }
        }
    }
}
