using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace HamElinKit {
    // Inspector-style property rows: label on the left, a typed control on the right.
    public sealed partial class Lab {
        string editName,editText;
        float scrubFrom,scrubX;
        bool scrubMoved;

        Rect RowRect(float height=0)=>GUILayoutUtility.GetRect(10,height>0?height:RH+S(2),GUILayout.ExpandWidth(true));
        float LabelWidth(Rect row)=>Mathf.Clamp(Mathf.Round(row.width*0.38f),S(64),S(150));
        Rect Split(Rect row,out Rect label) {
            float lw=LabelWidth(row);
            label=new Rect(row.x+S(4),row.y+1,lw-S(4),RH);
            return new Rect(row.x+lw,row.y+1,row.width-lw-S(4),RH);
        }
        void Gap(float px=4)=>GUILayout.Space(S(px));
        void Label(Rect r,string text,string tip=null){Text(r,Fit(text,sLabel,r.width),sLabel);if(tip!=null)Tip(r,tip);}

        // Collapsible component header. State is remembered per key.
        bool Fold(string key,string title,string icon=null,bool open=true,Action<Rect> right=null,string badge=null,Color? badgeColor=null) {
            bool closed=open?prefs.Folded.Contains(key):!prefs.Unfolded.Contains(key);
            var r=GUILayoutUtility.GetRect(10,S(22),GUILayout.ExpandWidth(true));
            Fill(new Rect(r.x,r.y,r.width,1),kLine);
            Fill(new Rect(r.x,r.y+1,r.width,r.height-1),Over(r)?(Color)new Color32(71,71,71,255):(Color)kHead);
            Tri(new Rect(r.x+S(3),r.y+1,S(14),r.height-1),!closed,kText);
            float x=r.x+S(18);
            if(icon!=null&&hasIcons){Glyph(new Rect(x,r.y+1,S(16),r.height-1),icon,new Color32(180,200,222,255));x+=S(19);}
            float used=0;
            if(right!=null) {
                var area=new Rect(r.xMax-S(120),r.y+S(2),S(118),r.height-S(3));
                var before=area;right(area);used=S(120);
            }
            float tw=TextWidth(title,sBold);
            Text(new Rect(x,r.y+1,r.xMax-x-used,r.height-1),Fit(title,sBold,r.xMax-x-used),sBold);
            if(badge!=null) {
                float bw=TextWidth(badge,sBadge)+S(2);
                if(x+tw+S(4)+bw<r.xMax-used)Badge(new Rect(x+tw+S(2),r.y+S(5),bw,r.height-S(9)),badge,badgeColor??(Color)new Color32(96,96,96,255));
            }
            if(Pressed(new Rect(r.x,r.y,r.width-used,r.height))) {
                if(open){if(closed)prefs.Folded.Remove(key);else prefs.Folded.Add(key);}
                else{if(closed)prefs.Unfolded.Add(key);else prefs.Unfolded.Remove(key);}
                closed=!closed;prefsDirty=true;
            }
            return !closed;
        }
        void SectionLabel(string text) {
            var r=GUILayoutUtility.GetRect(10,S(20),GUILayout.ExpandWidth(true));
            Text(new Rect(r.x+S(4),r.y+S(2),r.width-S(8),r.height-S(2)),text,sSection);
        }
        void Help(string text,string icon=null,Color? tint=null) {
            text=KitText.Display(text);
            if(string.IsNullOrEmpty(text))return;
            if(icon==null||!hasIcons){GUILayout.Label(text,sHelp);return;}
            var style=new GUIStyle(sHelp){padding=new RectOffset((int)S(26),sHelp.padding.right,sHelp.padding.top,sHelp.padding.bottom)};
            GUILayout.Label(text,style);
            var r=GUILayoutUtility.GetLastRect();
            Glyph(new Rect(r.x+S(4),r.y+S(3),S(20),S(18)),icon,tint??(Color)kAccent);
        }
        void Hint(string text) {
            text=KitText.Display(text);
            if(string.IsNullOrEmpty(text))return;
            var style=new GUIStyle(sDimWrap){fontSize=Mathf.Max(9,F-1),padding=Pad(6,6,1,3)};
            GUILayout.Label(text,style);
        }

        // ── numbers ──
        float ScrubLabel(Rect label,float value,float step) {
            int id=GUIUtility.GetControlID(FocusType.Passive);var e=Event.current;
            switch(e.GetTypeForControl(id)) {
                case EventType.MouseDown:
                    if(e.button==0&&Over(label)){GUIUtility.hotControl=id;GUIUtility.keyboardControl=0;scrubFrom=value;scrubX=e.mousePosition.x;scrubMoved=false;e.Use();}break;
                case EventType.MouseDrag:
                    if(GUIUtility.hotControl==id) {
                        float dx=(e.mousePosition.x-scrubX)/ui;
                        if(Mathf.Abs(dx)>2)scrubMoved=true;
                        if(scrubMoved)value=scrubFrom+dx*step*(e.shift?10f:e.control?0.1f:1f);
                        e.Use();
                    }break;
                case EventType.MouseUp:
                    if(GUIUtility.hotControl==id){GUIUtility.hotControl=0;e.Use();}break;
                case EventType.Repaint:
                    if(GUIUtility.hotControl==id)Fill(new Rect(label.x,label.yMax-1,label.width,1),kAccent);break;
            }
            return value;
        }
        string NumberText(Rect r,string shown,string name) {
            UnityEngine.GUI.SetNextControlName(name);
            bool focused=UnityEngine.GUI.GetNameOfFocusedControl()==name;
            if(focused&&editName!=name){editName=name;editText=shown;}
            if(!focused&&editName==name)editName=null;
            string current=focused?editText:shown;
            string typed=UnityEngine.GUI.TextField(r,current,14,sField);
            if(focused)editText=typed;
            return typed;
        }
        int IntField(Rect field,Rect label,int value,int min,int max,bool steppers=true) {
            float range=(float)max-min;
            float step=max!=int.MaxValue&&min!=int.MinValue&&range>0?Mathf.Max(0.08f,range/260f):0.25f;
            // Compare as floats so large values are not disturbed by the round trip when nothing was dragged.
            float asFloat=value,dragged=ScrubLabel(label,asFloat,step);
            if(dragged!=asFloat)value=(int)Mathf.Clamp(Mathf.Round(dragged),-2.1e9f,2.1e9f);
            float bw=steppers?S(17):0;
            var text=new Rect(field.x,field.y,field.width-bw*2-(steppers?S(2):0),field.height);
            int id=GUIUtility.GetControlID(FocusType.Passive);
            string name="lab.num."+id;
            string typed=NumberText(text,value.ToString(CultureInfo.InvariantCulture),name);
            if(int.TryParse(typed,NumberStyles.Integer,CultureInfo.InvariantCulture,out int parsed)&&parsed!=value&&UnityEngine.GUI.GetNameOfFocusedControl()==name)value=parsed;
            if(steppers) {
                int jump=Event.current.shift?10:1;
                var seg=new GUIStyle(sSeg){fixedHeight=field.height};
                if(UnityEngine.GUI.Button(new Rect(text.xMax+S(2),field.y,bw,field.height),"−",seg)){value=(int)Math.Max(int.MinValue,(long)value-jump);GUIUtility.keyboardControl=0;}
                if(UnityEngine.GUI.Button(new Rect(text.xMax+S(2)+bw,field.y,bw,field.height),"+",seg)){value=(int)Math.Min(int.MaxValue,(long)value+jump);GUIUtility.keyboardControl=0;}
            }
            return value<min?min:value>max?max:value;
        }
        int IntRow(string label,int value,int min=int.MinValue,int max=int.MaxValue,string tip=null,int[] quick=null) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label,tip??"라벨을 좌우로 끌면 값이 바뀝니다. Shift ×10");
            var seg=quick!=null?new GUIStyle(sSeg){fixedHeight=field.height,fontSize=Mathf.Max(9,F-1)}:null;
            // Quick values need their whole number visible; in a narrow column they are left out rather than clipped.
            float need=quick!=null?Mathf.Max(S(22),quick.Max(q=>seg.CalcSize(new GUIContent(q.ToString())).x)+S(6)):0;
            float each=Mathf.Max(need,S(30));
            if(quick!=null&&each*quick.Length>field.width*0.5f)each=need;
            if(quick!=null&&each*quick.Length<=field.width*0.6f) {
                float qw=each*quick.Length;
                var qr=new Rect(field.xMax-qw,field.y,qw,field.height);field.width-=qw+S(3);
                for(int i=0;i<quick.Length;i++)
                    if(UnityEngine.GUI.Button(new Rect(qr.x+i*each,qr.y,each,qr.height),quick[i].ToString(),value==quick[i]?new GUIStyle(sSegOn){fixedHeight=field.height,fontSize=seg.fontSize}:seg)){value=quick[i];GUIUtility.keyboardControl=0;}
            }
            return IntField(field,lab,value,min,max);
        }
        float SliderBar(Rect r,float value,float min,float max) {
            int id=GUIUtility.GetControlID(FocusType.Passive);var e=Event.current;
            float knob=S(12),x0=r.x+knob*0.5f,x1=r.xMax-knob*0.5f;
            switch(e.GetTypeForControl(id)) {
                case EventType.MouseDown:
                    if(e.button==0&&Over(r)){GUIUtility.hotControl=id;GUIUtility.keyboardControl=0;value=Mathf.Lerp(min,max,Mathf.InverseLerp(x0,x1,e.mousePosition.x));e.Use();}break;
                case EventType.MouseDrag:
                    if(GUIUtility.hotControl==id){value=Mathf.Lerp(min,max,Mathf.InverseLerp(x0,x1,e.mousePosition.x));e.Use();}break;
                case EventType.MouseUp:
                    if(GUIUtility.hotControl==id){GUIUtility.hotControl=0;e.Use();}break;
                case EventType.Repaint: {
                    float t=Mathf.InverseLerp(min,max,value),cy=Mathf.Round(r.center.y),kx=Mathf.Round(Mathf.Lerp(x0,x1,t));
                    Fill(new Rect(r.x,cy-S(1),r.width,S(3)),new Color32(28,28,28,255));
                    Fill(new Rect(r.x,cy-S(1),kx-r.x,S(3)),new Color32(94,128,166,255));
                    bool hot=GUIUtility.hotControl==id||Over(r);
                    Image(new Rect(kx-knob*0.5f,cy-knob*0.5f+S(0.5f),knob,knob),dotTex,hot?Color.white:(Color)new Color32(190,190,190,255));
                    break;
                }
            }
            return value;
        }
        float FloatRow(string label,float value,float min,float max,string format="0.00",string tip=null,float reset=float.NaN) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label,tip);
            float nw=S(46);
            float v=ScrubLabel(lab,value,(max-min)/260f);
            if(v!=value)value=Mathf.Clamp(v,min,max);
            var e=Event.current;
            if(!float.IsNaN(reset)&&e.type==EventType.MouseDown&&e.button==1&&Over(new Rect(row.x,row.y,row.width,row.height))){value=reset;e.Use();}
            value=SliderBar(new Rect(field.x,field.y,field.width-nw-S(4),field.height),value,min,max);
            int id=GUIUtility.GetControlID(FocusType.Passive);string name="lab.num."+id;
            string typed=NumberText(new Rect(field.xMax-nw,field.y,nw,field.height),value.ToString(format,CultureInfo.InvariantCulture),name);
            if(UnityEngine.GUI.GetNameOfFocusedControl()==name&&float.TryParse(typed,NumberStyles.Float,CultureInfo.InvariantCulture,out float parsed)&&!float.IsNaN(parsed))value=Mathf.Clamp(parsed,min,max);
            return value;
        }
        bool CheckBox(Rect r,bool value) {
            float n=checkOff?checkOff.width:S(14);
            var box=new Rect(r.x,Mathf.Round(r.center.y-n*0.5f),n,n);
            Image(box,value?checkOn:checkOff,Color.white);
            if(Pressed(new Rect(r.x,r.y,Mathf.Max(n,r.width),r.height))){value=!value;GUIUtility.keyboardControl=0;}
            return value;
        }
        bool ToggleRow(string label,bool value,string tip=null) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label,tip);
            bool next=CheckBox(new Rect(field.x,field.y,S(20),field.height),value);
            if(Pressed(lab))next=!next;
            return next;
        }
        // Checkbox first, label across the rest of the row: for lists of on/off switches in a narrow dock.
        bool CheckRow(string label,bool value,string tip=null) {
            var row=RowRect();
            var box=new Rect(row.x+S(6),row.y+1,S(20),RH);
            bool next=CheckBox(box,value);
            var lab=new Rect(box.xMax+S(2),row.y+1,row.xMax-box.xMax-S(6),RH);
            Label(lab,label,tip);
            if(Pressed(lab))next=!next;
            return next;
        }
        // ButtonRow that wraps onto more rows when the labels would be cut off at this width.
        void ButtonFlow(float width,params (string icon,string label,string tip,System.Action run,int style,bool enabled)[] buttons) {
            if(buttons.Length==0)return;
            float gap=S(3),need=buttons.Max(b=>TextWidth(b.label,sLabel))+S(hasIcons?28:12);
            int per=Mathf.Clamp((int)((width-S(8)+gap)/(need+gap)),1,buttons.Length);
            for(int i=0;i<buttons.Length;i+=per)ButtonRow(buttons.Skip(i).Take(per).ToArray());
        }
        string TextRow(string label,string value,string tip=null,int limit=200) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label,tip);
            return UnityEngine.GUI.TextField(field,value??"",limit,sField);
        }
        int Segments(Rect r,int index,string[] options,string[] tips=null,Color?[] tints=null) {
            float each=r.width/options.Length;
            for(int i=0;i<options.Length;i++) {
                var b=new Rect(Mathf.Round(r.x+i*each),r.y,Mathf.Round(r.x+(i+1)*each)-Mathf.Round(r.x+i*each),r.height);
                var style=new GUIStyle(i==index?sSegOn:sSeg){fixedHeight=r.height};
                if(tints!=null&&tints[i].HasValue&&i!=index)style.normal.textColor=style.hover.textColor=tints[i].Value;
                if(tips!=null)Tip(b,tips[i]);
                if(UnityEngine.GUI.Button(b,Fit(options[i],style,b.width),style)){index=i;GUIUtility.keyboardControl=0;}
            }
            return index;
        }
        int SegmentRow(string label,int index,string[] options,string tip=null) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label,tip);
            return Segments(field,index,options);
        }
        void ReadRow(string label,string value,Color? tint=null,string tip=null) {
            var row=RowRect(RH);var field=Split(row,out var lab);
            Text(lab,Fit(label,sDim,lab.width),sDim);
            Text(field,Fit(value??"",sLabel,field.width),sLabel,tint??(Color)kText);
            Tip(new Rect(row.x,row.y,row.width,row.height),tip??(TextWidth(value??"",sLabel)>field.width?value:null));
        }
        // Meter with an optional click-to-set behaviour.
        float Meter(Rect r,float value,float max,Color fill,string text,bool editable=false) {
            float t=max<=0?0:Mathf.Clamp01(value/max);
            Fill(r,new Color32(24,24,24,255));
            Fill(new Rect(r.x+1,r.y+1,Mathf.Round((r.width-2)*t),r.height-2),fill);
            Text(r,text,sCenter,Color.white);
            if(!editable)return value;
            int id=GUIUtility.GetControlID(FocusType.Passive);var e=Event.current;
            if(e.GetTypeForControl(id)==EventType.MouseDown&&e.button==0&&Over(r)){GUIUtility.hotControl=id;e.Use();value=Mathf.Round(max*Mathf.InverseLerp(r.x+1,r.xMax-1,e.mousePosition.x));}
            else if(e.GetTypeForControl(id)==EventType.MouseDrag&&GUIUtility.hotControl==id){e.Use();value=Mathf.Round(max*Mathf.InverseLerp(r.x+1,r.xMax-1,e.mousePosition.x));}
            else if(e.GetTypeForControl(id)==EventType.MouseUp&&GUIUtility.hotControl==id){GUIUtility.hotControl=0;e.Use();meterReleased=true;}
            return value;
        }
        bool meterReleased;

        // ── choice (dropdown / object field) ──
        readonly Dictionary<string,Dictionary<string,Choice>> choiceIndex=new Dictionary<string,Dictionary<string,Choice>>();
        readonly Dictionary<string,float> choiceStamp=new Dictionary<string,float>();
        Choice FindChoice(string source,string id) {
            if(source==null||!catalogs.ContainsKey(source))return null;
            bool live=LiveSource(source)||source.StartsWith("world.",StringComparison.Ordinal);
            if(!choiceIndex.TryGetValue(source,out var map)||(live&&Time.realtimeSinceStartup-choiceStamp[source]>1f)) {
                map=new Dictionary<string,Choice>();
                try { foreach(var c in catalogs[source]())if(c!=null&&c.Id!=null&&!map.ContainsKey(c.Id))map[c.Id]=c; } catch(Exception) { }
                if(map.Count==0&&!live&&(!EClass.core||!EClass.core.sources||!EClass.sources.initialized))return null;
                choiceIndex[source]=map;choiceStamp[source]=Time.realtimeSinceStartup;
            }
            return id!=null&&map.TryGetValue(id,out var hit)?hit:null;
        }
        void ForgetChoices(){choiceIndex.Clear();choiceStamp.Clear();thumbCache.Clear();thumbStamp.Clear();}
        // Looks like Unity's object field: thumbnail, name, and a picker that opens on click.
        void ChoiceField(Rect r,string source,string value,Action<string> set,string emptyLabel="없음",bool allowEmpty=false,string title=null) {
            var choice=FindChoice(source,value);
            bool empty=string.IsNullOrEmpty(value);
            if(UnityEngine.GUI.Button(r,"",sPopup)) {
                OpenPicker(ToScreen(r),source,value,c=>set(c.Id),title,null,allowEmpty);
            }
            if(!Painting)return;
            float x=r.x+S(4);
            var thumb=empty?default(Thumb):ThumbFor(source,value);
            if(thumb.Any){DrawThumb(new Rect(x,r.y+1,r.height-2,r.height-2),thumb);x+=r.height+S(1);}
            string text=empty?emptyLabel:choice!=null?choice.Label:value;
            Text(new Rect(x,r.y,r.xMax-x-S(15),r.height),Fit(text,sLabel,r.xMax-x-S(15)),sLabel,empty||choice==null&&!empty&&false?(Color)kDim:(Color)kBright);
            Tri(new Rect(r.xMax-S(15),r.y,S(13),r.height),true,kDim);
            if(choice!=null)Tip(r,choice.Label+"   "+choice.Id+(string.IsNullOrEmpty(choice.Detail)?"":"\n"+choice.Detail));
        }
        void ChoiceRow(string label,string source,string value,Action<string> set,string emptyLabel="없음",bool allowEmpty=false,string tip=null) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label,tip);
            ChoiceField(field,source,value,set,emptyLabel,allowEmpty,label);
        }
        // Plain dropdown over a fixed option list.
        int DropRow(string label,int index,string[] options,string tip=null) {
            var row=RowRect();var field=Split(row,out var lab);
            Label(lab,label,tip);
            return Drop(field,index,options);
        }
        int dropResult=-1,dropFor;
        int Drop(Rect r,int index,string[] options) {
            int id=GUIUtility.GetControlID(FocusType.Passive);
            if(dropFor==id&&dropResult>=0){index=dropResult;dropResult=-1;dropFor=0;}
            if(UnityEngine.GUI.Button(r,"",sPopup)) {
                var screen=ToScreen(r);
                OpenMenu(new Vector2(screen.x,screen.yMax),options.Select((o,i)=>new MenuItem(null,o,()=>{dropFor=id;dropResult=i;}){Checked=i==index}));
            }
            Text(new Rect(r.x+S(5),r.y,r.width-S(20),r.height),Fit(index>=0&&index<options.Length?options[index]:"",sLabel,r.width-S(20)),sLabel,kBright);
            Tri(new Rect(r.xMax-S(15),r.y,S(13),r.height),true,kDim);
            return index;
        }

        // ── typed command arguments ──
        static readonly Regex rangePattern=new Regex(@"(-?\d+(?:\.\d+)?)\s*[~∼-]\s*(-?\d+(?:\.\d+)?)",RegexOptions.Compiled);
        static readonly HashSet<string> segmentedSources=new HashSet<string>{"ct.bless","ct.hostility","world.access","world.heightModes"};
        void Resolve(Arg a) {
            if(a.Resolved)return;
            a.Resolved=true;
            if(a.Kind!=ArgKind.Auto)return;
            string text=a.Label+" "+a.Hint;
            if(a.Source!=null){a.Kind=ArgKind.Choice;return;}
            var m=rangePattern.Match(text.Replace("0은","").Replace("-1은",""));
            bool isInt=int.TryParse(a.Default,NumberStyles.Integer,CultureInfo.InvariantCulture,out _);
            bool isFloat=float.TryParse(a.Default,NumberStyles.Float,CultureInfo.InvariantCulture,out _);
            if(a.Label.Contains("1 /")&&a.Label.Contains("0")&&isInt){a.Kind=ArgKind.Bool;return;}
            if(m.Success&&isFloat) {
                a.Min=float.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);a.Max=float.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
                bool fractional=m.Value.Contains(".")||a.Default.Contains(".")||(a.Max-a.Min<=4&&a.Label.Contains("배율"))||a.Hint.Contains("-1~1")||a.Label.Contains("확대율")||a.Label.Contains("보정");
                a.Kind=fractional?ArgKind.Float:ArgKind.Int;
                if(a.Hint.Contains("-1은")&&a.Kind==ArgKind.Float){a.Min=-1;}
                return;
            }
            if(isInt&&a.Default.Length>0){a.Kind=ArgKind.Int;return;}
            if(isFloat&&a.Default.Contains(".")){a.Kind=ArgKind.Float;a.Min=0;a.Max=Mathf.Max(1,float.Parse(a.Default,CultureInfo.InvariantCulture)*4);return;}
            a.Kind=ArgKind.Text;
        }
        void ArgRow(Command c,int i) {
            var a=c.Args[i];Resolve(a);
            string value=c.Values[i]??"";
            string tip=string.IsNullOrEmpty(a.Hint)?null:a.Hint;
            switch(a.Kind) {
                case ArgKind.Choice: {
                    bool optional=string.IsNullOrEmpty(a.Default)&&(a.Hint.Contains("비우면")||a.Hint.Contains("비움"));
                    if(segmentedSources.Contains(a.Source)) {
                        List<Choice> options;
                        try { options=catalogs[a.Source]().ToList(); } catch(Exception) { options=new List<Choice>(); }
                        if(options.Count>0&&options.Count<=5) {
                            int at=options.FindIndex(o=>o.Id==value);
                            int next=SegmentRow(a.Label,at,options.Select(o=>o.Label).ToArray(),tip);
                            if(next!=at&&next>=0)c.Values[i]=options[next].Id;
                            break;
                        }
                    }
                    ChoiceRow(a.Label,a.Source,value,v=>c.Values[i]=v,optional?"기본값":"선택…",optional,tip);
                    break;
                }
                case ArgKind.Int: {
                    int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out int n);
                    // Limits are stored as float; anything at or beyond the int range means "unbounded".
                    int min=float.IsNaN(a.Min)||a.Min<=-2e9f?int.MinValue:(int)a.Min,max=float.IsNaN(a.Max)||a.Max>=2e9f?int.MaxValue:(int)a.Max;
                    if(value.Length==0&&a.Default.Length==0) {
                        // Optional number: keep it blank until the user asks for a value.
                        var row=RowRect();var field=Split(row,out var lab);Label(lab,a.Label,tip);
                        string typed=UnityEngine.GUI.TextField(field,value,12,sField);
                        if(typed!=value&&(typed.Length==0||int.TryParse(typed,out _)))c.Values[i]=typed;
                        if(typed.Length==0)Text(new Rect(field.x+S(6),field.y,field.width,field.height),a.Hint,sDim);
                        break;
                    }
                    int next2=IntRow(a.Label,n,min,max,tip);
                    if(next2!=n||value.Length==0)c.Values[i]=next2.ToString(CultureInfo.InvariantCulture);
                    break;
                }
                case ArgKind.Float: {
                    float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out float f);
                    float.TryParse(a.Default,NumberStyles.Float,CultureInfo.InvariantCulture,out float def);
                    float next=FloatRow(a.Label,f,a.Min,a.Max,"0.00",(tip==null?"":tip+"\n")+"우클릭: 기본값",def);
                    if(next!=f)c.Values[i]=next.ToString("0.###",CultureInfo.InvariantCulture);
                    break;
                }
                case ArgKind.Bool: {
                    bool on=value=="1"||value.Equals("true",StringComparison.OrdinalIgnoreCase);
                    bool next=ToggleRow(a.Label.Split('1')[0].Trim(' ','/'),on,a.Label);
                    if(next!=on)c.Values[i]=next?"1":"0";
                    break;
                }
                default: {
                    var row=RowRect();var field=Split(row,out var lab);Label(lab,a.Label,tip);
                    c.Values[i]=UnityEngine.GUI.TextField(field,value,500,sField);
                    if(c.Values[i].Length==0&&!string.IsNullOrEmpty(a.Hint))Text(new Rect(field.x+S(6),field.y,field.width-S(8),field.height),Fit(a.Hint,sDim,field.width-S(8)),sDim);
                    break;
                }
            }
        }
    }
}
