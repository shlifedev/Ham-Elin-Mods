using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Scene hierarchy: everything alive or lying in the current zone, with the player's bag as a tree.
    public sealed partial class Lab {
        sealed class HRow { public int Depth; public string Group; public Card Card; public int Count; public bool HasChildren; }
        readonly List<HRow> hierarchy=new List<HRow>();
        readonly HashSet<int> openCards=new HashSet<int>();
        readonly HashSet<string> closedHGroups=new HashSet<string>{"설치물","바닥의 물건"};
        float hierarchyAt;
        string hierarchyFilter="";
        Vector2 hierarchyScroll;

        void AddCardRows(Card c,int depth,string f) {
            bool match=f.Length==0||Matches(c.Name,f)||Matches(c.id,f)||c.uid.ToString()==f;
            bool open=openCards.Contains(c.uid)||f.Length>0;
            int at=hierarchy.Count;
            hierarchy.Add(new HRow{Depth=depth,Card=c,HasChildren=c.things.Count>0});
            if(open&&depth<6)foreach(var t in c.things)if(t!=null&&!t.isDestroyed)AddCardRows(t,depth+1,f);
            // Drop a non-matching branch that produced no matching children.
            if(!match&&hierarchy.Count==at+1)hierarchy.RemoveAt(at);
        }
        void BuildHierarchy() {
            hierarchy.Clear();
            if(!WorldReady)return;
            string f=hierarchyFilter.Trim();
            var pc=EClass.pc;
            void Group(string name,List<Card> cards) {
                int at=hierarchy.Count;
                hierarchy.Add(new HRow{Group=name,Count=cards.Count});
                if(f.Length==0&&closedHGroups.Contains(name))return;
                foreach(var c in cards)AddCardRows(c,1,f);
                if(f.Length>0&&hierarchy.Count==at+1)hierarchy.RemoveAt(at);
            }
            var charas=EClass._map.charas.Where(c=>c!=null&&!c.isDestroyed).ToList();
            Group("플레이어",new List<Card>{pc});
            var party=charas.Where(c=>!c.IsPC&&c.IsPCParty).Cast<Card>().ToList();
            if(party.Count>0)Group("동료",party);
            Group("인물",charas.Where(c=>!c.IsPC&&!c.IsPCParty).OrderBy(c=>c.Dist(pc)).Cast<Card>().ToList());
            var things=EClass._map.things.Where(t=>t!=null&&!t.isDestroyed).ToList();
            Group("설치물",things.Where(t=>t.IsInstalled).OrderBy(t=>t.Dist(pc)).Cast<Card>().ToList());
            Group("바닥의 물건",things.Where(t=>!t.IsInstalled).OrderBy(t=>t.Dist(pc)).Cast<Card>().ToList());
        }
        void DrawHierarchy(Rect body) {
            var search=new Rect(body.x+S(4),body.y+S(4),body.width-S(8),RH);
            string q=SearchField(search,hierarchyFilter,"이름, ID, UID 검색","lab.hier.search");
            if(q!=hierarchyFilter){hierarchyFilter=q;hierarchyAt=0;hierarchyScroll=Vector2.zero;}
            var list=new Rect(body.x,search.yMax+S(4),body.width,body.yMax-search.yMax-S(4));
            if(!WorldReady){Text(new Rect(list.x+S(8),list.y+S(4),list.width-S(16),RH),"게임을 불러오면 표시됩니다.",sDim);return;}
            if(Event.current.type==EventType.Layout&&Time.realtimeSinceStartup>=hierarchyAt){hierarchyAt=Time.realtimeSinceStartup+0.5f;BuildHierarchy();}
            float rh=S(19);
            hierarchyScroll=VirtualList(list,hierarchyScroll,hierarchy.Count,rh,(i,r)=>{
                if(i>=hierarchy.Count)return;
                var row=hierarchy[i];
                float x=r.x+S(4)+row.Depth*S(12);
                if(row.Group!=null) {
                    bool open=hierarchyFilter.Trim().Length>0||!closedHGroups.Contains(row.Group);
                    if(Over(r))Fill(r,kHover);
                    Tri(new Rect(x,r.y,S(12),r.height),open,kText);
                    Text(new Rect(x+S(14),r.y,r.width-S(60),r.height),row.Group,sBold);
                    Text(new Rect(r.x,r.y,r.width-S(6),r.height),row.Count.ToString(),sRight,new Color32(120,120,120,255));
                    if(Pressed(r)){if(!closedHGroups.Remove(row.Group))closedHGroups.Add(row.Group);hierarchyAt=0;}
                    return;
                }
                var c=row.Card;
                if(c==null||c.isDestroyed)return;
                bool selected=sel.Kind==SelKind.Card&&sel.Card==c;
                if(selected)Fill(r,kSel);else if(Over(r))Fill(r,kHover);
                var fold=new Rect(x,r.y,S(12),r.height);
                if(row.HasChildren) {
                    Tri(fold,openCards.Contains(c.uid),kDim);
                    if(Pressed(fold)){if(!openCards.Remove(c.uid))openCards.Add(c.uid);hierarchyAt=0;return;}
                }
                DrawThumb(new Rect(x+S(13),r.y+1,rh-2,rh-2),CardThumb(c));
                float tx=x+S(15)+rh;
                string info=c.isChara?"Lv."+c.LV:c.Num>1?"×"+c.Num:"";
                float iw=info.Length>0?S(38):0,hw=c.isChara?S(26):0;
                Color tint=selected?Color.white:c.isChara&&!c.IsPC&&c.Chara.hostility==Hostility.Enemy?(Color)new Color32(236,150,140,255):c.isThing&&c.Thing.isEquipped?(Color)new Color32(150,190,236,255):(Color)kText;
                DrawName(new Rect(tx,r.y,r.xMax-tx-iw-hw-S(8),r.height),c.isChara?c.Name:c.NameSimple,sLabel,tint);
                if(iw>0)Text(new Rect(r.xMax-iw-S(6),r.y,iw,r.height),info,sRight,selected?(Color)new Color32(200,220,240,255):(Color)kDim);
                if(c.isChara&&c.MaxHP>0&&Painting) {
                    // Health at a glance: a small meter left of the level.
                    float t=Mathf.Clamp01((float)c.hp/c.MaxHP);
                    var bar=new Rect(r.xMax-iw-hw-S(6),Mathf.Round(r.center.y-S(2)),hw-S(2),S(4));
                    Fill(bar,new Color32(28,28,28,255));
                    Fill(new Rect(bar.x,bar.y,Mathf.Round(bar.width*t),bar.height),t<0.35f?(Color)kBad:(Color)new Color32(96,170,104,255));
                }
                Tip(r,c.Name+"\n"+c.id+"  #"+c.uid+"   "+Place(c)+"\n클릭: 선택  ·  더블클릭: 화면 이동  ·  우클릭: 메뉴");
                var e=Event.current;
                if(e.type==EventType.MouseDown&&Over(r)) {
                    if(e.button==1){e.Use();SelectCard(c);if(c.ExistsOnMap)OpenSceneMenu(c.pos.Copy(),GUIUtility.GUIToScreenPoint(e.mousePosition));}
                    else if(e.button==0){e.Use();SelectCard(c);if(e.clickCount>=2)FocusSelection();}
                }
            });
        }
    }
}
