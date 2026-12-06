using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        private const string WMap = "world.map", WTile = "world.tile", WPath = "world.path",
            WZone = "world.zone", WDungeon = "world.dungeon", WWeather = "world.weather";

        private static int WNumber(string text, string label, int min, int max)
        {
            int n;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < min || n > max)
                throw new ArgumentException(label + " 값은 " + min + " ~ " + max + " 사이의 정수여야 합니다.");
            return n;
        }

        private static T WFind<T>(IEnumerable<T> rows, Func<T, bool> matches, string label) where T : class
        {
            T row = rows.FirstOrDefault(matches);
            if (row == null) throw new ArgumentException(label + " 목록에서 유효한 항목을 선택하세요.");
            return row;
        }

        private static string WFlag(bool value) { return value ? "예" : "아니요"; }
        private static string WPos(Point p) { return "(" + p.x + ", " + p.z + ")"; }
        private Point WPoint(bool local = false)
        {
            var p = TargetPoint;
            if (p == null || !p.IsValid || !EClass._map.bounds.Contains(p))
                throw new InvalidOperationException("현재 지도 경계 안의 좌표를 선택하세요.");
            if (local && EClass._zone.IsRegion) throw new InvalidOperationException("지역에 진입한 뒤 사용할 수 있습니다.");
            return p;
        }

        private static string WLines(IEnumerable<string> lines)
        {
            var result = string.Join("\n", lines.ToArray());
            return result.Length == 0 ? "표시할 항목이 없습니다." : result;
        }

        private static Choice WTileChoice(TileRow r)
        {
            return new Choice(r.id.ToString(), r.GetName(), r.alias + " · " + r.category);
        }

        private static Arg WMatArg() { return new Arg("재질 ID", "", "비우면 타일 기본 재질", "world.materials"); }

        private void WWorldCatalog(string id, Func<IEnumerable<Choice>> getChoices)
        {
            Catalog(id, () => WorldReady ? getChoices() : Enumerable.Empty<Choice>());
        }

        private static int WMaterial(TileRow tile, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return tile.DefaultMaterial.id;
            int id = WNumber(text, "재질 ID", 0, int.MaxValue);
            if (!EClass.sources.materials.map.ContainsKey(id)) throw new ArgumentException("등록된 재질 ID를 선택하세요.");
            return id;
        }

        private void RegisterWorld()
        {
            Catalog("world.floors", () => EClass.sources.floors.rows.Where(r => r.id > 0).Select(WTileChoice));
            Catalog("world.blocks", () => EClass.sources.blocks.rows.Where(r => r.id > 0).Select(WTileChoice));
            Catalog("world.objs", () => EClass.sources.objs.rows.Where(r => r.id > 0).Select(WTileChoice));
            Catalog("world.materials", () => EClass.sources.materials.rows.Select(r => new Choice(r.id.ToString(), r.GetName(), r.alias)));
            WWorldCatalog("world.zones", () => EClass.game.spatials.Zones.Where(z => z.source != null).Select(z =>
                new Choice(z.uid.ToString(), z.NameWithLevel, z.id + " · " + (z.isKnown ? "발견" : "미발견"))));
            WWorldCatalog("world.weatherTypes", () => Enum.GetValues(typeof(Weather.Condition)).Cast<Weather.Condition>()
                .Where(c => c != Weather.Condition.None).Select(c => new Choice(c.ToString(), EClass.world.weather.GetName(c))));
            Page("지도·월드", WMap, "지도 현황", "현재 지역의 지도 경계와 선택한 칸의 구성물을 확인합니다.");
            Cmd(WMap, "world.map.info", "지도 요약", "현재 지도에 로드된 수치", false, a =>
            {
                var m = EClass._map;
                var b = m.bounds;
                return EClass._zone.NameWithLevel + " · " + EClass._zone.id + "\n경계 (" + b.x + ", " + b.z + ") ~ (" + b.maxX + ", " + b.maxZ +
                    ") · " + b.Width + " × " + b.Height + "\n캐릭터 " + m.charas.Count + " · 물건 " + m.things.Count +
                    " · 방 " + m.rooms.listRoom.Count + " · 구역 " + m.rooms.listArea.Count + "\n플레이어 " + WPos(EClass.pc.pos) + " · 실내 " + WFlag(m.IsIndoor);
            });
            Cmd(WMap, "world.map.contents", "선택 칸의 개체", "UID와 설치 상태를 표시합니다.", false, a =>
            {
                var p = WPoint();
                return WPos(p) + "\n" + WLines(p.Charas.Select(c => "캐릭터 · " + c.Name + " · " + c.uid)
                    .Concat(p.Things.Select(t => (t.IsInstalled ? "설치물" : "물건") + " · " + t.Name + " · " + t.uid)));
            });
            Cmd(WMap, "world.map.reveal", "주변 탐색 표시", "선택한 칸을 중심으로 사각 범위를 탐색한 상태로 표시합니다.", true, a =>
            {
                var p = WPoint(true);
                int r = WNumber(a[0], "반경", 0, 32), changed = 0;
                var map = EClass._map;
                for (int z = Math.Max(map.bounds.z, p.z - r); z <= Math.Min(map.bounds.maxZ, p.z + r); z++)
                    for (int x = Math.Max(map.bounds.x, p.x - r); x <= Math.Min(map.bounds.maxX, p.x + r); x++)
                        if (!map.cells[x, z].isSeen) { map.SetSeen(x, z); changed++; }
                return "새로 탐색한 칸 " + changed;
            }, new Arg("반경 (칸)", "4"));

            Page("지도·월드", WTile, "지형·타일", "바닥·벽·지형 오브젝트를 선택한 한 칸에 적용합니다.");
            Cmd(WTile, "world.tile.info", "지형 검사", "레이어별 ID와 재질을 표시합니다.", false, a =>
            {
                var p = WPoint(); var c = p.cell;
                return WPos(p) + " · 높이 " + c.height + "\n바닥 " + c.GetFloorName() + " [" + c._floor + "/" + c._floorMat +
                    "]\n벽 " + (p.HasBlock ? c.GetBlockName() : "없음") + " [" + c._block + "/" + c._blockMat + "]\n오브젝트 " +
                    (p.HasObj ? c.GetObjName() : "없음") + " [" + c.obj + "/" + c.objMat + "]\n발판 " +
                    (p.HasBridge ? c.GetBridgeName() : "없음") + " · 물 " + WFlag(p.IsWater) + " · 통행 차단 " + WFlag(p.IsBlocked);
            });
            Cmd(WTile, "world.tile.floor", "바닥 칠하기", "선택한 칸의 바닥과 재질을 교체합니다.", true, a =>
            {
                var p = WPoint(true);
                var r = WFind(EClass.sources.floors.rows, v => v.id > 0 && v.id.ToString() == a[0], "바닥");
                int material = WMaterial(r, a[1]), direction = WNumber(a[2], "방향", 0, 3);
                if (p.HasObj && p.sourceObj.tileType.RemoveOnFloorChange) p.SetObj();
                EClass._map.SetFloor(p.x, p.z, material, r.id, direction);
                p.cell.isModified = true;
                return WPos(p) + " 바닥 · " + p.cell.GetFloorName();
            }, new Arg("바닥 ID", "", "", "world.floors"), WMatArg(), new Arg("방향 (0~3)", "0"));
            Catalog("world.blockDirections", () => blockDirections.Select((d,i) => new Choice(d,blockDirectionLabels[i])));
            Cmd(WTile, "world.tile.block", "벽 세우기", "자동은 상하좌우 벽과 울타리를 잇고, 숫자는 해당 칸의 방향을 고정합니다.", true, a =>
            {
                var p = WPoint(true);
                if (p.HasChara || p.Things.Any(t => t.IsInstalled)) throw new InvalidOperationException("캐릭터나 설치물이 없는 칸을 선택하세요.");
                var r = WFind(EClass.sources.blocks.rows, v => v.id > 0 && v.id.ToString() == a[0], "벽");
                if (p.HasObj && !p.sourceObj.tileType.CanBuiltOnBlock) throw new InvalidOperationException("이 오브젝트 위에는 벽을 세울 수 없습니다.");
                bool auto = a[2] == "auto";
                bool wasWall = p.HasWallOrFence;
                int dir = auto ? (r.tileType.IsWallOrFence ? ConnectedDirection(p.cell) : 0) : WNumber(a[2], "방향", 0, 3);
                int material = WMaterial(r, a[1]);
                if (p.cell._block != r.id || p.cell._blockMat != material || p.cell.blockDir != dir) {
                    EClass._map.SetBlock(p.x, p.z, material, r.id, dir);
                    p.cell.isModified = true;
                }
                if (auto && (wasWall || r.tileType.IsWallOrFence)) ConnectNeighbors(p);
                return WPos(p) + " 벽 · " + p.cell.GetBlockName();
            }, new Arg("벽 ID", "", "", "world.blocks"), WMatArg(), new Arg("연결 방향", "auto", "", "world.blockDirections"));
            Cmd(WTile, "world.tile.eraseConnected", "벽 지우고 다시 연결", "벽을 지운 뒤 이웃 벽과 울타리의 방향을 맞춥니다.", true, a => {
                var p = WPoint(true);
                if (!p.HasBlock) return "이 칸에는 벽이 없습니다.";
                bool wasWall = p.HasWallOrFence;
                p.SetBlock();
                p.cell.isModified = true;
                if (wasWall) ConnectNeighbors(p);
                return WPos(p) + " 벽 제거";
            });
            Cmd(WTile, "world.tile.clearBlock", "벽 지우기", "선택한 칸의 벽을 제거합니다.", true, a =>
            {
                var p = WPoint(true);
                if (!p.HasBlock) return "이 칸에는 벽이 없습니다.";
                p.SetBlock(); p.cell.isModified = true; return WPos(p) + " 벽 제거";
            });
            Cmd(WTile, "world.tile.object", "지형 오브젝트 배치", "빈 칸에 지도 오브젝트를 배치합니다. 식물에는 씨앗 품질을 부여하지 않습니다.", true, a =>
            {
                var p = WPoint(true);
                if (p.HasObj || p.HasBlock || p.HasChara || p.Things.Any(t => t.IsInstalled))
                    throw new InvalidOperationException("벽·식물·캐릭터·설치물이 없는 칸을 선택하세요.");
                var r = WFind(EClass.sources.objs.rows, v => v.id > 0 && v.id.ToString() == a[0], "오브젝트");
                p.SetObj(r.id, 1, WNumber(a[1], "방향", 0, 3));
                p.cell.isModified = true;
                return WPos(p) + " · " + p.cell.GetObjName();
            }, new Arg("오브젝트 ID", "", "", "world.objs"), new Arg("방향 (0~3)", "0"));
            Cmd(WTile, "world.tile.clearObject", "지형 오브젝트 지우기", "식물·광맥 등 해당 칸의 오브젝트를 드롭 없이 지웁니다.", true, a =>
            {
                var p = WPoint(true); if (!p.HasObj) return "이 칸에는 지형 오브젝트가 없습니다.";
                p.SetObj(); p.cell.isModified = true; return WPos(p) + " 오브젝트 제거";
            });
            Cmd(WTile, "world.tile.mine", "도구로 채굴", "손에 든 도구로 선택한 벽의 채굴 작업을 시작합니다.", true, a =>
            {
                var p = WPoint(true);
                if (!TaskMine.CanMine(p, EClass.pc.Tool)) throw new InvalidOperationException("선택한 벽에 사용할 수 있는 채굴 도구를 손에 드세요.");
                return WStartTool(new TaskMine { pos = p.Copy() }, "채굴");
            });
            Cmd(WTile, "world.tile.dig", "도구로 바닥 파기", "삽으로 바닥이나 발판을 파는 작업을 시작합니다.", true, a =>
            {
                var p = WPoint(true);
                if (EClass.pc.Tool == null || !EClass.pc.Tool.HasElement(230)) throw new InvalidOperationException("굴착 도구를 손에 드세요.");
                return WStartTool(new TaskDig { pos = p.Copy(), mode = TaskDig.Mode.RemoveFloor }, "굴착");
            });

            Page("지도·월드", WPath, "경로·이동", "플레이어의 이동 능력으로 경로를 검사하거나 실제 이동을 시작합니다.");
            Cmd(WPath, "world.path.find", "경로 계산", "출발점에서 목표까지 처음 20개 좌표를 표시합니다.", false, a =>
            {
                var p = WPoint(); var origin = EClass.pc.pos;
                if (origin.Equals(p)) return "목표가 현재 위치입니다.";
                var path = PathManager.Instance.RequestPathImmediate(origin, p, EClass.pc);
                if (!path.HasPath) return WPos(origin) + " → " + WPos(p) + " · 도달 경로 없음";
                return "경로 노드 " + path.nodes.Count + "\n" + string.Join(" → ", path.nodes.AsEnumerable().Reverse().Take(20)
                    .Select(n => "(" + n.X + ", " + n.Z + ")").ToArray());
            });
            Cmd(WPath, "world.path.walk", "선택 좌표로 걷기", "게임 이동 AI가 경로를 따라갑니다.", true, a =>
            {
                var p = WPoint();
                if (p.Equals(EClass.pc.pos)) return "현재 위치입니다.";
                if (!PathManager.Instance.RequestPathImmediate(EClass.pc.pos, p, EClass.pc).HasPath) return "도달 가능한 경로가 없습니다.";
                EClass.pc.SetAI(new AI_Goto(p.Copy(), 0)); return WPos(p) + " 이동 시작";
            });

            Page("지도·월드", WZone, "지역·여행", "월드에 등록된 지역을 UID로 검색합니다. 이동 시 게임의 지역 전환 및 자동 저장 규칙이 적용됩니다.");
            Cmd(WZone, "world.zone.inspect", "지역 상세", "빈 UID는 현재 지역입니다.", false, a =>
            {
                var z = WZoneById(a[0]);
                return z.NameWithLevel + " · " + z.id + " · UID " + z.uid + "\n월드 좌표 (" + z.x + ", " + z.y + ") · 층 " +
                    z.lv + " · 위험도 " + z.DangerLv + "\n소속 지역 " + (z.ParentZone == null ? "없음" : z.ParentZone.Name) +
                    " · 발견 " + WFlag(z.isKnown) + " · 소속 거점 " + WFlag(z.IsPCFaction);
            }, new Arg("지역 UID", "", "비우면 현재 지역", "world.zones"));
            Cmd(WZone, "world.zone.travel", "등록 지역으로 이동", "기존 지역을 목적지로 지정합니다.", true, a =>
            {
                var z = WZoneById(a[0]);
                if (z == EClass._zone) return "이미 해당 지역에 있습니다.";
                if (z.id == "somewhere" || z.IsClosed || z.IsInstance) throw new InvalidOperationException("폐쇄 지역이나 임시 인스턴스로 직접 이동할 수 없습니다.");
                string name = z.NameWithLevel;
                EClass.pc.MoveZone(z); return name + " 이동 요청";
            }, new Arg("목적지 UID", "", "", "world.zones"));

            Page("지도·월드", WDungeon, "던전·계단", "현재 층의 보스와 출입구를 조사하고 선택 좌표의 계단을 사용합니다.");
            Catalog("world.siteTypes", () => EClass.sources.zones.rows.Where(r => r.id == "dungeon_water" ||
                (r.tag.Contains("random") && !r.tag.Contains("debug"))).Select(r => new Choice(r.id, r.GetName(), r.idBiome)));
            Cmd(WDungeon, "world.dungeon.createSite", "월드 좌표에 네피아 생성", "월드 지도에서 기존 지역이 없는 생성 가능 지형을 고르세요. 수중 네피아는 바다에 생성됩니다.", true, a =>
            {
                var p = WPoint(); var region = EClass._zone as Region;
                if (region == null) throw new InvalidOperationException("월드 지도에서 목적지를 선택하세요.");
                string type = a[0].Trim();
                bool water = region.elomap.IsWater(p.eloX, p.eloY);
                if (type.Length == 0 && water) type = "dungeon_water";
                if (type.Length != 0 && !EClass.sources.zones.rows.Any(r => r.id == type &&
                    (r.id == "dungeon_water" || (r.tag.Contains("random") && !r.tag.Contains("debug")))))
                    throw new ArgumentException("네피아 종류 목록에서 선택하세요.");
                if (water != (type == "dungeon_water") || !region.elomap.CanBuildSite(p.eloX, p.eloY, 0, water ? ElomapSiteType.NefiaWater : ElomapSiteType.Nefia))
                    throw new InvalidOperationException("선택한 지형에는 해당 네피아를 배치할 수 없습니다.");
                var z = region.CreateRandomSite(new Point(p.eloX, p.eloY), type, true, WNumber(a[1], "위험도", 0, 1000));
                return z.NameWithLevel + " 생성 · UID " + z.uid + " · 위험도 " + z.DangerLv + " · 지도 " + WPos(p);
            }, new Arg("네피아 종류", "", "비우면 지형에 맞춰 자동 선택", "world.siteTypes"), new Arg("위험도", "0", "0은 게임이 결정"));
            Cmd(WDungeon, "world.dungeon.info", "층·출입구 검사", "출입구 위치와 연결된 지역 UID를 표시합니다.", false, a =>
            {
                var z = EClass._zone;
                return z.NameWithLevel + " · 위험도 " + z.DangerLv + " · 보스 " + (z.Boss == null ? "없음" : z.Boss.Name) +
                    "\n" + WLines(EClass._map.things.Where(t => t.IsInstalled && t.trait is TraitNewZone)
                    .Select(t => WPos(t.pos) + " · " + t.Name + " · " + (t.c_uidZone == 0 ? "연결 미생성" : "UID " + t.c_uidZone)));
            });
            Cmd(WDungeon, "world.dungeon.stairs", "선택한 계단 사용", "현재 지역의 설치된 계단으로 층을 이동합니다. 미생성 층은 게임이 생성합니다.", true, a =>
            {
                var p = WPoint(true);
                if (!EClass._zone.AllowNewZone) throw new InvalidOperationException("이 지역에서는 층을 이동할 수 없습니다.");
                var t = WFind(p.Things, v => v.IsInstalled && v.trait is TraitStairs, "설치된 계단이 있는 좌표");
                ((TraitStairs)t.trait).MoveZone();
                return t.Name + " 이동 요청 · 확인 창이 뜨면 게임에서 선택하세요.";
            });

            Page("지도·월드", WWeather, "날씨·시간", "계절과 지역의 고정 날씨를 반영합니다. 시간 경과는 시뮬레이션을 실행합니다.");
            Cmd(WWeather, "world.weather.inspect", "날씨와 예보", "현재 게임 날짜와 이미 생성된 예보를 표시합니다.", false, a =>
            {
                var w = EClass.world.weather;
                return WDate() + " · " + w.GetName() + " · 남은 시간 " + w.duration + "\n지역 고정 날씨 " + (EClass._map.config.fixedCondition == Weather.Condition.None ?
                    "없음" : w.GetName(EClass._map.config.fixedCondition)) + "\n" + WLines(w.forecasts.Select(f => w.GetName(f.condition) + " · " + f.duration + "시간"));
            });
            Cmd(WWeather, "world.weather.set", "날씨 변경", "월드 날씨를 설정합니다. 강수 형태는 계절과 지역에 따라 바뀝니다.", true, a =>
            {
                Weather.Condition c;
                if (!Enum.TryParse(a[0], true, out c) || !Enum.IsDefined(typeof(Weather.Condition), c) || c == Weather.Condition.None)
                    throw new ArgumentException("목록에서 날씨를 선택하세요.");
                if (EClass._map.config.fixedCondition != Weather.Condition.None) throw new InvalidOperationException("날씨가 고정된 지역입니다.");
                var w = EClass.world.weather;
                w.SetCondition(c, WNumber(a[1], "지속 시간", 1, 720));
                EClass.screen.RefreshWeather();
                return w.GetName() + " · " + w.duration + "시간";
            }, new Arg("날씨", "Fine", "", "world.weatherTypes"), new Arg("지속 시간", "12"));
            Cmd(WWeather, "world.time.advance", "게임 시간 진행", "최대 하루. 시간대 변경, 지역 시뮬레이션, 퀘스트 기한이 함께 진행됩니다.", true, a =>
            {
                int minutes = WNumber(a[0], "분", 1, 1440);
                EClass.world.date.AdvanceMin(minutes); return WDate();
            }, new Arg("경과 시간 (분)", "60"));
            RegisterWorldLife();
            RegisterWorldStory();
        }

        private static int ConnectedDirection(Cell cell)
        {
            bool Wall(Cell c) => c != Cell.Void && EClass._map.bounds.Contains(c.x,c.z) && c.sourceBlock.tileType.IsWallOrFence;
            // Elin draws two edges of the tile. The left and back neighbors share
            // the ends of this tile's segments. Front and right draw their own links.
            bool left = Wall(cell.Left), back = Wall(cell.Back);
            if (left || back) return left && back ? 2 : back ? 1 : 0;
            return Wall(cell.Front) && !Wall(cell.Right) ? 1 : 0;
        }

        private static void ConnectNeighbors(Point p)
        {
            var map = EClass._map;
            void Update(int x, int z) {
                if (!map.bounds.Contains(x,z)) return;
                var c = map.cells[x,z];
                if (!c.sourceBlock.tileType.IsWallOrFence || c.hasDoor) return;
                int dir = ConnectedDirection(c);
                if (c.blockDir == dir) return;
                map.SetBlockDir(x,z,dir);
                c.isModified = true;
                map.OnSetBlockOrDoor(x,z);
                map.RefreshNeighborTiles(x,z);
            }
            Update(p.x-1,p.z); Update(p.x+1,p.z);
            Update(p.x,p.z-1); Update(p.x,p.z+1);
        }

        private static string WDate()
        {
            var d = EClass.world.date;
            return d.year + "년 " + d.month + "월 " + d.day + "일 " + d.hour.ToString("00") + ":" + d.min.ToString("00");
        }

        private static string WStartTool(BaseTaskHarvest task, string label)
        {
            var pc = EClass.pc;
            task.SetOwner(pc);
            var hit = task.GetHitResult();
            if (hit != HitResult.Valid && hit != HitResult.Warning) throw new InvalidOperationException("이 대상에는 해당 도구를 사용할 수 없습니다.");
            task.SetTarget(pc);
            if (task.IsTooHard) throw new InvalidOperationException("도구의 성능이 부족합니다.");
            AM_Adv.actCount = 0;
            pc.SetAI(task);
            return WPos(task.pos) + " · " + label + " 시작";
        }

        private static Zone WZoneById(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return EClass._zone;
            int id = WNumber(value, "지역 UID", 0, int.MaxValue);
            var z = EClass.game.spatials.Find(id);
            if (z == null || z.source == null) throw new ArgumentException("등록된 지역 UID를 선택하세요.");
            return z;
        }
    }
}
