using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    sealed class MenuItem {
        public string Icon,Label,Hint;
        public System.Action Run;
        public bool Disabled,Separator,Checked;
        public Color? Tint;
        public MenuItem(string icon,string label,System.Action run,bool disabled=false,string hint=null){Icon=icon;Label=label;Run=run;Disabled=disabled;Hint=hint;}
        public static MenuItem Line=>new MenuItem(null,null,null){Separator=true};
    }
    public sealed partial class Lab {
        sealed class PopupState {
            public Rect Rect;
            public int Opened;
            public bool Focus=true;
            public bool Languages;
            // picker
            public string Source,Current,Query="",Title;
            public List<Choice> All,Hits;
            public Action<Choice> Pick;
            public bool Grid;
            public Vector2 Scroll;
            public int Cursor=-1;
            public Choice Hover;
            // menu
            public List<MenuItem> Menu;
        }
        sealed class DialogState {
            public string Title,Body;
            public List<MenuItem> Buttons=new List<MenuItem>();
            public Rect Rect;
        }
        PopupState popup;
        DialogState dialog;
        const int PopupId=0x4C4142,DialogId=0x4C4143;

        // A picker gives its search box the keyboard when it opens, so closing one hands the keyboard back.
        void ClosePopup(){if(popup!=null){popup=null;DropFocus();}}
        Rect PlacePopup(Rect anchor,float w,float h) {
            w=Mathf.Min(w,Screen.width-8);h=Mathf.Min(h,Screen.height-8);
            float x=Mathf.Clamp(anchor.x,4,Screen.width-w-4);
            float y=anchor.yMax+1;
            if(y+h>Screen.height-4)y=anchor.y-h-1>=4?anchor.y-h-1:Screen.height-h-4;
            return new Rect(Mathf.Round(x),Mathf.Round(y),Mathf.Round(w),Mathf.Round(h));
        }
        // Searchable picker anchored under a field. `anchor` is in screen space.
        void OpenPicker(Rect anchor,string source,string current,Action<Choice> pick,string title=null,IEnumerable<Choice> choices=null,bool allowEmpty=false) {
            List<Choice> all;
            try { all=(choices??catalogs[source]()).Where(c=>c!=null).ToList(); }
            catch(Exception ex) { Note("목록을 열 수 없습니다. "+ex.GetBaseException().Message);return; }
            if(allowEmpty)all.Insert(0,new Choice("","(비움 · 기본값)"));
            bool grid=source=="world.floors"||source=="world.blocks"||source=="world.objs";
            float w=Mathf.Max(anchor.width,grid?S(338):S(300));
            float rows=Mathf.Min(grid?7:13,grid?Mathf.Ceil(all.Count/7f):all.Count);
            float h=(all.Count>8?RH+S(8):0)+rows*(grid?S(46):RH)+S(22)+S(6);
            popup=new PopupState{Rect=PlacePopup(anchor,w,h),Opened=Time.frameCount,Source=source,Current=current,All=all,Hits=all,Pick=pick,Grid=grid,Title=title};
            popup.Cursor=all.FindIndex(c=>c.Id==current);
            if(popup.Cursor>0)popup.Scroll.y=grid?Mathf.Max(0,popup.Cursor/7-2)*S(46):Mathf.Max(0,popup.Cursor-5)*RH;
            GUIUtility.keyboardControl=0;
        }
        void OpenMenu(Vector2 at,params MenuItem[] items)=>OpenMenu(at,(IEnumerable<MenuItem>)items);
        void OpenMenu(Vector2 at,IEnumerable<MenuItem> items) {
            var list=items.Where(i=>i!=null).ToList();
            if(list.Count==0)return;
            float w=S(120),h=S(6);
            foreach(var i in list){if(i.Separator){h+=S(7);continue;}h+=RH;w=Mathf.Max(w,TextWidth(i.Label,sLabel)+(i.Hint==null?0:TextWidth(i.Hint,sSmall)+S(14))+S(46));}
            popup=new PopupState{Rect=PlacePopup(new Rect(at.x,at.y,0,0),w,h),Opened=Time.frameCount,Menu=list,Focus=false};
            GUIUtility.keyboardControl=0;
        }
        void OpenDialog(string title,string body,params MenuItem[] buttons) {
            title=KitText.Display(title);body=KitText.Display(body);
            dialog=new DialogState{Title=title,Body=body,Buttons=buttons.ToList()};
            float w=S(430),h=S(44)+sWrap.CalcHeight(new GUIContent(body),w-S(28))+S(14)+buttons.Length*(RH+S(5))+S(8);
            dialog.Rect=new Rect(Mathf.Round((Screen.width-w)*0.5f),Mathf.Round((Screen.height-h)*0.42f),w,Mathf.Round(h));
            popup=null;GUIUtility.keyboardControl=0;
        }
        // Called first in OnGUI: outside clicks dismiss the popup before any control sees them.
        void PopupGuard() {
            var e=Event.current;
            if(popup!=null) {
                popupRect=popup.Rect;
                if(e.type==EventType.MouseDown&&!popup.Rect.Contains(e.mousePosition)&&Time.frameCount>popup.Opened){ClosePopup();e.Use();}
                else if(e.type==EventType.ScrollWheel&&!popup.Rect.Contains(e.mousePosition))e.Use();
            } else if(dialog!=null) {
                popupRect=new Rect(0,0,Screen.width,Screen.height);
                if(e.isMouse&&!dialog.Rect.Contains(e.mousePosition))e.Use();
            }
        }
        void DrawPopups() {
            if(dialog!=null) {
                Fill(new Rect(0,0,Screen.width,Screen.height),new Color(0,0,0,0.45f));
                UnityEngine.GUI.ModalWindow(DialogId,dialog.Rect,DialogWindow,GUIContent.none,sWindow);
            } else if(popup!=null) {
                if(Painting){var s=popup.Rect;UnityEngine.GUI.DrawTexture(new Rect(s.x-S(8),s.y-S(4),s.width+S(16),s.height+S(16)),softTex);}
                UnityEngine.GUI.Window(PopupId,popup.Rect,PopupWindow,GUIContent.none,sWindow);
                UnityEngine.GUI.BringWindowToFront(PopupId);
            }
        }
        void DialogWindow(int id) {
            var d=dialog;if(d==null)return;
            inWindow=true;
            try {
                float w=d.Rect.width;
                Fill(new Rect(1,1,w-2,S(26)),kBar);Fill(new Rect(1,S(26),w-2,1),kLine);
                Glyph(new Rect(S(6),1,S(20),S(26)),IcLock,kWarn);
                Text(new Rect(S(hasIcons?28:10),1,w-S(36),S(26)),d.Title,sBold);
                float bodyH=sWrap.CalcHeight(new GUIContent(d.Body),w-S(28));
                Text(new Rect(S(14),S(36),w-S(28),bodyH),d.Body,sWrap);
                float y=S(36)+bodyH+S(12);
                foreach(var b in d.Buttons) {
                    var r=new Rect(S(14),y,w-S(28),RH+S(2));
                    var style=b.Checked?sPrimary:b.Tint.HasValue?sDanger:sButton;
                    var st=new GUIStyle(style){fixedHeight=r.height};
                if(b.Icon!=null?IconTextButton(r,b.Icon,b.Label,b.Hint,st):UnityEngine.GUI.Button(r,KitText.Display(b.Label),st)){dialog=null;b.Run?.Invoke();break;}
                    y+=RH+S(5);
                }
                if(Event.current.type==EventType.KeyDown&&Event.current.keyCode==KeyCode.Escape){dialog=null;Event.current.Use();}
            } finally { inWindow=false; }
        }
        void PopupWindow(int id) {
            var p=popup;if(p==null)return;
            inWindow=true;
            try {
                var e=Event.current;
                if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape){ClosePopup();e.Use();return;}
                if(p.Languages)DrawLanguageMenu(p);
                else if(p.Menu!=null)DrawMenu(p);
                else DrawPicker(p);
            } finally { inWindow=false; }
        }
        void DrawMenu(PopupState p) {
            float y=S(3),w=p.Rect.width;
            foreach(var item in p.Menu) {
                if(item.Separator){Fill(new Rect(S(6),y+S(3),w-S(12),1),new Color32(90,90,90,255));y+=S(7);continue;}
                var r=new Rect(2,y,w-4,RH);
                bool hot=!item.Disabled&&r.Contains(Event.current.mousePosition);
                if(hot)Fill(r,kSel);
                Color c=item.Disabled?(Color)new Color32(110,110,110,255):hot?Color.white:(Color)kText;
                if(item.Checked)Glyph(new Rect(r.x+S(2),y,S(18),RH),IcCheck,c);
                else if(item.Icon!=null)Glyph(new Rect(r.x+S(2),y,S(18),RH),item.Icon,item.Disabled?c:item.Tint??c);
                Text(new Rect(r.x+S(22),y,w-S(30),RH),item.Label,sLabel,c);
                if(item.Hint!=null)Text(new Rect(r.x,y,w-S(12),RH),item.Hint,sRight,item.Disabled?c:(Color)kDim);
                // Left release only: the right-button release that opened the menu must not pick an item.
                if(!item.Disabled&&Event.current.type==EventType.MouseUp&&Event.current.button==0&&r.Contains(Event.current.mousePosition)&&Time.frameCount>p.Opened+1) {
                    Event.current.Use();ClosePopup();
                    try { item.Run?.Invoke(); } catch(Exception ex) { Note(ex.GetBaseException().Message); }
                    return;
                }
                if(!item.Disabled&&Event.current.type==EventType.MouseDown&&r.Contains(Event.current.mousePosition))Event.current.Use();
                y+=RH;
            }
        }
        void FilterPicker(PopupState p) {
            string q=p.Query.Trim();
            p.Hits=q.Length==0?p.All:p.All.Where(v=>Matches(v.Label,q)||Matches(v.Id,q)||Matches(v.Detail,q)).ToList();
            p.Cursor=p.Hits.Count>0?0:-1;p.Scroll=Vector2.zero;
        }
        void PickerChoose(PopupState p,Choice c) {
            var pick=p.Pick;ClosePopup();
            try { pick?.Invoke(c); } catch(Exception ex) { Note(ex.GetBaseException().Message); }
        }
        void DrawPicker(PopupState p) {
            var e=Event.current;float w=p.Rect.width,y=S(3);
            int perRow=p.Grid?Mathf.Max(1,Mathf.FloorToInt((w-S(14))/S(46))):1;
            if(e.type==EventType.KeyDown&&p.Hits.Count>0) {
                int move=e.keyCode==KeyCode.DownArrow?perRow:e.keyCode==KeyCode.UpArrow?-perRow:p.Grid&&e.keyCode==KeyCode.RightArrow?1:p.Grid&&e.keyCode==KeyCode.LeftArrow?-1:0;
                if(move!=0) {
                    p.Cursor=Mathf.Clamp(p.Cursor+move,0,p.Hits.Count-1);
                    float rowH=p.Grid?S(46):RH,top=(p.Cursor/perRow)*rowH,viewH=p.Rect.height-(p.All.Count>8?RH+S(8):0)-S(28);
                    if(top<p.Scroll.y)p.Scroll.y=top;else if(top+rowH>p.Scroll.y+viewH)p.Scroll.y=top+rowH-viewH;
                    e.Use();
                } else if((e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)&&p.Cursor>=0&&string.IsNullOrEmpty(Input.compositionString)) {
                    e.Use();PickerChoose(p,p.Hits[p.Cursor]);return;
                }
            }
            if(p.All.Count>8) {
                string q=SearchField(new Rect(S(4),y+S(1),w-S(8),RH),p.Query,(p.Title??"검색")+"  ·  이름 또는 ID","lab.popup.search");
                if(p.Focus&&e.type==EventType.Repaint){p.Focus=false;UnityEngine.GUI.FocusControl("lab.popup.search");}
                if(q!=p.Query){p.Query=q;FilterPicker(p);}
                y+=RH+S(6);
            }
            var area=new Rect(2,y,w-4,p.Rect.height-y-S(22));
            p.Hover=null;
            if(p.Grid) {
                float cell=S(46);int rows=(p.Hits.Count+perRow-1)/perRow;
                p.Scroll=VirtualList(area,p.Scroll,rows,cell,(row,rr)=>{
                    for(int k=0;k<perRow;k++) {
                        int i=row*perRow+k;if(i>=p.Hits.Count)break;
                        var c=p.Hits[i];var cr=new Rect(rr.x+S(3)+k*cell,rr.y+1,cell-2,cell-2);
                        bool hot=cr.Contains(Event.current.mousePosition);
                        Fill(cr,c.Id==p.Current?(Color)kSel:hot?(Color)kHover:(Color)new Color32(48,48,48,255));
                        if(i==p.Cursor)Outline(cr,kAccent);
                        DrawThumb(new Rect(cr.x+S(3),cr.y+S(3),cr.width-S(6),cr.height-S(6)),ThumbFor(p.Source,c.Id));
                        if(hot)p.Hover=c;
                        if(Pressed(cr)){PickerChoose(p,c);return;}
                    }
                });
            } else {
                bool icons=p.Hits.Count>0&&(p.Source!=null&&ThumbFor(p.Source,p.Hits[Mathf.Min(p.Hits.Count-1,1)].Id).Any||ThumbFor(p.Source,p.Hits[0].Id).Any);
                p.Scroll=VirtualList(area,p.Scroll,p.Hits.Count,RH,(i,rr)=>{
                    var c=p.Hits[i];
                    bool hot=rr.Contains(Event.current.mousePosition);
                    if(c.Id==p.Current)Fill(rr,kSel);else if(hot||i==p.Cursor)Fill(rr,kHover);
                    float x=rr.x+S(4);
                    if(icons){DrawThumb(new Rect(x,rr.y+1,RH-2,RH-2),ThumbFor(p.Source,c.Id));x+=RH+S(2);}
                    string detail=string.IsNullOrEmpty(c.Detail)?c.Id:c.Detail;
                    float dw=Mathf.Min(rr.width*0.45f,TextWidth(detail,sSmall)+S(4));
                    Text(new Rect(x,rr.y,rr.xMax-x-dw-S(4),RH),Fit(c.Label,sLabel,rr.xMax-x-dw-S(4)),sLabel);
                    Text(new Rect(rr.xMax-dw-S(4),rr.y,dw,RH),Fit(detail,sSmall,dw),sSmall);
                    if(hot)p.Hover=c;
                    if(Pressed(rr)){PickerChoose(p,c);return;}
                });
            }
            if(popup!=p)return;
            var foot=new Rect(1,p.Rect.height-S(21),w-2,S(20));
            Fill(new Rect(1,foot.y-1,w-2,1),kLine);Fill(foot,kDark);
            var shown=p.Hover??(p.Cursor>=0&&p.Cursor<p.Hits.Count?p.Hits[p.Cursor]:null);
            string info=shown==null?p.Hits.Count+"개":shown.Label+"   "+shown.Id+(string.IsNullOrEmpty(shown.Detail)?"":"   ·   "+shown.Detail);
            Text(new Rect(S(6),foot.y,w-S(12),foot.height),Fit(info,sSmall,w-S(12)),sSmall);
        }
    }
}
