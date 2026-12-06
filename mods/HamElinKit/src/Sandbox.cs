using System;
using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace HamElinKit {
    public sealed partial class Lab {
        enum SandboxOperation { None, Clone, Checkpoint, Reset, Initial, Unlock }
        SandboxOperation sandboxConfirm, sandboxQueued;
        Game sandboxSelection, originalGrant;
        string sandboxSelectionId, grantId;
        bool sandboxSelectionCloud, grantCloud, sandboxBusy;

        void RegisterSandbox() {
            SandboxGuard.Install();
            Page("작업 공간", "sandbox", "세이브 실험실", "현재 세계를 독립된 로컬 슬롯으로 복제하고 같은 체크포인트에서 실험을 반복합니다.", DrawSandbox);
        }

        bool SandboxOriginalAllowed => originalGrant != null && ReferenceEquals(originalGrant, EClass.game) &&
            ReferenceEquals(originalGrant, Game.Instance) && grantId == Game.id && grantCloud == originalGrant.isCloud &&
            !SandboxGuard.Isolated && !SandboxGuard.Reserved(Game.id);

        public string SlotLabel {
            get {
                if (!WorldReady) return "세계 없음";
                if (SandboxGuard.Active(EClass.game)) return "실험 복제본 · " + Game.id;
                if (SandboxGuard.Isolated || SandboxGuard.Reserved(Game.id)) return "복제본 확인 필요 · " + Game.id;
                return (EClass.game.isCloud ? "클라우드 원본" : "로컬 원본") +
                    (SandboxOriginalAllowed ? " · 수정 허용 · " : " · 읽기 전용 · ") + Game.id;
            }
        }

        public bool CanWrite(out string reason) {
            reason = null;
            if (!WorldReady || EClass.game.isKilling || !ReferenceEquals(Game.Instance, EClass.game)) reason = "세계가 완전히 열린 뒤에 실행하세요.";
            else if (sandboxBusy || sandboxQueued != SandboxOperation.None) reason = "저장 작업을 마친 뒤에 실행하세요.";
            else if (SandboxGuard.Active(EClass.game)) {
                try { SandboxGuard.VerifyOwner(Game.id, GameIO.pathCurrentSave); }
                catch (Exception e) { reason = "슬롯 검증 실패 · " + e.Message; }
            } else if (!SandboxOriginalAllowed) reason = "원본 보호 중입니다. 세이브 실험실에서 복제본을 열거나 이번 세션의 원본 수정을 허용하세요.";
            return reason == null;
        }

        public void RequestWrite(System.Action execute) {
            if (CanWrite(out string reason)) { execute(); return; }
            Note(reason);
            if (!WorldReady || sandboxBusy || sandboxQueued != SandboxOperation.None) return;
            if (!SandboxGuard.Isolated && !SandboxGuard.Reserved(Game.id)) OpenWriteGate();
            else Go("sandbox");
            // Never retain the action. Card/Point references, selection IDs and
            // scenario inputs were captured in the previous world's context.
        }

        // The click on either button is the explicit confirmation that the page flow asks for.
        void OpenWriteGate() {
            if (dialog != null) return;
            var buttons = new List<MenuItem>();
            if (SandboxGuard.InstallError == null)
                buttons.Add(new MenuItem(IcSave, "실험 복제본을 만들어 열기  (권장)", () => { ArmSandbox(SandboxOperation.Clone); sandboxQueued = SandboxOperation.Clone; }) { Checked = true });
            buttons.Add(new MenuItem(IcUnlock, "이번 세션은 원본 세이브에 직접 적용", () => { ArmSandbox(SandboxOperation.Unlock); sandboxQueued = SandboxOperation.Unlock; }) { Tint = kWarn });
            buttons.Add(new MenuItem(null, "취소", null));
            OpenDialog("원본 세이브 보호 중",
                "방금 작업은 세이브 내용을 바꿉니다. 어디에 적용할지 고르세요.\n\n" +
                "· 실험 복제본 — 지금 진행(미저장 포함)을 새 로컬 슬롯에 복제하고 그 슬롯을 엽니다. 원본은 마지막 저장 상태로 남습니다.\n" +
                "· 원본에 직접 — 이 세계를 닫을 때까지 명령이 원본에 바로 적용됩니다. 자동 저장과 클라우드 동기화가 변경을 기록할 수 있습니다.\n\n" +
                "고른 뒤 방금 작업을 한 번 더 실행하세요.", buttons.ToArray());
        }

        void ArmSandbox(SandboxOperation op) {
            sandboxSelection = EClass.game;
            sandboxSelectionId = Game.id;
            sandboxSelectionCloud = EClass.game.isCloud;
            sandboxConfirm = op;
        }

        bool SameSandboxSelection() => WorldReady && ReferenceEquals(sandboxSelection, EClass.game) &&
            ReferenceEquals(Game.Instance, EClass.game) && sandboxSelectionId == Game.id && sandboxSelectionCloud == EClass.game.isCloud;

        void SandboxTick() {
            if (originalGrant != null && (!WorldReady || !SandboxOriginalAllowed)) originalGrant = null;
            if (sandboxSelection == null) return;
            if (!SameSandboxSelection() || (!visible && sandboxQueued == SandboxOperation.None)) {
                sandboxConfirm = sandboxQueued = SandboxOperation.None;
                sandboxSelection = null;
                return;
            }
            if (sandboxQueued == SandboxOperation.None) return;
            var operation = sandboxQueued;
            sandboxConfirm = sandboxQueued = SandboxOperation.None;
            sandboxBusy = true;
            try {
                if (operation == SandboxOperation.Unlock && !SandboxGuard.Isolated && !SandboxGuard.Reserved(Game.id)) {
                    originalGrant = EClass.game;
                    grantId = Game.id;
                    grantCloud = EClass.game.isCloud;
                    Note("이 세계를 닫을 때까지 원본 수정을 허용합니다. 실행할 명령을 다시 선택하세요.");
                } else if (operation == SandboxOperation.Clone) CreateSandbox();
                else if (operation == SandboxOperation.Checkpoint) SaveSandboxCheckpoint();
                else if (operation == SandboxOperation.Reset || operation == SandboxOperation.Initial)
                    ResetSandbox(operation == SandboxOperation.Initial);
            } catch (Exception e) {
                Logger.LogError(e);
                Note("세이브 실험실 · " + e.Message);
            }
            finally { sandboxBusy = false; sandboxSelection = null; }
        }

        void DrawSandbox() {
            if (!WorldReady) { Help("불러온 세계가 없습니다.", IcInfo); return; }
            bool clone = SandboxGuard.Active(EClass.game);
            ReadRow("현재 슬롯", SlotLabel, clone ? (Color)kGood : SandboxOriginalAllowed ? (Color)kWarn : (Color)kText);
            ReadRow("저장 경로", GameIO.pathCurrentSave);
            if (SandboxGuard.InstallError != null) Help("격리 기능 초기화 실패 · " + SandboxGuard.InstallError, IcError, kBad);
            if (sandboxBusy || sandboxQueued != SandboxOperation.None) { Help("저장 작업 중…", IcSync); return; }
            if (sandboxConfirm != SandboxOperation.None && SameSandboxSelection()) {
                string warning, button;
                switch (sandboxConfirm) {
                    case SandboxOperation.Clone:
                        warning = "미저장 진행과 현재 지도를 새 로컬 슬롯에 기록하고 검증한 뒤 그 슬롯을 엽니다. 원본 슬롯의 마지막 저장 시점은 유지됩니다. 복제 직전 상태도 별도로 보관합니다.";
                        button = "현재 진행 복제 후 실험 슬롯 열기"; break;
                    case SandboxOperation.Unlock:
                        warning = "이 슬롯에 명령을 직접 적용합니다. 자동 저장과 클라우드 동기화가 원본 변경을 기록할 수 있습니다. 다시 불러오면 권한이 해제됩니다.";
                        button = "이번 세션에서 원본 수정 허용"; break;
                    case SandboxOperation.Checkpoint:
                        warning = "현재 실험 세계를 저장하고 이 상태를 새 체크포인트로 지정합니다. 이전 체크포인트를 대체합니다.";
                        button = "복제본 저장 후 체크포인트 교체"; break;
                    case SandboxOperation.Initial:
                        warning = "현재 복제본의 진행을 버리고 처음 복제했을 때의 원본 진행을 복원합니다. 지정한 체크포인트는 그대로 보관합니다.";
                        button = "최초 복제 상태로 되돌리기"; break;
                    default:
                        warning = "복제본의 저장 파일과 미저장 진행을 체크포인트 상태로 되돌리고 같은 로컬 슬롯을 다시 엽니다.";
                        button = "체크포인트로 되돌리기"; break;
                }
                Help(warning, IcWarn, kWarn);
                var confirm = sandboxConfirm;
                ButtonRow((IcCheck, button, null, () => sandboxQueued = confirm, 1, true));
                ButtonRow((null, "취소", null, () => { sandboxConfirm = SandboxOperation.None; sandboxSelection = null; }, 0, true));
                return;
            }
            if (clone) {
                string record = SandboxGuard.Record(Game.id);
                try {
                    ReadRow("복제 원본", File.ReadAllText(Path.Combine(record, "origin")));
                    string snapshot = CurrentSnapshot(record);
                    ReadRow("체크포인트", Directory.GetCreationTime(snapshot).ToString("yyyy-MM-dd HH:mm:ss"));
                } catch (Exception e) { ReadRow("체크포인트", e.Message, kBad); }
                if (Fold("sb.checkpoint", "체크포인트", IcSave)) {
                    ButtonRow((IcSave, "현재 상태를 체크포인트로", "복제본을 저장하고 이 상태를 되돌릴 지점으로 지정합니다.", () => ArmSandbox(SandboxOperation.Checkpoint), 1, true));
                    ButtonRow((IcUndo, "체크포인트 복원", "체크포인트 상태로 되돌립니다.", () => ArmSandbox(SandboxOperation.Reset), 0, true),
                        (IcHistory, "최초 복제 상태로", "처음 복제했을 때의 진행으로 되돌립니다.", () => ArmSandbox(SandboxOperation.Initial), 0, true));
                }
                Hint("지도 임시 파일·자동 저장·백업은 복제 슬롯을 사용합니다. 실험 중 게임 환경설정은 임시 사본을 사용하며 Steam 도전과제와 게임의 온라인 게시 기능은 차단됩니다. 다른 모드의 외부 저장 기능은 해당 모드의 설정을 따릅니다.\n\n원본으로 돌아가려면 게임의 불러오기 목록에서 위에 표시된 원본 슬롯을 선택하세요.");
            } else if (!SandboxGuard.Isolated && !SandboxGuard.Reserved(Game.id)) {
                Hint("세이브를 바꾸는 작업은 기본으로 잠겨 있습니다. 복제본에서 실험하거나, 이번 세션에 한해 원본 수정을 허용하세요. 복제본은 로컬·클라우드 세계의 미저장 진행까지 담습니다.");
                ButtonRow((IcSave, "로컬 실험 복제본 만들기", "현재 진행을 새 로컬 슬롯에 복제해 엽니다.", () => ArmSandbox(SandboxOperation.Clone), 1, SandboxGuard.InstallError == null));
                if (SandboxOriginalAllowed) ButtonRow((IcLock, "원본 다시 잠그기", "원본 수정 허용을 해제합니다.", () => { originalGrant = null; Note("원본 수정을 잠갔습니다."); }, 0, true));
                else ButtonRow((IcUnlock, "원본 수정 허용…", "이번 세션에 한해 원본 세이브에 직접 적용합니다.", () => ArmSandbox(SandboxOperation.Unlock), 0, true));
            } else Help("이 세계의 로컬 복제본 정보를 확인할 수 없어 명령 실행을 잠갔습니다. 게임의 로컬 불러오기 목록에서 복제본을 다시 여세요.", IcWarn, kWarn);
        }

        internal static void CheckSandboxSave(string dir) {
            var gameFile = SandboxFiles.Child(dir, "game.txt");
            var indexFile = SandboxFiles.Child(dir, "index.txt");
            var index = IO.LoadFile<GameIndex>(indexFile);
            if (index == null || index.IsCorrupted || !GameIO.CanLoad(dir))
                throw new IOException("이 버전에서 불러올 수 없는 저장 목록입니다.");
            // Deserializing Game here would mutate Game.Instance before Game.Kill.
            // Stream the JSON instead and check the game objects required by OnLoad.
            var expected = new HashSet<string> { "player", "cards", "spatials", "world" };
            using (TextReader input = IO.IsCompressed(gameFile) ? (TextReader)new StringReader(IO.Decompress(gameFile)) : File.OpenText(gameFile))
            using (var reader = new JsonTextReader(input)) {
                reader.MaxDepth = null;
                reader.DateParseHandling = DateParseHandling.None;
                if (!reader.Read() || reader.TokenType != JsonToken.StartObject) throw new IOException("세계 파일의 형식이 잘못되었습니다.");
                bool closed = false;
                while (reader.Read()) {
                    if (reader.Depth == 1 && reader.TokenType == JsonToken.PropertyName && expected.Contains((string)reader.Value)) {
                        string key = (string)reader.Value;
                        if (reader.Read() && reader.TokenType == JsonToken.StartObject) expected.Remove(key);
                    }
                    if (reader.Depth == 0 && reader.TokenType == JsonToken.EndObject) closed = true;
                }
                if (!closed || expected.Count != 0) throw new IOException("저장이 완료되지 않은 세계 파일입니다.");
            }
        }

        static string NewKey() => Guid.NewGuid().ToString("N");
        static string NewFolder(string parent, string name) {
            SandboxFiles.NoLinks(parent);
            string path = SandboxFiles.Child(parent, name);
            if (File.Exists(path) || Directory.Exists(path)) throw new IOException("같은 이름이 이미 존재합니다.");
            Directory.CreateDirectory(path);
            return path;
        }
        static string CurrentSnapshot(string record, string name = "current") {
            string pointer = SandboxFiles.Child(record, name);
            SandboxFiles.NoLinks(pointer);
            string key = File.ReadAllText(pointer);
            if (!Guid.TryParseExact(key, "N", out _)) throw new IOException("체크포인트 번호가 잘못되었습니다.");
            return SandboxFiles.Child(record, key);
        }

        void CreateSandbox() {
            if (SandboxGuard.Isolated || SandboxGuard.Reserved(Game.id) || SandboxGuard.InstallError != null)
                throw new InvalidOperationException("원본 세계에서만 복제할 수 있습니다.");
            var old = EClass.game;
            CheckSwitchState(old, false);
            string source = SandboxFiles.Child(old.isCloud ? CorePath.RootSaveCloud : CorePath.RootSave, Game.id);
            if (!SandboxFiles.Same(source, GameIO.pathCurrentSave)) throw new IOException("현재 저장 경로가 다릅니다.");
            Directory.CreateDirectory(SandboxGuard.Records);
            string id = SandboxGuard.Prefix + NewKey();
            string record = NewFolder(SandboxGuard.Records, id);
            string dest = SandboxGuard.Slot(id);
            string token = NewKey();
            bool published = false;
            try {
                File.WriteAllText(Path.Combine(record, "key"), token);
                File.WriteAllText(Path.Combine(record, "origin"), (old.isCloud ? "클라우드 / " : "로컬 / ") + Game.id);
                string stage = NewFolder(record, "stage");
                SandboxSnapshot.Capture(old, source, stage, SandboxFiles.Child(record, "resident-maps"));
                CheckSandboxSave(stage);
                var index = IO.LoadFile<GameIndex>(Path.Combine(stage, "index.txt"));
                index.id = id;
                index.cloud = index.isBackup = index.madeBackup = false;
                index.factionName = CloneTitle(index.Title);
                IO.SaveFile(Path.Combine(stage, "index.txt"), index);
                File.WriteAllText(Path.Combine(stage, SandboxFiles.Marker), token);
                WriteSnapshot(record, stage);
                File.Copy(Path.Combine(record, "current"), Path.Combine(record, "initial"));
                if (!SameSandboxSelection() || !ReferenceEquals(EClass.game, old)) throw new IOException("세계가 변경되어 복제를 중단했습니다.");
                SandboxFiles.NoLinks(CorePath.RootSave);
                Directory.Move(stage, dest);
                published = true;
                originalGrant = null;
                OpenSandbox(id, old);
                Note("로컬 실험 복제본을 열었습니다. 대상과 명령을 다시 선택하세요.");
            } finally {
                if (!published) SandboxFiles.DeleteOwned(SandboxGuard.Records, id);
            }
        }

        // The mark that tells a clone from its original in the game's own load list, in the game's language.
        static string CloneTitle(string title) => KitText.Display("[실험] ") + title;

        // Postfix of GameIO.WriteGame. Every save writes a new index.txt whose title is the name of
        // the home, so the mark from CreateSandbox was gone after the clone's first save and the
        // load list showed the clone and its original alike. Only the index of the open clone is
        // rewritten; a copy written elsewhere (feedback report, snapshot stage) is left alone.
        static void MarkCloneIndex(string root, GameIndex __result) {
            try {
                if (__result == null || !SandboxGuard.Active(EClass.game) || !SandboxFiles.Same(root, SandboxGuard.Slot(Game.id))) return;
                __result.factionName = CloneTitle(__result.Title);
                IO.SaveFile(root + "index.txt", __result);
            } catch (Exception e) {
                if (Instance) Instance.Logger.LogWarning("Clone title was not written: " + e.GetBaseException().Message);
            }
        }

        static void WriteSnapshot(string record, string source) {
            string key = NewKey();
            string checkpoint = NewFolder(record, key);
            string pointer = Path.Combine(record, "current");
            string temp = Path.Combine(record, "current-" + key);
            string previous = File.Exists(pointer) ? CurrentSnapshot(record) : null;
            bool committed = false;
            try {
                SandboxFiles.CopySlot(source, checkpoint, false);
                CheckSandboxSave(checkpoint);
                File.WriteAllText(temp, key);
                if (previous == null) File.Move(temp, pointer);
                else File.Replace(temp, pointer, null);
                committed = true;
            } finally {
                if (File.Exists(temp)) File.Delete(temp);
                if (!committed) SandboxFiles.DeleteOwned(record, key);
            }
            if (previous != null && !SandboxFiles.Same(previous, CurrentSnapshot(record, "initial")))
                SandboxFiles.DeleteOwned(record, Path.GetFileName(previous));
        }

        static void CheckSwitchState(Game game, bool reset) {
            if (game.isLoading || game.isKilling || game.player.simulatingZone || EClass.ui.IsDragging ||
                !ReferenceEquals(EClass.pc.currentZone, game.activeZone) || !ReferenceEquals(game.player.zone, game.activeZone) ||
                EClass.ui.GetLayer<LayerCover>() || LayerDrama.IsActive() || BuildMenu.Instance)
                throw new InvalidOperationException("지역 이동·연출·건설 모드를 마친 뒤 다시 시도하세요.");
            if (EClass.ui.GetLayer<Dialog>() && !(reset && game.player.deathDialog))
                throw new InvalidOperationException("게임의 대화 상자를 닫은 뒤 다시 시도하세요.");
        }

        static void OpenSandbox(string id, Game previous) {
            SandboxGuard.VerifyOwner(id, SandboxGuard.Slot(id));
            // Closing the old last-words prompt calls its onEnterInput even on
            // cancel, queues a delayed death UI and reads the active zone. On
            // an explicit reset that callback belongs solely to the dead clone.
            var death = previous.player.deathDialog && SandboxGuard.Active(previous) ? EClass.ui.GetLayer<Dialog>() : null;
            var onLastWords = death ? death.onEnterInput : null;
            if (death && death.langHint == "dialogLastword") death.onEnterInput = null;
            try {
                if (!Game.TryLoad(id, false, () => Game.Load(id, false)) ||
                    ReferenceEquals(previous, EClass.game) || !SandboxGuard.Active(EClass.game) ||
                    !SandboxFiles.Same(GameIO.pathCurrentSave, SandboxGuard.Slot(id)))
                    throw new IOException("새 게임 인스턴스와 로컬 저장 경로를 확인하지 못했습니다.");
            } finally {
                if (death && ReferenceEquals(previous, EClass.game)) death.onEnterInput = onLastWords;
            }
        }

        static string CheckedSandbox() {
            if (!SandboxGuard.Active(EClass.game)) throw new IOException("확인된 실험 복제본에서만 사용할 수 있습니다.");
            SandboxGuard.VerifyOwner(Game.id, GameIO.pathCurrentSave);
            return SandboxGuard.Record(Game.id);
        }

        void SaveSandboxCheckpoint() {
            string record = CheckedSandbox();
            if (!EClass.game.Save(silent: true)) throw new IOException("복제본 저장에 실패했습니다. 이전 체크포인트를 유지합니다.");
            if (record != CheckedSandbox()) throw new IOException("저장 중 세계가 변경되었습니다.");
            WriteSnapshot(record, GameIO.pathCurrentSave);
            Note("현재 복제본을 체크포인트로 저장했습니다.");
        }

        void ResetSandbox(bool initial) {
            string record = CheckedSandbox();
            CheckSwitchState(EClass.game, true);
            string id = Game.id;
            string dest = SandboxGuard.Slot(id);
            string stageName = "restore-" + NewKey();
            string stage = NewFolder(record, stageName);
            string previousName = "before-reset-" + NewKey();
            string previous = SandboxFiles.Child(record, previousName);
            Game old = EClass.game;
            try {
                SandboxFiles.CopySlot(CurrentSnapshot(record, initial ? "initial" : "current"), stage, false);
                CheckSandboxSave(stage);
                File.WriteAllText(Path.Combine(stage, SandboxFiles.Marker), File.ReadAllText(Path.Combine(record, "key")));
                CheckedSandbox();
                SandboxFiles.InspectTree(dest);
                Directory.Move(dest, previous);
                try { Directory.Move(stage, dest); }
                catch { Directory.Move(previous, dest); throw; }
                try { OpenSandbox(id, old); }
                catch (Exception e) {
                    if (ReferenceEquals(EClass.game, old) && !old.isKilling) {
                        Directory.Move(dest, stage);
                        try { Directory.Move(previous, dest); }
                        catch { Directory.Move(stage, dest); throw; }
                        throw new IOException("복원을 취소하고 기존 슬롯 파일을 복구했습니다. " + e.Message, e);
                    }
                    // A failing game load can leave a partial Game object alive.
                    // Keep its files paired with it and preserve the old files separately.
                    throw new IOException("복원이 완료되지 않았습니다. 복원 전 복제본을 보존했습니다. " + previous + " · " + e.Message, e);
                }
                SandboxFiles.DeleteOwned(record, previousName);
                Note("체크포인트를 복원했습니다. 대상과 명령을 다시 선택하세요.");
            } finally { SandboxFiles.DeleteOwned(record, stageName); }
        }
    }
}
