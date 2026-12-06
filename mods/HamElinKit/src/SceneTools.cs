using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Tools that act on the map while the editor is open, and the commands behind them.
    public sealed partial class Lab {
        enum Tool { Play, Select, Place, Paint, Erase, Terrain }
        Tool tool=Tool.Select;
        Point hoverPoint,lastPaint,clickPoint;
        List<Card> clickStack;
        int clickIndex;
        bool sceneDown,guideBroken;
        // spawn options shared by the browser, the inspector and the place tool
        int spQty=1,spEnc,spBless=2,spLv;
        string spMat="";
        bool spIdentify=true;
        int chLv,chCount=1,chHost;
        string tileMat="";
        int tileDir,blockMode,statPower=100;
        static readonly string[] blockDirections={"auto","0","1","2","3"};
        static readonly string[] blockDirectionLabels={"자동","0","1","2","3"};
        string ClearBlockCommand => blockMode==0 ? "world.tile.eraseConnected" : "world.tile.clearBlock";
        float fxScale=1f,sndVolume=0.7f;
        static readonly string[] blessIds={"-2","-1","0","1"},blessNames={"타락","저주","일반","축복"};
        static readonly string[] hostIds={"","1","3","5","8"},hostNames={"기본","적대","중립","우호","동맹"};

        static Vector2 GuiMouse(){var m=Input.mousePosition;return new Vector2(m.x,Screen.height-m.y);}
        void SetTarget(Point p,Card c){pickedPoint=p?.Copy();pickedCard=c;}
        static string CardKey(Card c)=>c==EClass.pc?"pc":c.uid.ToString(CultureInfo.InvariantCulture);

        // Runs a registered command with explicit values through the same write gate, log and
        // scenario recording as the forms.
        bool Do(string id,params string[] values) {
            if(!commands.TryGetValue(id,out var c)){Note("실패 · 등록되지 않은 작업 "+id);return false;}
            return RunCommand(c,values,false);
        }

        void SceneTick() {
            if(!visible||!WorldReady){hoverPoint=null;heightStroke=null;return;}
            if(sel.Kind==SelKind.Card&&sel.Card!=null&&!sel.Card.isDestroyed&&sel.Card.ExistsOnMap) {
                if(pickedPoint==null||!pickedPoint.Equals(sel.Card.pos))pickedPoint=sel.Card.pos.Copy();
                pickedCard=sel.Card;
            }
            var m=GuiMouse();
            bool inView=!OverUi(m)&&viewRect.Contains(m)&&!gameUi;
            hoverPoint=inView&&Scene.HitPoint.IsValid?Scene.HitPoint:null;
            HeightTick();
            if(guideBroken)return;
            try {
                var screen=EClass.screen;
                if(screen==null||!screen.guide||screen.guide.passGuideFloor==null)return;
                var pass=screen.guide.passGuideFloor;
                Point marked=sel.Kind==SelKind.Tile?sel.Tile:sel.Kind==SelKind.Card&&sel.Card.ExistsOnMap?sel.Card.pos:null;
                if(marked!=null&&marked.IsValid)pass.Add(marked,7f,0f);
                if(tool==Tool.Terrain) {
                    var center=HeightBrushCenter();
                    if(center!=null&&!EClass._zone.IsRegion)EClass._map.ForeachSphere(center.x,center.z,HeightRadius(),p=>pass.Add(p,(float)(int)HitResult.Valid,0f));
                } else if(hoverPoint!=null&&tool!=Tool.Play&&(marked==null||!marked.Equals(hoverPoint)))
                    pass.Add(hoverPoint,tool==Tool.Erase?(float)(int)HitResult.Invalid:tool==Tool.Select?(float)(int)HitResult.Default:(float)(int)HitResult.Valid,0f);
            } catch(Exception ex) { guideBroken=true;Logger.LogWarning("칸 강조 표시를 끕니다. "+ex.Message); }
        }
        string HoverInfo() {
            if(!WorldReady)return null;
            if(gameUi)return "게임 창 위 · 클릭이 게임으로 전달됩니다";
            var p=hoverPoint;
            if(p==null||!p.IsValid)return null;
            try {
                string text="("+p.x+", "+p.z+")  "+p.cell.GetFloorName();
                if(p.HasBlock)text+=" · "+p.cell.GetBlockName();
                if(p.HasObj)text+=" · "+p.cell.GetObjName();
                var chara=p.Charas!=null&&p.Charas.Count>0?p.Charas[0]:null;
                if(chara!=null)text+="  ▸ "+chara.Name;
                else if(p.Things!=null&&p.Things.Count>0)text+="  ▸ "+p.Things[p.Things.Count-1].Name+(p.Things.Count>1?" 외 "+(p.Things.Count-1):"");
                if(tool==Tool.Terrain)text+="  · 지형 높이 "+p.cell.height;
                return text;
            } catch(Exception) { return null; }
        }
        void FocusSelection() {
            if(!WorldReady)return;
            try {
                if(sel.Kind==SelKind.Card&&sel.Card!=null&&sel.Card.ExistsOnMap)EClass.screen.Focus(sel.Card.pos);
                else if(sel.Kind==SelKind.Card&&sel.Card?.GetRootCard()?.ExistsOnMap==true)EClass.screen.Focus(sel.Card.GetRootCard().pos);
                else if(sel.Kind==SelKind.Tile)EClass.screen.Focus(sel.Tile);
                else EClass.screen.FocusPC();
            } catch(Exception ex) { Note("실패 · 화면 이동 · "+ex.Message); }
        }
        void DrawSceneOverlay() {
            if(!Painting||!WorldReady||gameUi||OverUi(Event.current.mousePosition)||!viewRect.Contains(Event.current.mousePosition))return;
            if(dragAsset!=null||brush==null||(tool!=Tool.Place&&tool!=Tool.Paint))return;
            var m=Event.current.mousePosition;float n=S(32);
            DrawThumb(new Rect(m.x+S(14),m.y+S(10),n,n),AssetThumb(brush),0.8f);
        }
        void HandleScene() {
            var e=Event.current;
            if(e.rawType==EventType.MouseUp)sceneDown=false;
            if(!WorldReady||dragAsset!=null)return;
            bool inView=!OverUi(e.mousePosition)&&viewRect.Contains(e.mousePosition)&&(!gameUi||sceneDown);
            if(e.type==EventType.MouseDown&&inView) {
                GUIUtility.keyboardControl=0;
                if(tool==Tool.Play||e.button>1)return;
                var p=Scene.HitPoint;
                e.Use();
                if(!p.IsValid)return;
                if(e.button==1) {
                    if(tool!=Tool.Select)tool=Tool.Select;
                    else OpenSceneMenu(p.Copy(),e.mousePosition);
                    return;
                }
                sceneDown=true;lastPaint=null;
                SceneAct(p.Copy());
            } else if(e.type==EventType.MouseDrag&&sceneDown&&e.button==0) {
                e.Use();
                if(tool==Tool.Terrain){DragHeightStroke();return;}
                if(!inView||(tool!=Tool.Paint&&tool!=Tool.Erase)||!Scene.HitPoint.IsValid||PopupOpen){lastPaint=null;return;}
                DragPaint(Scene.HitPoint.Copy());
            }
        }
        void DragPaint(Point end) {
            if(lastPaint==null){SceneAct(end);return;}
            if(lastPaint.Equals(end))return;
            if(tool!=Tool.Paint || brush?.Kind!="block" || blockMode!=0){SceneAct(end);return;}
            // A fast drag may skip mouse samples. Visit cardinal neighbors in stroke order.
            int x=lastPaint.x,z=lastPaint.z;
            int dx=Math.Abs(end.x-x),dz=Math.Abs(end.z-z);
            int sx=Math.Sign(end.x-x),sz=Math.Sign(end.z-z),ix=0,iz=0;
            while(ix<dx || iz<dz) {
                if((2*ix+1)*dz <= (2*iz+1)*dx){x+=sx;ix++;}
                else {z+=sz;iz++;}
                SceneAct(new Point(x,z));
                if(PopupOpen)break;
            }
        }
        void SceneAct(Point p) {
            switch(tool) {
                case Tool.Select: SelectAt(p);break;
                case Tool.Place: if(brush==null)tool=Tool.Select;else DropAsset(brush,p);break;
                case Tool.Paint: lastPaint=p;if(brush==null)tool=Tool.Select;else PaintTile(brush,p);break;
                case Tool.Erase: lastPaint=p;EraseTile(p);break;
                case Tool.Terrain: StartHeightStroke(p);break;
            }
        }
        // Repeated clicks on one tile walk through everything stacked there, ending on the tile itself.
        void SelectAt(Point p) {
            var stack=new List<Card>();
            if(p.Charas!=null)stack.AddRange(p.Charas.Where(c=>c!=null&&!c.isDestroyed));
            if(p.Things!=null)for(int i=p.Things.Count-1;i>=0;i--)if(p.Things[i]!=null&&!p.Things[i].isDestroyed)stack.Add(p.Things[i]);
            if(clickPoint!=null&&clickPoint.Equals(p)&&clickStack!=null&&clickStack.SequenceEqual(stack))clickIndex=(clickIndex+1)%(stack.Count+1);
            else clickIndex=0;
            clickPoint=p;clickStack=stack;
            if(clickIndex<stack.Count)SelectCard(stack[clickIndex]);
            else Select(new Sel{Kind=SelKind.Tile,Tile=p});
        }
        void DropAsset(Asset a,Point p) {
            if(dialog!=null||!WorldReady||p==null||!p.IsValid)return;
            SetTarget(p,null);
            switch(a.Kind) {
                case "thing": SpawnThing(a,"ground",spQty);break;
                case "chara": SpawnChara(a,chCount);break;
                case "floor": case "block": case "obj": PaintTile(a,p);break;
                case "stat": {
                    var c=p.Charas!=null&&p.Charas.Count>0?p.Charas[0]:null;
                    if(c==null)Note("실패 · 상태를 적용할 인물이 그 칸에 없습니다.");
                    else Do("ct.states.apply",CardKey(c),a.Id,statPower.ToString());
                    break;
                }
                case "effect": Do("render.effect",a.Id,fxScale.ToString("0.##",CultureInfo.InvariantCulture));break;
                case "element": Do("ct.ability.cast","pc",a.Id,"point");break;
                case "sound": QuickUse(a);break;
            }
        }
        void SpawnThing(Asset a,string dest,int quantity) {
            if(Do("lab.thing.spawn",a.Id,quantity.ToString(),spMat,dest,blessIds[spBless],spEnc.ToString(),spIdentify?"1":"0",spLv.ToString()))TouchRecent(a);
        }
        void SpawnChara(Asset a,int count) {
            if(Do("lab.chara.spawn",a.Id,chLv.ToString(),hostIds[chHost],count.ToString()))TouchRecent(a);
        }
        void PaintTile(Asset a,Point p) {
            if(dialog!=null||!WorldReady||p==null||!p.IsValid)return;
            SetTarget(p,null);
            bool ok=false;
            string dir=tileDir.ToString();
            if(a.Kind=="floor") {
                if(p.sourceFloor.id.ToString()==a.Id&&tileMat.Length==0&&p.cell.floorDir==tileDir)return;
                ok=Do("world.tile.floor",a.Id,tileMat,dir);
            } else if(a.Kind=="block") {
                ok=Do("world.tile.block",a.Id,tileMat,blockDirections[blockMode]);
            } else if(a.Kind=="obj") {
                if(p.HasObj&&p.sourceObj.id.ToString()==a.Id)return;
                if(p.HasObj&&!Do("world.tile.clearObject"))return;
                ok=Do("world.tile.object",a.Id,dir);
            }
            if(ok)TouchRecent(a);
        }
        void EraseTile(Point p) {
            if(dialog!=null||!WorldReady||p==null||!p.IsValid)return;
            SetTarget(p,null);
            if(p.HasObj)Do("world.tile.clearObject");
            else if(p.HasBlock)Do(ClearBlockCommand);
        }
        // Default action for a double-click in the browser.
        void QuickUse(Asset a) {
            if(a.Kind=="sound"){if(WorldReady)Do("render.sound",a.Id,sndVolume.ToString("0.##",CultureInfo.InvariantCulture),"4","0");else Note("게임을 불러온 뒤 재생할 수 있습니다.");TouchRecent(a);return;}
            if(!WorldReady){Note("게임을 불러오면 사용할 수 있습니다.");return;}
            switch(a.Kind) {
                case "thing": SpawnThing(a,"pc",spQty);break;
                case "chara": SetTarget(EClass.pc.pos,null);SpawnChara(a,chCount);break;
                case "floor": case "block": case "obj": PaintTile(a,(sel.Kind==SelKind.Tile?sel.Tile:TargetPoint).Copy());break;
                case "element": {
                    var target=TargetCard as Chara;
                    if(Do("ct.ability.cast","pc",a.Id,target!=null&&!target.IsPC?"target":pickedPoint!=null?"point":"pc"))TouchRecent(a);
                    break;
                }
                case "stat": {
                    var target=(sel.Kind==SelKind.Card?sel.Card:TargetCard) as Chara;
                    if(Do("ct.states.apply",target!=null?CardKey(target):"pc",a.Id,statPower.ToString()))TouchRecent(a);
                    break;
                }
                case "effect": if(Do("render.effect",a.Id,fxScale.ToString("0.##",CultureInfo.InvariantCulture)))TouchRecent(a);break;
            }
        }
        void OpenSceneMenu(Point p,Vector2 at) {
            var items=new List<MenuItem>();
            items.Add(new MenuItem(IcTarget,"칸 ("+p.x+", "+p.z+") 검사",()=>Select(new Sel{Kind=SelKind.Tile,Tile=p})));
            items.Add(new MenuItem(IcBolt,"여기로 순간이동",()=>{SetTarget(p,null);Do("lab.pc.teleport");},EClass._zone.IsRegion));
            items.Add(new MenuItem(IcRight,"여기로 걸어가기",()=>{SetTarget(p,null);Do("world.path.walk");}));
            if(brush!=null&&(brush.Kind=="thing"||brush.Kind=="chara"))
                items.Add(new MenuItem(IcAdd,Short(brush.Name,14)+(brush.Kind=="thing"?" 여기에 놓기":" 여기에 소환"),()=>DropAsset(brush,p)));
            var cards=new List<Card>();
            if(p.Charas!=null)cards.AddRange(p.Charas.Where(c=>c!=null&&!c.isDestroyed));
            if(p.Things!=null)for(int i=p.Things.Count-1;i>=0&&cards.Count<5;i--)cards.Add(p.Things[i]);
            foreach(var card in cards.Take(5)) {
                var c=card;string name=Short(c.NameSimple,16);
                items.Add(MenuItem.Line);
                items.Add(new MenuItem(c.isChara?IcPerson:IcBox,name+" 선택",()=>SelectCard(c),false,"#"+c.uid));
                if(c.isChara) {
                    items.Add(new MenuItem(IcHeart,"완전 회복",()=>Do("ct.actor.heal",CardKey(c))){Tint=kGood});
                    if(!c.IsPC) {
                        items.Add(new MenuItem(IcSkull,"처치",()=>Do("lab.chara.kill",CardKey(c))){Tint=kBad});
                        if(!c.Chara.IsPCParty)items.Add(new MenuItem(IcAddUser,"동료로 영입",()=>Do("ct.social.join",CardKey(c))));
                        items.Add(new MenuItem(IcTrash,"삭제",()=>{SetTarget(c.pos,c);Do("lab.card.delete","target");}));
                    }
                } else {
                    items.Add(new MenuItem(IcBag,"가방으로 가져오기",()=>{SetTarget(c.pos,c);Do("ct.inv.move","target","pc","");},c.IsInstalled));
                    items.Add(new MenuItem(IcTrash,"삭제",()=>{SetTarget(c.pos,c);Do("lab.card.delete","target");}));
                }
            }
            if(p.HasObj||p.HasBlock) {
                items.Add(MenuItem.Line);
                if(p.HasObj)items.Add(new MenuItem(IcErase,"오브젝트 지우기 · "+Short(p.cell.GetObjName(),10),()=>{SetTarget(p,null);Do("world.tile.clearObject");}));
                if(p.HasBlock)items.Add(new MenuItem(IcErase,"벽 지우기 · "+Short(p.cell.GetBlockName(),10),()=>{SetTarget(p,null);Do(ClearBlockCommand);}));
            }
            OpenMenu(at,items);
        }

        Card LabCard(string key) {
            var c=key=="target"?TargetCard:LiveCard(key);
            if(c==null||c.isDestroyed)throw CtError("인물이나 물건을 선택하세요.");
            return c;
        }
        void RegisterEditorCommands() {
            const string page="editor.quick";
            Page("작업 공간",page,"빠른 조작","자주 쓰는 조작을 모았습니다. 인스펙터와 지도 우클릭 메뉴도 같은 작업을 사용합니다.",CtSelection);
            Catalog("lab.cards",()=>new[]{new Choice("target","현재 선택한 인물·물건")}.Concat(CtActors().Where(c=>!c.IsPC).Select(c=>new Choice(c.uid.ToString(),c.Name,c.id+" · "+CtPosition(c.pos))))
                .Concat(CtItems().Select(t=>new Choice(t.uid.ToString(),t.Name,CtPlace(t)+" · "+t.id))));
            Catalog("lab.currency",()=>new[]{"money","plat","money2","medal","casino_coin","ecopo"}.Where(id=>EClass.sources.things.map.ContainsKey(id))
                .Select(id=>new Choice(id,EClass.sources.things.map[id].GetName(),id)));
            Catalog("lab.vitals",()=>new[]{new Choice("hp","HP"),new Choice("mana","MP"),new Choice("stamina","스태미나")});
            Catalog("lab.hostility",()=>new[]{new Choice("","원본 기본값")}.Concat(catalogs["ct.hostility"]()));

            Cmd(page,"lab.pc.teleport","선택한 칸으로 순간이동","플레이어를 선택한 칸으로 즉시 옮깁니다.",true,a=>{
                var p=WPoint(true);
                if(p.IsBlocked&&!p.HasChara)throw CtError("벽이나 막힌 칸으로는 이동할 수 없습니다.");
                var from=EClass.pc.pos.Copy();
                EClass.pc.Teleport(p.Copy(),true,true);
                EClass.screen.FocusPC();
                return CtPosition(from)+" → "+CtPosition(EClass.pc.pos);
            });
            Cmd(page,"lab.pc.currency","재화 증감","플레이어 가방의 재화를 늘리거나 줄입니다.",true,a=>{
                if(!EClass.sources.things.map.ContainsKey(a[0]))throw CtError("재화를 선택하세요.");
                int n=CtInt(a[1],"증감량",-100000000,100000000);
                int before=EClass.pc.GetCurrency(a[0]);
                if(n<0&&before+n<0)n=-before;
                EClass.pc.ModCurrency(n,a[0]);
                return EClass.sources.things.map[a[0]].GetName()+" · "+before.ToString("#,0")+" → "+EClass.pc.GetCurrency(a[0]).ToString("#,0");
            },new Arg("재화","money","","lab.currency"),new Arg("증감량","10000","감소는 음수"));
            Cmd(page,"lab.thing.spawn","옵션 지정 아이템 생성","재질·축복·강화·감정 상태를 정해 만듭니다. 생성 레벨 0은 원본 기본값입니다.",true,a=>{
                if(!EClass.sources.things.map.ContainsKey(a[0]))throw CtError("목록에서 아이템 원본을 선택하세요.");
                int n=CtInt(a[1],"수량",1,9999),bless=CtInt(a[4],"축복 단계",-2,1),enc=CtInt(a[5],"강화",-100,100),lv=CtInt(a[7],"생성 레벨",0,1000);
                var owner=a[3]=="ground"?null:CtOwner(a[3]);
                var point=TargetPoint;
                if(owner==null&&!point.IsInBounds)throw CtError("지도 안의 좌표를 선택하세요.");
                if(!string.IsNullOrEmpty(a[2])&&!EClass.sources.materials.alias.ContainsKey(a[2]))throw CtError("재질 ID를 확인하세요.");
                Thing Make()=>string.IsNullOrEmpty(a[2])?ThingGen.Create(a[0],-1,lv==0?-1:lv):ThingGen.Create(a[0],a[2],lv==0?-1:lv);
                var thing=Make();
                // Unstackable things (equipment, containers) are created as separate copies.
                bool stack=n==1||(thing.trait.CanStack&&!thing.IsContainer&&thing.things.Count==0);
                int copies=stack?1:Mathf.Min(n,50);
                Thing last=null;
                for(int i=0;i<copies;i++) {
                    if(i>0)thing=Make();
                    if(stack)thing.SetNum(n);
                    if(bless!=0)thing.SetBlessedState((BlessedState)bless);
                    if(enc!=0&&thing.IsEquipmentOrRangedOrAmmo)thing.SetEncLv(enc);
                    if(a[6]=="1"&&!thing.IsIdentified)thing.Identify(false,IDTSource.SuperiorIdentify);
                    if(owner==null)last=(Thing)EClass._zone.AddCard(thing,point);
                    else{CtCheckDestination(thing,owner);last=owner.AddThing(thing);}
                }
                return "생성 "+(stack?n+"개":copies+"개(낱개)")+" · "+CtStack(last)+" · "+CtPlace(last);
            },new Arg("아이템","log","이름이나 ID 검색","ct.things"),new Arg("수량","1").Int(1,9999),new Arg("재질","","비우면 기본 재질","ct.materials"),
              new Arg("보관 위치","pc","바닥은 ground","ct.dest"),new Arg("축복 단계","0","","ct.bless"),new Arg("강화","0").Int(-100,100),
              new Arg("감정 1 / 미감정 0","1").Bool(),new Arg("생성 레벨","0","0은 원본 기본값").Int(0,1000));
            Cmd(page,"lab.chara.spawn","옵션 지정 인물 소환","선택한 칸 주변의 빈 칸에 여러 명을 소환합니다. 레벨 0은 원본 기본값입니다.",true,a=>{
                if(!EClass.sources.charas.map.ContainsKey(a[0]))throw CtError("인물 원본을 선택하세요.");
                int lv=CtInt(a[1],"레벨",0,10000),count=CtInt(a[3],"수",1,50);
                Hostility? hostility=null;
                if(!string.IsNullOrEmpty(a[2])){int h=CtInt(a[2],"태도",1,8);if(!Enum.IsDefined(typeof(Hostility),h))throw CtError("목록의 태도를 선택하세요.");hostility=(Hostility)h;}
                Chara last=null;int made=0;
                for(int i=0;i<count;i++) {
                    Point p=TargetPoint.GetNearestPoint(false,false,false);
                    if(p==null||!p.IsInBounds||p.IsBlocked||p.HasChara)break;
                    last=CharaGen.Create(a[0],lv==0?-1:lv);EClass._zone.AddCard(last,p);made++;
                    if(hostility.HasValue)last.SetHostility(hostility.Value);
                }
                if(last==null)throw CtError("배치 가능한 빈 칸이 없습니다.");
                return CtLabel(last)+" 소환 "+made+"명 · Lv."+last.LV+" · "+CtHostility(last.hostility)+" · "+CtPosition(last.pos);
            },new Arg("인물 원본","putty","","ct.charas"),new Arg("레벨","0","0은 원본 기본값").Int(0,10000),new Arg("태도","","비우면 원본 기본값","lab.hostility"),new Arg("수","1").Int(1,50));
            Cmd(page,"lab.chara.kill","처치","게임의 사망 처리를 실행합니다. 전리품과 사망 연출이 적용됩니다.",true,a=>{
                var c=CtNpc(a[0]);string label=CtLabel(c);
                c.Die();
                return label+" · "+(c.isDead?"사망":"생존");
            },CtActorArg());
            Cmd(page,"lab.chara.vital","HP·MP·스태미나 설정","현재 값을 직접 지정합니다. 최댓값을 넘지 않습니다.",true,a=>{
                var c=CtActor(a[0]);int v=CtInt(a[2],"값",0,int.MaxValue);
                switch(a[1]) {
                    case "hp": {int old=c.hp;c.hp=Mathf.Clamp(v,1,c.MaxHP);return CtLabel(c)+" · HP "+old+" → "+c.hp+"/"+c.MaxHP;}
                    case "mana": {int old=c.mana.value;c.mana.Set(Mathf.Min(v,c.mana.max));return CtLabel(c)+" · MP "+old+" → "+c.mana.value+"/"+c.mana.max;}
                    case "stamina": {int old=c.stamina.value;c.stamina.Set(Mathf.Min(v,c.stamina.max));return CtLabel(c)+" · 스태미나 "+old+" → "+c.stamina.value+"/"+c.stamina.max;}
                }
                throw CtError("HP, MP, 스태미나 중에서 고르세요.");
            },CtActorArg("인물","pc"),new Arg("항목","hp","","lab.vitals"),new Arg("값","100").Int(0,int.MaxValue));
            Cmd(page,"lab.chara.bring","내 옆으로 데려오기","현재 지역의 인물을 플레이어 옆 빈 칸으로 옮깁니다.",true,a=>{
                var c=CtNpc(a[0]);
                var p=EClass.pc.pos.GetNearestPoint(false,false,true);
                if(p==null||!p.IsInBounds||p.IsBlocked||p.HasChara)throw CtError("플레이어 옆에 빈 칸이 없습니다.");
                c.MoveImmediate(p,false,true);
                return CtLabel(c)+" · "+CtPosition(c.pos);
            },CtActorArg());
            Cmd(page,"lab.thing.duplicate","물건 복제","같은 재질과 상태의 묶음을 원래 있던 곳에 추가합니다.",true,a=>{
                var t=CtItem(a[0]);int n=CtInt(a[1],"수량",1,9999);
                if(t.IsContainer||t.things.Count>0)throw CtError("내용물이 있는 보관함은 복제할 수 없습니다.");
                if(n>1&&!t.trait.CanStack)n=1;
                var copy=t.Duplicate(n);
                var owner=t.parent as Card;
                if(owner!=null){CtCheckDestination(copy,owner);copy=owner.AddThing(copy,false);}
                else EClass._zone.AddCard(copy,t.pos.Copy());
                return CtStack(copy)+" · "+CtPlace(copy);
            },CtItemArg(),new Arg("수량","1").Int(1,9999));
            Cmd(page,"lab.card.delete","개체 삭제","인물이나 물건을 흔적 없이 지웁니다. 고유 인물을 지우면 연결된 의뢰가 진행되지 않을 수 있습니다.",true,a=>{
                var c=LabCard(a[0]);
                if(c.IsPC||(c.isChara&&c.Chara.IsPCParty&&c.Chara.host==EClass.pc))throw CtError("플레이어는 삭제할 수 없습니다.");
                if(c.isThing&&c.Thing.isEquipped)throw CtError("장착을 먼저 해제하세요.");
                string label=CtLabel(c);
                c.Destroy();
                // Card.Destroy leaves members of the player's faction (party, residents, livestock) in place without a word.
                if(!c.isDestroyed)throw CtError("동료와 거점 주민은 삭제할 수 없습니다.");
                return label+" 삭제";
            },new Arg("대상","target","선택한 인물·물건 또는 목록의 UID","lab.cards"));
        }
    }
}
