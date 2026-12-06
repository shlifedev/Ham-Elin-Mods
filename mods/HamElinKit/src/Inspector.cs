using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Inspectors for browser assets, live characters and items, and map tiles. Every edit goes
    // through a registered command so the write gate and scenario recording still apply.
    public sealed partial class Lab {
        string pendKey;
        int pendValue;
        readonly List<string> extraSkills=new List<string>();
        Game comparisonGame;
        string comparisonTarget;
        Dictionary<string,string> beforeValues;

        // Shows the pending value while it is being scrubbed or typed, then commits once.
        void LiveInt(string key,string label,int current,int min,int max,Action<int> commit,string tip=null,int[] quick=null) {
            // A stored value outside the row's range (a negative attribute or feat) widens the range.
            // Clamping it would read as an edit and commit the clamped value as soon as the row is drawn.
            min=Mathf.Min(min,current);max=Mathf.Max(max,current);
            int shown=pendKey==key?pendValue:current;
            bool enter=Event.current.type==EventType.KeyDown&&(Event.current.keyCode==KeyCode.Return||Event.current.keyCode==KeyCode.KeypadEnter||Event.current.keyCode==KeyCode.Tab);
            int next=IntRow(label,shown,min,max,tip,quick);
            if(next!=shown){pendKey=key;pendValue=next;}
            if(pendKey!=key)return;
            if(enter&&editName!=null)GUIUtility.keyboardControl=0;
            if(GUIUtility.hotControl==0&&GUIUtility.keyboardControl==0&&Event.current.type==EventType.Repaint) {
                pendKey=null;
                if(pendValue!=current)commit(pendValue);
            }
        }
        void ButtonRow(params (string icon,string label,string tip,System.Action run,int style,bool enabled)[] buttons) {
            var row=GUILayoutUtility.GetRect(10,RH+S(6),GUILayout.ExpandWidth(true));
            float gap=S(3),w=(row.width-S(8)-gap*(buttons.Length-1))/buttons.Length;
            for(int i=0;i<buttons.Length;i++) {
                var b=buttons[i];var r=new Rect(Mathf.Round(row.x+S(4)+i*(w+gap)),row.y+S(3),Mathf.Round(w),RH);
                UnityEngine.GUI.enabled=b.enabled;
                var style=b.style==1?sPrimary:b.style==2?sDanger:sButton;
                if(IconTextButton(r,b.icon,Fit(b.label,sLabel,r.width-S(hasIcons?22:6)),b.tip,style))b.run();
                UnityEngine.GUI.enabled=true;
            }
        }
        void RawFields(SourceData.BaseRow row) {
            if(row==null)return;
            foreach(var pair in row.GetRowFields().OrderBy(x=>x.Key)) {
                var v=pair.Value.GetValue(row);if(v==null)continue;
                var arr=v as Array;string val=arr!=null?string.Join(", ",arr.Cast<object>().Select(Convert.ToString).Take(40)):Convert.ToString(v);
                if(!string.IsNullOrEmpty(val))ReadRow(pair.Key,Short(val,300));
            }
        }

        // ── asset ──
        void DrawAssetInspector(Asset a) {
            var kind=Kind(a.Kind);
            bool fav=prefs.FavAssets.Contains(a.Key);
            InspectorHeader(AssetThumb(a),a.Name,a.Id+"   ·   "+kind.Title,a.Sub+(a.Lv>0?"   ·   Lv."+a.Lv:"")+(a.Value>0?"   ·   "+a.Value.ToString("#,0")+" 오렌":""),r=>{
                if(IconButton(r,fav?IcStarOn:IcStar,fav?"★":"☆",fav?"즐겨찾기 해제":"즐겨찾기에 추가",false,fav?(Color)kWarn:(Color)kDim))ToggleFavorite(a);
            },gameName:true);
            bool world=WorldReady;
            if(!world)Help("게임을 불러오면 만들 수 있습니다. 지금은 데이터만 살펴볼 수 있습니다.",IcInfo);
            switch(a.Kind) {
                case "thing":
                    if(Fold("as.thing","생성 옵션",IcSliders)) {
                        spQty=IntRow("수량",spQty,1,9999,null,new[]{1,10,99,999});
                        ChoiceRow("재질","ct.materials",spMat,v=>spMat=v,"기본 재질",true);
                        spBless=SegmentRow("축복",spBless,blessNames);
                        spEnc=IntRow("강화",spEnc,-20,50,"장비에만 적용됩니다.");
                        spLv=IntRow("생성 레벨",spLv,0,500,"0이면 원본 기본값. 높을수록 재질·부여 효과가 좋아집니다.");
                        spIdentify=ToggleRow("감정된 상태",spIdentify);
                    }
                    ButtonRow((IcBag,"가방에 넣기","플레이어 가방에 넣습니다. 브라우저에서 더블클릭해도 됩니다.",()=>SpawnThing(a,"pc",spQty),1,world),
                        (IcDown,"발밑에","플레이어가 선 칸에 놓습니다.",()=>{SetTarget(EClass.pc.pos,null);SpawnThing(a,"ground",spQty);},0,world));
                    ButtonRow((IcAdd,tool==Tool.Place&&brush==a?"지도를 클릭하세요…":"지도에 배치","켜 두고 지도를 클릭하는 칸마다 놓습니다. 우클릭이나 Esc로 끝냅니다.",()=>{brush=a;tool=Tool.Place;},0,true));
                    break;
                case "chara":
                    if(Fold("as.chara","소환 옵션",IcSliders)) {
                        chLv=IntRow("레벨",chLv,0,2000,"0이면 원본 기본 레벨("+a.Lv+")");
                        chHost=SegmentRow("태도",chHost,hostNames);
                        chCount=IntRow("수",chCount,1,50,null,new[]{1,3,10});
                    }
                    ButtonRow((IcAddUser,"내 옆에 소환","플레이어 주변 빈 칸에 소환합니다.",()=>{SetTarget(EClass.pc.pos,null);SpawnChara(a,chCount);},1,world),
                        (IcAdd,tool==Tool.Place&&brush==a?"지도를 클릭…":"지도에 배치","켜 두고 지도를 클릭하는 칸마다 소환합니다.",()=>{brush=a;tool=Tool.Place;},0,true));
                    break;
                case "floor": case "block": case "obj":
                    if(Fold("as.tile","칠하기 옵션",IcSliders)) {
                        if(a.Kind!="obj")ChoiceRow("재질","world.materials",tileMat,v=>tileMat=v,"타일 기본 재질",true);
                        if(a.Kind=="block")blockMode=SegmentRow("연결 방향",blockMode,blockDirectionLabels);
                        else tileDir=SegmentRow("방향",tileDir,new[]{"0","1","2","3"});
                    }
                    ButtonRow((IcBrush,tool==Tool.Paint&&brush==a?"지도에서 끌어서 칠하세요…":"칠하기 도구로 들기","지도에서 클릭하거나 끌어서 칠합니다.",()=>{brush=a;tool=Tool.Paint;},1,true),
                        (IcTarget,"선택 칸에 적용","인스펙터의 대상 칸에 한 번 적용합니다.",()=>PaintTile(a,TargetPoint.Copy()),0,world));
                    break;
                case "element": {
                    bool spell=a.Cat=="주문";
                    var target=TargetCard as Chara;
                    string who=target!=null?target.NameSimple:"플레이어";
                    ButtonRow((IcPlay,"사용","플레이어가 현재 대상(없으면 선택 칸)에 사용합니다.",()=>QuickUse(a),1,world),
                        (IcDownload,spell?"플레이어 습득":"플레이어에 부여",spell?"주문을 배우고 사용 횟수를 채웁니다.":"플레이어의 능력 목록에 추가합니다.",
                            ()=>{if(spell)Do("ct.spell.learn","pc",a.Id,"100");else Do("ct.ability.add","pc",a.Id);},0,world));
                    ButtonRow((IcAddUser,who+"에게 능력 부여","선택한 인물의 능력 목록에 추가합니다. NPC는 전투 중 사용합니다.",()=>Do("ct.ability.add",target!=null?CardKey(target):"pc",a.Id),0,world),
                        (IcBook,"주문서 만들기","이 주문의 마법서를 가방에 넣습니다.",()=>Do("ct.spell.book",a.Id,"3"),0,world&&spell));
                    break;
                }
                case "stat": {
                    var target=(TargetCard as Chara)??(world?EClass.pc:null);
                    if(Fold("as.stat","적용 옵션",IcSliders))statPower=IntRow("강도",statPower,1,10000,"지속 시간과 효과의 세기를 정합니다.",new[]{50,100,500});
                    ButtonRow((IcPulse,(target!=null?target.NameSimple:"대상")+"에게 적용","선택한 인물(없으면 플레이어)에게 적용합니다.",()=>Do("ct.states.apply",CardKey(target),a.Id,statPower.ToString()),1,world),
                        (IcClose,"해제","같은 상태를 해제합니다.",()=>Do("ct.states.clear",CardKey(target),a.Id),0,world));
                    break;
                }
                case "effect":
                    fxScale=FloatRow("크기 배율",fxScale,0.1f,4f,"0.00",null,1f);
                    ButtonRow((IcPlay,"선택 칸에서 재생","대상 칸에서 효과를 재생합니다.",()=>QuickUse(a),1,world),(IcStop,"중지","재생 중인 효과와 소리를 멈춥니다.",()=>Do("render.media.stop"),0,world));
                    break;
                case "sound":
                    sndVolume=FloatRow("음량",sndVolume,0f,1f,"0.00",null,0.7f);
                    ButtonRow((IcPlay,"재생","4초 동안 들려줍니다.",()=>QuickUse(a),1,world),(IcStop,"중지","재생 중인 소리를 멈춥니다.",()=>Do("render.media.stop"),0,world));
                    break;
            }
            var data=a.Row as SourceData.BaseRow;
            if(data!=null) {
                string detail=null;
                try { detail=data.GetDetail(); } catch(Exception) { }
                if(!string.IsNullOrEmpty(detail))Hint(detail);
                if(Fold("as.raw","원본 데이터",IcTable,false))RawFields(data);
            }
        }

        // ── live card ──
        void DrawCardInspector(Card c) {
            if(c.isChara)DrawCharaInspector(c.Chara);else DrawThingInspector(c.Thing);
        }
        string Place(Card c) {
            var parent=c.parent as Card;
            if(parent!=null)return (parent.IsPC?"플레이어":parent.NameSimple)+(c.isThing&&c.Thing.isEquipped?"가 장착 중":"의 소지품");
            return c.ExistsOnMap?"지도 ("+c.pos.x+", "+c.pos.z+")"+(c.IsInstalled?" · 설치됨":""):"지도 밖";
        }
        void DrawThingInspector(Thing t) {
            string key=CardKey(t);
            InspectorHeader(CardThumb(t),t.Name,t.id+"   #"+t.uid+"   ·   "+t.category.GetName(),Place(t),r=>{
                if(IconButton(r,IcTarget,"◎","이 물건으로 화면 이동"))FocusSelection();
            },gameName:true);
            var holder=t.parent as Card;
            ButtonRow((IcBag,"가방으로","플레이어 가방으로 옮깁니다.",()=>Do("ct.inv.move",key,"pc",""),0,holder!=EClass.pc&&!t.isEquipped&&!t.IsInstalled),
                (IcDown,"발밑으로","플레이어가 선 칸에 내려놓습니다.",()=>{var keep=pickedPoint;var card=pickedCard;SetTarget(EClass.pc.pos,null);if(Do("ct.inv.move",key,"ground","")){}else{pickedPoint=keep;pickedCard=card;}},0,!t.isEquipped&&!t.IsInstalled),
                (IcCopy,"복제","같은 묶음을 하나 더 만듭니다.",()=>Do("lab.thing.duplicate",key,t.Num.ToString()),0,!t.IsContainer),
                (IcTrash,"삭제","이 물건을 지웁니다.",()=>{if(Do("lab.card.delete",key)&&selBack.Count>0){var prev=selBack[selBack.Count-1];selBack.RemoveAt(selBack.Count-1);Select(prev,false);}},2,!t.isEquipped));
            if(holder!=null&&holder.isChara) {
                ButtonRow((IcShield,t.isEquipped?"장착 해제":"장착",t.isEquipped?"장비를 소지품으로 되돌립니다.":"알맞은 부위에 장착합니다.",
                    ()=>{if(t.isEquipped)Do("ct.inv.unequip",key);else Do("ct.inv.equip",CardKey(holder),key);},0,t.isEquipped||t.IsEquipmentOrRangedOrAmmo),
                    (IcLeft,(holder.IsPC?"플레이어":Short(holder.NameSimple,8))+" 보기","이 물건을 가진 인물을 엽니다.",()=>SelectCard(holder),0,true));
            }
            if(Fold("th.props","속성",IcSliders)) {
                if(t.trait.CanStack&&!t.isEquipped)LiveInt("th.num"+t.uid,"수량",t.Num,1,9999,v=>Do("ct.item.count",key,v.ToString()),null,new[]{1,10,99});
                else ReadRow("수량",t.Num.ToString());
                ChoiceRow("재질","ct.materials",t.material.alias,v=>Do("ct.item.material",key,v),"없음");
                int bless=Array.IndexOf(blessIds,((int)t.blessedState).ToString());
                int nb=SegmentRow("축복",bless,blessNames);
                if(nb!=bless&&nb>=0)Do("ct.item.bless",key,blessIds[nb]);
                if(t.IsEquipmentOrRangedOrAmmo)LiveInt("th.enc"+t.uid,"강화",t.encLV,-20,100,v=>Do("ct.item.enhance",key,v.ToString()));
                if(t.trait.HasCharges||t.trait.IsRequireFuel)LiveInt("th.chg"+t.uid,"충전",t.c_charges,0,9999,v=>Do("ct.item.charge",key,v.ToString()));
                var row=RowRect();var field=Split(row,out var lab);
                Label(lab,"감정");
                if(t.IsIdentified)Text(field,"감정됨",sLabel,kGood);
                else if(Button(new Rect(field.x,field.y,Mathf.Min(field.width,S(90)),field.height),"완전 감정"))Do("ct.item.identify",key);
            }
            if(Fold("th.info","정보",IcInfo)) {
                ReadRow("희귀도",t.rarity.ToString());
                ReadRow("무게",(t.ChildrenAndSelfWeight/1000f).ToString("0.0##")+" s");
                ReadRow("가치",t.GetPrice().ToString("#,0")+" 오렌");
                ReadRow("레벨",t.LV.ToString());
                ReadRow("동작 유형",t.trait.GetType().Name);
            }
            var effects=t.elements.dict.Values.Where(e=>e.Value!=0).OrderBy(e=>e.id).ToList();
            if(Fold("th.ench","효과 "+effects.Count,IcBolt,effects.Count<=12)) {
                foreach(var e in effects)ReadRow(e.Name,e.Value.ToString(),e.Value<0?(Color)kBad:(Color)kText,e.source.alias+"  ·  "+e.source.id);
                if(t.IsEquipmentOrRangedOrAmmo)ButtonRow((IcDice,"무작위 마법 부여","장비 종류에 맞는 효과를 게임의 부여 표에서 뽑습니다.",()=>Do("ct.item.enchant",key,Mathf.Max(10,t.LV).ToString()),0,true));
            }
            if(t.things.Count>0&&Fold("th.inside","내용물 "+t.things.Count,IcBag))CardGrid(t.things);
        }
        // Icon grid of the things carried by a card. Click selects the item.
        void CardGrid(IEnumerable<Thing> things) {
            var list=things.Where(x=>x!=null&&!x.isDestroyed).ToList();
            float cell=S(36),avail=Mathf.Max(cell,inspectorWidth-S(24));
            int perRow=Mathf.Max(1,Mathf.FloorToInt(avail/cell));
            int rows=(list.Count+perRow-1)/perRow;
            var area=GUILayoutUtility.GetRect(10,rows*cell+S(4),GUILayout.ExpandWidth(true));
            for(int i=0;i<list.Count;i++) {
                var item=list[i];
                var r=new Rect(area.x+S(6)+(i%perRow)*cell,area.y+S(2)+(i/perRow)*cell,cell-S(2),cell-S(2));
                Fill(r,Over(r)?(Color)kHover:(Color)new Color32(44,44,44,255));
                if(item.isEquipped)Outline(r,kAccent);
                DrawThumb(new Rect(r.x+S(2),r.y+S(2),r.width-S(4),r.height-S(4)),CardThumb(item));
                if(item.Num>1)Text(new Rect(r.x,r.yMax-S(14),r.width-S(2),S(14)),item.Num>9999?"9999+":item.Num.ToString(),new GUIStyle(sSmall){alignment=TextAnchor.LowerRight},Color.white);
                Tip(r,item.Name+"\n"+item.id+"  #"+item.uid+(item.isEquipped?"\n장착 중":"")+"\n클릭: 선택");
                if(Pressed(r))SelectCard(item);
            }
        }
        void DrawCharaInspector(Chara c) {
            string key=CardKey(c);
            Color hostTint=c.IsPC?(Color)kAccent:c.hostility==Hostility.Enemy?(Color)kBad:c.hostility==Hostility.Ally?(Color)kGood:(Color)kText;
            InspectorHeader(CardThumb(c),c.Name,c.id+"   #"+c.uid+"   ·   Lv."+c.LV+"   "+c.race.GetName()+" "+c.job.GetName(),
                (c.IsPC?"플레이어":CtHostility(c.hostility)+(c.IsPCParty?" · 동행 중":""))+"   ·   ("+c.pos.x+", "+c.pos.z+")"+(c.isDead?"   ·   사망":""),r=>{
                if(IconButton(r,IcTarget,"◎","이 인물로 화면 이동"))FocusSelection();
            },gameName:true);
            // vitals
            var bars=GUILayoutUtility.GetRect(10,S(58),GUILayout.ExpandWidth(true));
            float bx=bars.x+S(6),bw=bars.width-S(12),bh=S(15);
            meterReleased=false;
            string hk="ch.hp"+c.uid;
            float hp=Meter(new Rect(bx,bars.y+S(4),bw,bh),pendKey==hk?pendValue:c.hp,c.MaxHP,new Color32(170,58,52,255),"HP  "+(pendKey==hk?pendValue:c.hp)+" / "+c.MaxHP,true);
            if((int)hp!=(pendKey==hk?pendValue:c.hp)){pendKey=hk;pendValue=Mathf.Max(1,(int)hp);}
            string mk="ch.mp"+c.uid;
            float mp=Meter(new Rect(bx,bars.y+S(22),bw,bh),pendKey==mk?pendValue:c.mana.value,c.mana.max,new Color32(54,96,170,255),"MP  "+(pendKey==mk?pendValue:c.mana.value)+" / "+c.mana.max,true);
            if((int)mp!=(pendKey==mk?pendValue:c.mana.value)){pendKey=mk;pendValue=(int)mp;}
            string sk="ch.sp"+c.uid;
            float sp=Meter(new Rect(bx,bars.y+S(40),bw,bh),pendKey==sk?pendValue:c.stamina.value,c.stamina.max,new Color32(150,128,48,255),"스태미나  "+(pendKey==sk?pendValue:c.stamina.value)+" / "+c.stamina.max,true);
            if((int)sp!=(pendKey==sk?pendValue:c.stamina.value)){pendKey=sk;pendValue=(int)sp;}
            if(meterReleased&&pendKey!=null) {
                string which=pendKey==hk?"hp":pendKey==mk?"mana":pendKey==sk?"stamina":null;
                if(which!=null){int v=pendValue;pendKey=null;Do("lab.chara.vital",key,which,v.ToString());}
            }
            Tip(new Rect(bars.x,bars.y,bars.width,bars.height),"막대를 클릭하거나 끌어서 현재 값을 정합니다.");
            if(c.IsPC)ButtonRow((IcHeart,"완전 회복","HP·MP·스태미나를 채우고 상태 이상을 풉니다.",()=>Do("ct.actor.heal",key),1,true),
                (IcBag,"재화 +1만","오렌 10,000을 더합니다. 다른 재화는 ‘빠른 조작’에서.",()=>Do("lab.pc.currency","money","10000"),0,true));
            else {
                ButtonRow((IcHeart,"회복","HP·MP·스태미나를 채웁니다.",()=>Do("ct.actor.heal",key),0,true),
                    (IcDown,"데려오기","플레이어 옆으로 옮깁니다.",()=>Do("lab.chara.bring",key),0,true),
                    (IcAddUser,c.IsPCParty?"동행 중":"영입","동료로 영입합니다.",()=>Do("ct.social.join",key),0,!c.IsPCParty),
                    (IcSkull,"처치","게임의 사망 처리를 실행합니다.",()=>Do("lab.chara.kill",key),2,!c.isDead));
            }
            if(Fold("ch.base","기본",IcPerson)) {
                LiveInt("ch.lv"+c.uid,"레벨",c.LV,1,2000,v=>Do("ct.actor.level",key,v.ToString()));
                ChoiceRow("종족","ct.races",c.race.id,v=>Do("ct.actor.race",key,v));
                ChoiceRow("직업","ct.jobs",c.job.id,v=>Do("ct.actor.job",key,v));
                if(!c.IsPC) {
                    int h=Array.IndexOf(hostIds,((int)c.hostility).ToString())-1;
                    int nh=SegmentRow("태도",h,new[]{"적대","중립","우호","동맹"});
                    if(nh!=h&&nh>=0)Do("ct.social.hostility",key,hostIds[nh+1]);
                    var row=RowRect();var field=Split(row,out var lab);Label(lab,"호감도");
                    float third=(field.width-S(92))*1f;
                    Text(new Rect(field.x,field.y,Mathf.Max(S(30),third),field.height),c._affinity+"  "+c.affinity.Name,sLabel);
                    var seg=new GUIStyle(sSeg){fixedHeight=field.height};
                    if(UnityEngine.GUI.Button(new Rect(field.xMax-S(90),field.y,S(44),field.height),"−10",seg))Do("ct.social.affinity",key,"-10");
                    if(UnityEngine.GUI.Button(new Rect(field.xMax-S(45),field.y,S(45),field.height),"+10",seg))Do("ct.social.affinity",key,"10");
                }
            }
            var all=c.elements.dict.Values.ToList();
            // Main attributes (STR … CHA, speed, luck) first; derived values stay folded.
            var attributes=all.Where(e=>e.source.isAttribute).OrderBy(e=>e.id).ToList();
            var main=attributes.Where(e=>e.id>=70&&e.id<=79).ToList();
            if(Fold("ch.attr","능력치",IcPulse)) {
                foreach(var e in main)AttributeRow(c,key,e);
            }
            var derived=attributes.Except(main).ToList();
            if(derived.Count>0&&Fold("ch.attr2","생명력·방어 등 "+derived.Count,IcShield,false)) {
                foreach(var e in derived)AttributeRow(c,key,e);
            }
            var skills=all.Where(e=>e.source.isSkill&&!e.source.isAttribute&&(e.vBase!=0||e.Value!=0||extraSkills.Contains(e.source.alias))).OrderBy(e=>e.id).ToList();
            if(Fold("ch.skill","기술 "+skills.Count,IcWrench,false)) {
                foreach(var e in skills)AttributeRow(c,key,e);
                foreach(string alias in extraSkills.Where(a=>skills.All(e=>e.source.alias!=a)).ToList()) {
                    if(!EClass.sources.elements.alias.TryGetValue(alias,out var row))continue;
                    LiveInt("ch.el"+c.uid+"."+alias,row.GetName(),0,0,9999,v=>Do("ct.actor.attribute",key,alias,v.ToString()));
                }
                AddRow("기술 추가…","ct.skills",v=>{if(!extraSkills.Contains(v))extraSkills.Add(v);});
            }
            if(Fold("ch.cond","상태 효과 "+c.conditions.Count,IcPulse)) {
                foreach(var con in c.conditions.ToList()) {
                    var r=GUILayoutUtility.GetRect(10,RH+S(1),GUILayout.ExpandWidth(true));
                    if(Over(r))Fill(r,kHover);
                    Thumb icon;
                    try { var s=con.GetSprite();icon=s?new Thumb{Sprite=s,Tint=Color.white}:Icon(IcPulse); } catch(Exception) { icon=Icon(IcPulse); }
                    DrawThumb(new Rect(r.x+S(5),r.y+1,RH-2,RH-2),icon);
                    string alias=con.source.alias;
                    Text(new Rect(r.x+RH+S(8),r.y,r.width-RH-S(120),r.height),Fit(con.Name,sLabel,r.width-RH-S(120)),sLabel);
                    Text(new Rect(r.xMax-S(112),r.y,S(86),r.height),"강도 "+con.power+" · "+con.value,sSmall);
                    var x=new Rect(r.xMax-S(24),r.y+1,S(20),r.height-2);
                    if(IconButton(x,IcClose,"×","이 상태 해제"))Do("ct.states.clear",key,alias);
                    Tip(new Rect(r.x,r.y,r.width-S(26),r.height),con.Name+"  ["+alias+"]\n강도 "+con.power+"  ·  지속 값 "+con.value);
                }
                AddRow("상태 추가…","ct.stats",v=>Do("ct.states.apply",key,v,statPower.ToString()));
            }
            var feats=all.Where(e=>e is Feat&&e.Value!=0).OrderBy(e=>e.id).ToList();
            if(Fold("ch.feat","특성 "+feats.Count,IcStarOn,false)) {
                foreach(var e in feats) {
                    string alias=e.source.alias;int max=e.source.max>0?e.source.max:100;
                    LiveInt("ch.ft"+c.uid+"."+alias,e.Name,e.Value,0,max,v=>Do("ct.feat.set",key,alias,v.ToString()),e.source.alias+"  ·  0으로 내리면 해제");
                }
                AddRow("특성 추가…","ct.feats",v=>Do("ct.feat.set",key,v,"1"));
            }
            var spells=all.Where(e=>e is Spell).OrderBy(e=>e.id).ToList();
            if(Fold("ch.spell","주문 "+spells.Count,IcBolt,false)) {
                foreach(var e in spells) {
                    var r=GUILayoutUtility.GetRect(10,RH+S(1),GUILayout.ExpandWidth(true));
                    if(Over(r))Fill(r,kHover);
                    string alias=e.source.alias;
                    DrawThumb(new Rect(r.x+S(5),r.y+1,RH-2,RH-2),ThumbFor("element",alias));
                    Text(new Rect(r.x+RH+S(8),r.y,r.width-RH-S(130),r.height),Fit(e.Name,sLabel,r.width-RH-S(130)),sLabel);
                    Text(new Rect(r.xMax-S(122),r.y,S(60),r.height),"횟수 "+e.vPotential,sSmall);
                    var seg=new GUIStyle(sSeg){fixedHeight=r.height-2,fontSize=Mathf.Max(9,F-1)};
                    if(UnityEngine.GUI.Button(new Rect(r.xMax-S(62),r.y+1,S(30),r.height-2),"+",seg))Do("ct.spell.learn",key,alias,"100");
                    if(UnityEngine.GUI.Button(new Rect(r.xMax-S(31),r.y+1,S(27),r.height-2),"▶",seg))Do("ct.ability.cast",key,alias,TargetCard is Chara&&TargetCard!=c?"target":"point");
                    Tip(new Rect(r.xMax-S(62),r.y,S(30),r.height),"사용 횟수 보충");Tip(new Rect(r.xMax-S(31),r.y,S(27),r.height),"대상에게 시전");
                }
                AddRow("주문 습득…","ct.spells",v=>Do("ct.spell.learn",key,v,"100"));
            }
            if(Fold("ch.inv","소지품 "+c.things.Count,IcBag,c.things.Count<=60)) {
                if(c.things.Count==0)Hint("가진 물건이 없습니다.");else CardGrid(c.things);
            }
            if(!c.IsPC&&Fold("ch.ai","행동",IcGamepad,false)) {
                ReadRow("현재 행동",c.ai.GetType().Name);
                ReadRow("교전 상대",c.enemy==null?"없음":c.enemy.Name);
                ButtonRow((IcStop,"행동 중단","교전 상대와 목표를 지웁니다.",()=>Do("ct.ai.cancel",key),0,true),
                    (IcSwords,"나를 공격","이 인물이 플레이어를 공격 목표로 삼습니다.",()=>Do("ct.ai.engage",key,"pc"),0,true));
            }
        }
        void AttributeRow(Chara c,string key,Element e) {
            string alias=e.source.alias;
            string extra=e.Value!=e.vBase?"   최종 "+e.Value:"";
            LiveInt("ch.el"+c.uid+"."+alias,e.Name,e.vBase,0,9999,v=>Do("ct.actor.attribute",key,alias,v.ToString()),alias+"  ·  기본값"+extra+"\n라벨을 끌거나 직접 입력하세요.");
        }
        void AddRow(string label,string source,Action<string> pick) {
            var row=GUILayoutUtility.GetRect(10,RH+S(5),GUILayout.ExpandWidth(true));
            var r=new Rect(row.x+S(6),row.y+S(2),Mathf.Min(row.width-S(12),S(150)),RH);
            if(IconTextButton(r,IcAdd,label,null))OpenPicker(ToScreen(r),source,null,c=>pick(c.Id),label.TrimEnd('…'));
        }

        // ── tile ──
        void DrawTileInspector(Point p) {
            var cell=p.cell;
            InspectorHeader(ThumbFor("floor",p.sourceFloor.id.ToString()),"칸 ("+p.x+", "+p.z+")",cell.GetFloorName()+(p.HasBlock?"   ·   "+cell.GetBlockName():"")+(p.HasObj?"   ·   "+cell.GetObjName():""),
                "높이 "+cell.height+"   ·   통행 "+(p.IsBlocked?"불가":"가능")+(p.IsWater?"   ·   물":"")+(cell.room!=null?"   ·   방 안":""),r=>{
                if(IconButton(r,IcTarget,"◎","이 칸으로 화면 이동"))FocusSelection();
            });
            ButtonRow((IcBolt,"순간이동","플레이어를 이 칸으로 옮깁니다.",()=>{SetTarget(p,null);Do("lab.pc.teleport");},1,!EClass._zone.IsRegion),
                (IcRight,"걸어가기","게임의 길 찾기로 이동합니다.",()=>{SetTarget(p,null);Do("world.path.walk");},0,true),
                (IcEye,"주변 밝히기","반경 8칸을 탐색한 상태로 표시합니다.",()=>{SetTarget(p,null);Do("world.map.reveal","8");},0,!EClass._zone.IsRegion));
            if(Fold("ti.terrain","지형",IcTiles)) {
                if(EClass._zone.IsRegion)Hint("월드 지도에서는 지형을 바꿀 수 없습니다.");
                ChoiceRow("바닥","world.floors",p.sourceFloor.id.ToString(),v=>{SetTarget(p,null);Do("world.tile.floor",v,tileMat,cell.floorDir.ToString());},"없음");
                TileRow("벽","world.blocks",p.HasBlock?p.sourceBlock.id.ToString():"",v=>{SetTarget(p,null);Do("world.tile.block",v,tileMat,blockDirections[blockMode]);},()=>{SetTarget(p,null);Do(ClearBlockCommand);});
                TileRow("오브젝트","world.objs",p.HasObj?p.sourceObj.id.ToString():"",v=>{SetTarget(p,null);if(!p.HasObj||Do("world.tile.clearObject"))Do("world.tile.object",v,"0");},()=>{SetTarget(p,null);Do("world.tile.clearObject");});
                ChoiceRow("새 타일 재질","world.materials",tileMat,v=>tileMat=v,"타일 기본 재질",true,"위에서 바닥·벽을 바꿀 때 쓸 재질입니다.");
                ReadRow("현재 재질","바닥 "+p.matFloor.GetName()+(p.HasBlock?"   ·   벽 "+p.matBlock.GetName():""));
            }
            var cards=new List<Card>();
            if(p.Charas!=null)cards.AddRange(p.Charas);
            if(p.Things!=null)for(int i=p.Things.Count-1;i>=0;i--)cards.Add(p.Things[i]);
            if(Fold("ti.cards","이 칸의 개체 "+cards.Count,IcLayers)) {
                if(cards.Count==0)Hint("인물이나 물건이 없습니다.");
                foreach(var c in cards) {
                    var r=GUILayoutUtility.GetRect(10,RH+S(1),GUILayout.ExpandWidth(true));
                    if(Over(r))Fill(r,kHover);
                    DrawThumb(new Rect(r.x+S(5),r.y+1,RH-2,RH-2),CardThumb(c));
                    Text(new Rect(r.x+RH+S(8),r.y,r.width-RH-S(70),r.height),Fit(c.Name,sLabel,r.width-RH-S(70)),sLabel);
                    Text(new Rect(r.x,r.y,r.width-S(8),r.height),"#"+c.uid,sRight);
                    if(Pressed(r))SelectCard(c);
                }
            }
            if(Fold("ti.diff","변화 추적",IcHistory,false))DrawTargetChanges(p);
        }
        void TileRow(string label,string source,string value,Action<string> set,System.Action clear) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label);
            bool has=value.Length>0;
            ChoiceField(new Rect(field.x,field.y,field.width-(has?S(24):0),field.height),source,value,set,"없음",false,label);
            if(has&&IconButton(new Rect(field.xMax-S(22),field.y,S(22),field.height),IcClose,"×",label+" 지우기"))clear();
        }
        void DrawTargetChanges(Point point) {
            var target=TargetCard;
            string key=EClass._zone.uid+"/"+point.x+"/"+point.z+"/"+(target?.uid??0);
            var values=new Dictionary<string,string>{
                {"바닥",point.cell.GetFloorName()},{"벽",point.HasBlock?point.cell.GetBlockName():"없음"},
                {"바닥 물건 수량",point.Things.Sum(t=>(long)t.Num).ToString()},{"이 칸의 인물",point.Charas.Count.ToString()}};
            if(target!=null){values["수량"]=target.Num.ToString();values["HP"]=target.hp.ToString();values["재질"]=target.material.GetName();}
            ButtonRow((IcSave,"지금 값을 기준으로 기록","이후 달라진 값을 강조해 보여 줍니다.",()=>{comparisonGame=EClass.game;comparisonTarget=key;beforeValues=values;},0,true));
            if(comparisonGame!=EClass.game||comparisonTarget!=key||beforeValues==null)return;
            foreach(var v in values) {
                beforeValues.TryGetValue(v.Key,out string old);
                ReadRow(v.Key,old==v.Value?v.Value:old+"   →   "+v.Value,old==v.Value?(Color)kDim:(Color)kWarn);
            }
        }
    }
}
