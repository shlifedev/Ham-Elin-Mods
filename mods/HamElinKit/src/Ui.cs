using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Theme, textures, styles and drawing primitives. Every metric goes through S() so the
    // interface stays pixel-sharp at any scale instead of stretching the GUI matrix.
    public sealed partial class Lab {
        static readonly Color32 kWin=new Color32(56,56,56,255), kDark=new Color32(40,40,40,255), kBar=new Color32(60,60,60,255),
            kHead=new Color32(64,64,64,255), kField=new Color32(42,42,42,255), kFieldLine=new Color32(30,30,30,255),
            kBtn=new Color32(88,88,88,255), kBtnHot=new Color32(103,103,103,255), kBtnDown=new Color32(70,96,124,255), kBtnLine=new Color32(48,48,48,255),
            kSel=new Color32(44,93,135,255), kHover=new Color32(72,72,72,255), kLine=new Color32(26,26,26,255), kSplit=new Color32(35,35,35,255),
            kText=new Color32(210,210,210,255), kDim=new Color32(146,146,146,255), kBright=new Color32(240,240,240,255),
            kAccent=new Color32(76,146,214,255), kWarn=new Color32(255,193,7,255), kBad=new Color32(255,110,100,255), kGood=new Color32(118,204,124,255);

        // Segoe MDL2 Assets code points (checked against the installed font).
        const string IcMenu="", IcAdd="", IcClose="", IcMore="", IcGear="", IcFilter="", IcList="",
            IcSearch="", IcRight="", IcLeft="", IcRefresh="", IcLock="", IcStar="", IcStarOn="",
            IcMinus="", IcCheck="", IcTrash="", IcSave="", IcMove="", IcErase="", IcChecklist="",
            IcSound="", IcPlay="", IcPause="", IcStop="", IcPencil="", IcPerson="", IcPeople="",
            IcError="", IcUnlock="", IcCalendar="", IcPalette="", IcEye="", IcBox="", IcWarn="",
            IcCart="", IcFlag="", IcGamepad="", IcHome="", IcHistory="", IcTarget="", IcLayers="",
            IcClock="", IcMap="", IcBook="", IcBulb="", IcSync="", IcDownload="", IcDoc="",
            IcOpen="", IcGrid="", IcSwap="", IcCursor="", IcFolder="", IcPicture="", IcCopy="",
            IcSort="", IcKey="", IcTag="", IcLibrary="", IcWorld="", IcWrench="", IcTimer="",
            IcBolt="", IcInfo="", IcChip="", IcPulse="", IcChart="", IcSliders="", IcShield="",
            IcPuzzle="", IcHeart="", IcBug="", IcNote="", IcTiles="", IcBrush="", IcCat="",
            IcCamera="", IcCloud="", IcSun="", IcMoon="", IcUndo="", IcExpand="", IcShrink="",
            IcPin="", IcUp="", IcDown="", IcBag="", IcTable="", IcSmile="", IcAddUser="",
            IcFolderOpen="", IcHelp="", IcDice="", IcZoomIn="", IcSkull="", IcSwords="", IcTerrain="";

        float ui=1f;
        int F=12;
        float RH=20;
        GUISkin skin;
        Font uiFont, iconFont;
        bool hasIcons;
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        readonly Dictionary<int,Texture2D> flats=new Dictionary<int,Texture2D>();
        Texture2D triRight, triDown, dotTex, ringTex, checkOff, checkOn, softTex;
        GUIStyle sLabel,sWrap,sDim,sDimWrap,sBold,sTitle,sSmall,sCenter,sRight,sButton,sPrimary,sDanger,sMini,sMiniOn,sField,sPopup,
            sHeader,sTab,sInset,sHelp,sTip,sWindow,sIcon,sIconBig,sSection,sCell,sBadge,sSeg,sSegOn,sLink;
        // Names kept for pages written against the first panel.
        GUIStyle hero, subtitle, groupBtn, nav, selectedNav, card, primary, quiet, eyebrow, pane;

        float S(float v)=>Mathf.Round(v*ui);
        static float AutoScale()=>Screen.height>=2000?1.75f:Screen.height>=1300?1.25f:1f;

        Texture2D NewTex(int w,int h,Func<int,int,Color> pixel) {
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var data=new Color[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)data[y*w+x]=pixel(x,y);
            t.SetPixels(data);t.Apply(false,true);owned.Add(t);return t;
        }
        Texture2D Flat(Color32 c) {
            int key=c.r<<24|c.g<<16|c.b<<8|c.a;
            if(!flats.TryGetValue(key,out var t)||!t)flats[key]=t=NewTex(1,1,(x,y)=>c);
            return t;
        }
        // Rounded rectangle for nine-slice backgrounds.
        Texture2D Round(float radius,Color fill,Color line,float lineWidth=1f) {
            int r=Mathf.Max(1,Mathf.CeilToInt(radius)),n=r*2+4;float half=n*0.5f;
            return NewTex(n,n,(x,y)=>{
                float qx=Mathf.Abs(x+0.5f-half)-(half-radius),qy=Mathf.Abs(y+0.5f-half)-(half-radius);
                float d=new Vector2(Mathf.Max(qx,0),Mathf.Max(qy,0)).magnitude+Mathf.Min(Mathf.Max(qx,qy),0)-radius;
                Color c=line.a<=0?fill:Color.Lerp(fill,line,Mathf.Clamp01(d+lineWidth+0.5f));
                c.a*=Mathf.Clamp01(0.5f-d);return c;
            });
        }
        RectOffset Edge(float radius){int b=Mathf.Max(1,Mathf.CeilToInt(radius))+1;return new RectOffset(b,b,b,b);}
        RectOffset Pad(float l,float r,float t,float b)=>new RectOffset((int)S(l),(int)S(r),(int)S(t),(int)S(b));
        GUIStyle Txt(int size,Color color,FontStyle weight=FontStyle.Normal,TextAnchor align=TextAnchor.MiddleLeft,bool wrap=false) {
            var s=new GUIStyle{font=uiFont,fontSize=size,fontStyle=weight,alignment=align,wordWrap=wrap,clipping=TextClipping.Clip,richText=false,padding=Pad(2,2,1,1)};
            s.normal.textColor=color;return s;
        }
        GUIStyle Skinned(GUIStyle s,float radius,Color normal,Color hover,Color active,Color line) {
            s.border=Edge(radius);
            s.normal.background=Round(radius,normal,line);s.hover.background=Round(radius,hover,line);
            s.active.background=Round(radius,active,line);s.focused.background=s.normal.background;
            s.onNormal.background=s.active.background;s.onHover.background=s.active.background;s.onActive.background=s.active.background;
            s.hover.textColor=s.active.textColor=s.focused.textColor=s.onNormal.textColor=s.onHover.textColor=s.onActive.textColor=s.normal.textColor;
            return s;
        }
        void BuildSkin() {
            DestroySkin();
            F=Mathf.Max(10,Mathf.RoundToInt(12*ui));RH=S(20);
            skin=UnityEngine.Object.Instantiate(UnityEngine.GUI.skin);skin.hideFlags=HideFlags.HideAndDontSave;owned.Add(skin);
            string[] fonts;
            switch(KitText.Code){
                case "KR": fonts=new[]{"Malgun Gothic","Noto Sans CJK KR","Arial Unicode MS"};break;
                case "JP": fonts=new[]{"Yu Gothic","Meiryo","Noto Sans CJK JP","MS Gothic","Malgun Gothic"};break;
                case "CN": fonts=new[]{"Microsoft YaHei","Noto Sans CJK SC","SimHei","Malgun Gothic"};break;
                case "ZHTW": fonts=new[]{"Microsoft JhengHei","Noto Sans CJK TC","Microsoft YaHei","Malgun Gothic"};break;
                default: fonts=new[]{"Segoe UI","Noto Sans","Arial","Malgun Gothic"};break;
            }
            uiFont=SkinManager.Instance?.fontSet?.ui?.source?.font;
            if(!uiFont || !uiFont.dynamic || (prefs.LanguageOverride!=null && KitText.Code!=KitLanguage.Resolve(Lang.langCode).Code)){
                var gameFont=uiFont;
                uiFont=Font.CreateDynamicFontFromOSFont(fonts,F);
                if(uiFont)owned.Add(uiFont);
                else uiFont=gameFont;
            }
            var installed=Font.GetOSInstalledFontNames();
            string iconName=new[]{"Segoe MDL2 Assets","Segoe Fluent Icons"}.FirstOrDefault(n=>installed.Contains(n));
            hasIcons=iconName!=null;
            iconFont=hasIcons?Font.CreateDynamicFontFromOSFont(iconName,F):null;
            if(iconFont)owned.Add(iconFont);
            float rr=S(3);
            sLabel=Txt(F,kText);sWrap=Txt(F,kText,FontStyle.Normal,TextAnchor.UpperLeft,true);
            BuildLanguageStyle();
            sDim=Txt(F,kDim);sDimWrap=Txt(F,kDim,FontStyle.Normal,TextAnchor.UpperLeft,true);
            sBold=Txt(F,kBright,FontStyle.Bold);sTitle=Txt(F+2,kBright,FontStyle.Bold);
            sSmall=Txt(Mathf.Max(9,F-1),kDim);sCenter=Txt(F,kText,FontStyle.Normal,TextAnchor.MiddleCenter);sRight=Txt(F,kDim,FontStyle.Normal,TextAnchor.MiddleRight);
            sSection=Txt(F,new Color32(170,196,222,255),FontStyle.Bold);sLink=Txt(F,kAccent);
            sCell=Txt(Mathf.Max(9,F-1),kText,FontStyle.Normal,TextAnchor.UpperCenter);sCell.padding=new RectOffset(0,0,0,0);
            sButton=Skinned(Txt(F,kBright,FontStyle.Normal,TextAnchor.MiddleCenter),rr,kBtn,kBtnHot,kBtnDown,kBtnLine);
            sButton.padding=Pad(8,8,2,3);sButton.margin=Pad(2,2,2,2);sButton.fixedHeight=RH;
            sPrimary=Skinned(Txt(F,Color.white,FontStyle.Bold,TextAnchor.MiddleCenter),rr,new Color32(58,114,176,255),new Color32(72,134,200,255),new Color32(44,93,135,255),new Color32(30,58,92,255));
            sPrimary.padding=sButton.padding;sPrimary.margin=sButton.margin;sPrimary.fixedHeight=RH;
            sDanger=Skinned(Txt(F,Color.white,FontStyle.Normal,TextAnchor.MiddleCenter),rr,new Color32(142,62,58,255),new Color32(170,76,70,255),new Color32(110,46,44,255),new Color32(70,30,28,255));
            sDanger.padding=sButton.padding;sDanger.margin=sButton.margin;sDanger.fixedHeight=RH;
            var clear=new Color(0,0,0,0);
            sMini=Skinned(Txt(F,kText,FontStyle.Normal,TextAnchor.MiddleCenter),rr,clear,new Color32(84,84,84,255),kBtnDown,clear);
            sMini.padding=Pad(5,5,1,2);sMini.margin=new RectOffset(0,0,0,0);
            sMiniOn=Skinned(Txt(F,Color.white,FontStyle.Normal,TextAnchor.MiddleCenter),rr,kBtnDown,new Color32(84,112,142,255),kBtnDown,new Color32(40,58,78,255));
            sMiniOn.padding=sMini.padding;sMiniOn.margin=sMini.margin;
            sSeg=Skinned(Txt(F,kText,FontStyle.Normal,TextAnchor.MiddleCenter),0.5f,kBtn,kBtnHot,kBtnDown,kBtnLine);sSeg.padding=Pad(3,3,1,2);
            sSegOn=Skinned(Txt(F,Color.white,FontStyle.Normal,TextAnchor.MiddleCenter),0.5f,kBtnDown,new Color32(84,112,142,255),kBtnDown,new Color32(40,58,78,255));sSegOn.padding=sSeg.padding;
            sField=Txt(F,kBright);sField.border=Edge(rr);sField.padding=Pad(5,5,2,2);sField.margin=Pad(2,2,2,2);sField.clipping=TextClipping.Clip;
            sField.normal.background=Round(rr,kField,kFieldLine);sField.hover.background=Round(rr,kField,new Color32(100,100,100,255));
            sField.focused.background=Round(rr,kField,kAccent);sField.hover.textColor=sField.focused.textColor=kBright;sField.fixedHeight=RH;
            sPopup=Skinned(Txt(F,kBright),rr,new Color32(81,81,81,255),kBtnHot,kBtnDown,kBtnLine);sPopup.padding=Pad(6,16,2,3);sPopup.fixedHeight=RH;
            sHeader=Txt(F,kBright,FontStyle.Bold);sHeader.padding=Pad(18,4,1,2);
            sTab=Txt(F,kText,FontStyle.Normal,TextAnchor.MiddleCenter);sTab.padding=Pad(3,4,1,2);
            sInset=new GUIStyle{border=Edge(rr),padding=Pad(6,6,5,5),margin=Pad(2,2,2,2)};sInset.normal.background=Round(rr,new Color32(49,49,49,255),new Color32(38,38,38,255));
            sHelp=Txt(Mathf.Max(9,F-1),kText,FontStyle.Normal,TextAnchor.UpperLeft,true);sHelp.border=Edge(rr);sHelp.padding=Pad(7,7,5,5);sHelp.margin=Pad(2,2,3,3);
            sHelp.normal.background=Round(rr,new Color32(64,64,64,255),new Color32(35,35,35,255));
            sTip=Txt(Mathf.Max(9,F-1),kBright,FontStyle.Normal,TextAnchor.UpperLeft,true);sTip.border=Edge(rr);sTip.padding=Pad(7,7,4,5);
            sTip.normal.background=Round(rr,new Color32(30,30,30,250),new Color32(96,96,96,255));
            sWindow=new GUIStyle{border=Edge(S(4)),padding=new RectOffset(1,1,1,1)};
            sWindow.normal.background=sWindow.onNormal.background=Round(S(4),kWin,new Color32(16,16,16,255));
            sIcon=new GUIStyle{font=iconFont,fontSize=Mathf.RoundToInt(F*1.1f),alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Overflow};sIcon.normal.textColor=Color.white;
            sIconBig=new GUIStyle(sIcon){fontSize=Mathf.RoundToInt(F*2.2f)};
            sBadge=Txt(Mathf.Max(9,F-2),kBright,FontStyle.Bold,TextAnchor.MiddleCenter);sBadge.border=Edge(rr);sBadge.padding=Pad(4,4,0,1);
            sBadge.normal.background=Round(rr,Color.white,clear);

            int tn=Mathf.Max(7,(int)S(8));
            triRight=NewTex(tn,tn,(x,y)=>new Color(1,1,1,TriAlpha((x+0.5f)/tn,Mathf.Abs((y+0.5f)/tn-0.5f),tn)));
            triDown=NewTex(tn,tn,(x,y)=>new Color(1,1,1,TriAlpha(1f-(y+0.5f)/tn,Mathf.Abs((x+0.5f)/tn-0.5f),tn)));
            int dn=(int)S(12);
            dotTex=NewTex(dn,dn,(x,y)=>new Color(1,1,1,Mathf.Clamp01(dn*0.5f-0.5f-new Vector2(x+0.5f-dn*0.5f,y+0.5f-dn*0.5f).magnitude)));
            ringTex=NewTex(dn,dn,(x,y)=>{float d=new Vector2(x+0.5f-dn*0.5f,y+0.5f-dn*0.5f).magnitude;return new Color(1,1,1,Mathf.Clamp01(dn*0.5f-0.5f-d)*Mathf.Clamp01(d-dn*0.5f+2.5f));});
            softTex=NewTex(16,16,(x,y)=>new Color(0,0,0,0.42f*Mathf.Clamp01(1f-new Vector2(x-7.5f,y-7.5f).magnitude/8f)));
            int cb=(int)S(14);
            checkOff=NewRoundBox(cb,false);checkOn=NewRoundBox(cb,true);

            // Legacy aliases so earlier pages pick up the compact look unchanged.
            hero=sTitle;subtitle=sDimWrap;eyebrow=sSection;
            nav=Skinned(Txt(F,kText),rr,new Color32(66,66,66,255),kHover,kBtnDown,new Color32(46,46,46,255));nav.padding=Pad(8,8,2,3);nav.margin=Pad(2,2,1,1);nav.fixedHeight=RH;
            selectedNav=Skinned(Txt(F,Color.white),rr,kSel,kSel,kSel,new Color32(30,58,92,255));selectedNav.padding=nav.padding;selectedNav.margin=nav.margin;selectedNav.fixedHeight=RH;
            groupBtn=nav;card=sInset;primary=sPrimary;quiet=sButton;pane=sInset;

            skin.font=uiFont;
            Copy(skin.label,sWrap);skin.label.margin=Pad(2,2,1,1);
            Copy(skin.button,sButton);Copy(skin.textField,sField);
            Copy(skin.box,sInset);skin.box.normal.textColor=kText;skin.box.font=uiFont;skin.box.fontSize=F;
            var tg=skin.toggle;tg.font=uiFont;tg.fontSize=F;tg.border=new RectOffset(cb,0,cb,0);tg.padding=new RectOffset(cb+(int)S(5),0,0,0);tg.margin=Pad(3,3,3,3);
            tg.overflow=new RectOffset(0,0,0,0);tg.fixedHeight=cb;tg.alignment=TextAnchor.MiddleLeft;
            tg.normal.background=tg.hover.background=tg.active.background=tg.focused.background=checkOff;
            tg.onNormal.background=tg.onHover.background=tg.onActive.background=tg.onFocused.background=checkOn;
            tg.normal.textColor=tg.hover.textColor=tg.active.textColor=tg.focused.textColor=tg.onNormal.textColor=tg.onHover.textColor=tg.onActive.textColor=tg.onFocused.textColor=kText;
            var hs=skin.horizontalSlider;hs.fixedHeight=S(12);hs.border=new RectOffset(2,2,0,0);hs.margin=Pad(4,4,5,3);hs.padding=new RectOffset(0,0,0,0);hs.overflow=new RectOffset(0,0,0,0);
            hs.normal.background=hs.hover.background=hs.active.background=hs.focused.background=NewTex(4,(int)S(12),(x,y)=>Mathf.Abs(y+0.5f-S(12)*0.5f)<S(1.5f)?(Color)new Color32(28,28,28,255):new Color(0,0,0,0));
            var ht=skin.horizontalSliderThumb;ht.fixedWidth=ht.fixedHeight=dn;ht.border=new RectOffset(0,0,0,0);ht.padding=new RectOffset(0,0,0,0);ht.overflow=new RectOffset(0,0,0,0);
            var knob=NewTex(dn,dn,(x,y)=>new Color(0.72f,0.72f,0.72f,Mathf.Clamp01(dn*0.5f-0.5f-new Vector2(x+0.5f-dn*0.5f,y+0.5f-dn*0.5f).magnitude)));
            var knobHot=NewTex(dn,dn,(x,y)=>new Color(0.93f,0.93f,0.93f,Mathf.Clamp01(dn*0.5f-0.5f-new Vector2(x+0.5f-dn*0.5f,y+0.5f-dn*0.5f).magnitude)));
            ht.normal.background=ht.focused.background=knob;ht.hover.background=ht.active.background=knobHot;
            int bar=(int)S(10);
            var thumb=Round(S(3),new Color32(98,98,98,255),new Color(0,0,0,0));var thumbHot=Round(S(3),new Color32(130,130,130,255),new Color(0,0,0,0));
            var track=Flat(new Color32(49,49,49,255));
            foreach(var sb in new[]{skin.verticalScrollbar,skin.horizontalScrollbar}) {
                sb.normal.background=sb.hover.background=sb.active.background=sb.focused.background=track;
                sb.border=new RectOffset(0,0,0,0);sb.margin=new RectOffset(0,0,0,0);sb.padding=new RectOffset(0,0,0,0);sb.overflow=new RectOffset(0,0,0,0);
            }
            skin.verticalScrollbar.fixedWidth=bar;skin.verticalScrollbar.fixedHeight=0;
            skin.horizontalScrollbar.fixedHeight=bar;skin.horizontalScrollbar.fixedWidth=0;
            foreach(var th in new[]{skin.verticalScrollbarThumb,skin.horizontalScrollbarThumb}) {
                th.normal.background=th.focused.background=thumb;th.hover.background=th.active.background=thumbHot;
                th.border=Edge(S(3));th.margin=new RectOffset(0,0,0,0);th.padding=new RectOffset(0,0,0,0);th.overflow=new RectOffset(-2,-2,-2,-2);
            }
            skin.verticalScrollbarThumb.fixedWidth=bar;skin.verticalScrollbarThumb.fixedHeight=0;
            skin.horizontalScrollbarThumb.fixedHeight=bar;skin.horizontalScrollbarThumb.fixedWidth=0;
            foreach(var b in new[]{skin.verticalScrollbarUpButton,skin.verticalScrollbarDownButton,skin.horizontalScrollbarLeftButton,skin.horizontalScrollbarRightButton}) {
                b.normal.background=b.hover.background=b.active.background=null;b.fixedHeight=0;b.fixedWidth=0;
                b.margin=new RectOffset(0,0,0,0);b.padding=new RectOffset(0,0,0,0);b.border=new RectOffset(0,0,0,0);
            }
            skin.scrollView.padding=new RectOffset(0,0,0,0);skin.scrollView.margin=new RectOffset(0,0,0,0);
            skin.window=sWindow;
            fitCache.Clear();skinScale=ui;
        }
        Texture2D NewRoundBox(int n,bool on) {
            float r=S(2.5f),half=n*0.5f;
            return NewTex(n,n,(x,y)=>{
                float qx=Mathf.Abs(x+0.5f-half)-(half-r),qy=Mathf.Abs(y+0.5f-half)-(half-r);
                float d=new Vector2(Mathf.Max(qx,0),Mathf.Max(qy,0)).magnitude+Mathf.Min(Mathf.Max(qx,qy),0)-r;
                Color fill=on?(Color)new Color32(58,114,176,255):(Color)kField,line=on?(Color)new Color32(30,58,92,255):(Color)new Color32(22,22,22,255);
                Color c=Color.Lerp(fill,line,Mathf.Clamp01(d+1.5f));
                if(on) {
                    // Check mark: two strokes in texture space (y grows upward).
                    float u=(x+0.5f)/n,v=(y+0.5f)/n;
                    float a=SegDist(u,v,0.24f,0.50f,0.42f,0.30f),b=SegDist(u,v,0.42f,0.30f,0.77f,0.70f);
                    c=Color.Lerp(c,Color.white,Mathf.Clamp01((0.075f-Mathf.Min(a,b))*n));
                }
                c.a=Mathf.Clamp01(0.5f-d);return c;
            });
        }
        // Filled triangle pointing along `along` (0..1); `across` is the distance from its centre line.
        static float TriAlpha(float along,float across,int size) {
            float half=0.44f*(0.86f-along)/0.66f;
            return Mathf.Clamp01((half-across)*size+0.5f)*Mathf.Clamp01((along-0.2f)*size+0.5f);
        }
        static float SegDist(float px,float py,float ax,float ay,float bx,float by) {
            float vx=bx-ax,vy=by-ay,wx=px-ax,wy=py-ay;float t=Mathf.Clamp01((wx*vx+wy*vy)/(vx*vx+vy*vy));
            float dx=px-(ax+vx*t),dy=py-(ay+vy*t);return Mathf.Sqrt(dx*dx+dy*dy);
        }
        static void Copy(GUIStyle to,GUIStyle from) {
            to.font=from.font;to.fontSize=from.fontSize;to.fontStyle=from.fontStyle;to.alignment=from.alignment;to.wordWrap=from.wordWrap;
            to.clipping=from.clipping;to.border=from.border;to.padding=from.padding;to.margin=from.margin;to.fixedHeight=from.fixedHeight;
            to.fixedWidth=from.fixedWidth;to.overflow=new RectOffset(0,0,0,0);to.contentOffset=Vector2.zero;to.stretchWidth=true;
            to.normal.background=from.normal.background;to.hover.background=from.hover.background;to.active.background=from.active.background;
            to.focused.background=from.focused.background;to.onNormal.background=from.onNormal.background;to.onHover.background=from.onHover.background;
            to.onActive.background=from.onActive.background;to.onFocused.background=from.onNormal.background;
            to.normal.textColor=to.hover.textColor=to.active.textColor=to.focused.textColor=to.onNormal.textColor=to.onHover.textColor=to.onActive.textColor=to.onFocused.textColor=from.normal.textColor;
        }
        float skinScale=-1;
        void DestroySkin() {
            foreach(var o in owned)if(o)Destroy(o);
            owned.Clear();flats.Clear();flagTextures.Clear();skin=null;uiFont=null;iconFont=null;
        }

        // ── primitives ──
        static bool Painting=>Event.current.type==EventType.Repaint;
        static void Fill(Rect r,Color c) {
            if(!Painting)return;
            var o=UnityEngine.GUI.color;UnityEngine.GUI.color=c;UnityEngine.GUI.DrawTexture(r,Texture2D.whiteTexture);UnityEngine.GUI.color=o;
        }
        static void Image(Rect r,Texture t,Color c) {
            if(!Painting||!t)return;
            var o=UnityEngine.GUI.color;UnityEngine.GUI.color=c;UnityEngine.GUI.DrawTexture(r,t);UnityEngine.GUI.color=o;
        }
        static void Outline(Rect r,Color c,float t=1) {
            Fill(new Rect(r.x,r.y,r.width,t),c);Fill(new Rect(r.x,r.yMax-t,r.width,t),c);
            Fill(new Rect(r.x,r.y+t,t,r.height-t*2),c);Fill(new Rect(r.xMax-t,r.y+t,t,r.height-t*2),c);
        }
        void Glyph(Rect r,string glyph,Color c,bool big=false) {
            if(!Painting||!hasIcons)return;
            var o=UnityEngine.GUI.contentColor;UnityEngine.GUI.contentColor=c;UnityEngine.GUI.Label(r,glyph,big?sIconBig:sIcon);UnityEngine.GUI.contentColor=o;
        }
        void Text(Rect r,string text,GUIStyle style) { if(Painting)UnityEngine.GUI.Label(r,KitText.Display(text),style); }
        void Text(Rect r,string text,GUIStyle style,Color c)=>DrawLiteral(r,KitText.Display(text),style,c);
        void DrawName(Rect r,string name,GUIStyle style,Color? tint=null) {
            if(Painting)DrawLiteral(r,FitLiteral(name,style,r.width),style,tint??style.normal.textColor);
        }
        void DrawLiteral(Rect r,string text,GUIStyle style,Color c) {
            if(!Painting)return;
            var keep=style.normal.textColor;style.normal.textColor=c;
            UnityEngine.GUI.Label(r,text,style);style.normal.textColor=keep;
        }
        void Tri(Rect r,bool open,Color c) {
            var t=open?triDown:triRight;if(!t)return;
            Image(new Rect(Mathf.Round(r.center.x-t.width*0.5f),Mathf.Round(r.center.y-t.height*0.5f),t.width,t.height),t,c);
        }
        void Badge(Rect r,string text,Color bg) {
            if(!Painting)return;
            var o=UnityEngine.GUI.backgroundColor;UnityEngine.GUI.backgroundColor=bg;UnityEngine.GUI.Label(r,KitText.Display(text),sBadge);UnityEngine.GUI.backgroundColor=o;
        }
        readonly Dictionary<string,string> fitCache=new Dictionary<string,string>();
        // Trim with an ellipsis so labels never bleed into the next column.
        string Fit(string text,GUIStyle style,float width)=>FitLiteral(KitText.Display(text),style,width);
        string FitLiteral(string text,GUIStyle style,float width) {
            if(string.IsNullOrEmpty(text))return "";
            if(text.Length<=3)return text;
            string key=style.fontSize+(style.fontStyle==FontStyle.Bold?"b":"n")+(int)width+"|"+text;
            if(fitCache.TryGetValue(key,out var hit))return hit;
            if(fitCache.Count>6000)fitCache.Clear();
            string result=text;
            float room=width-style.padding.horizontal;
            if(style.CalcSize(new GUIContent(text)).x-style.padding.horizontal>room) {
                int lo=1,hi=text.Length-1;
                while(lo<hi){int mid=(lo+hi+1)/2;if(style.CalcSize(new GUIContent(text.Substring(0,mid)+"…")).x-style.padding.horizontal<=room)lo=mid;else hi=mid-1;}
                result=text.Substring(0,lo)+"…";
            }
            fitCache[key]=result;return result;
        }
        // Wrapped text cut to a number of lines, ending in an ellipsis. Returns display text; draw it with DrawLiteral.
        string FitLines(string text,GUIStyle style,float width,int lines) {
            text=KitText.Display(text);
            if(string.IsNullOrEmpty(text))return "";
            string key="L"+lines+"|"+style.fontSize+"|"+(int)width+"|"+text;
            if(fitCache.TryGetValue(key,out var hit))return hit;
            if(fitCache.Count>6000)fitCache.Clear();
            // Measured, because line spacing differs between the fonts of each language.
            float max=style.CalcHeight(new GUIContent(string.Join("\n",Enumerable.Repeat("Ag",lines))),width)+1;
            string result=text;
            if(style.CalcHeight(new GUIContent(text),width)>max) {
                int lo=1,hi=text.Length-1;
                while(lo<hi){int mid=(lo+hi+1)/2;if(style.CalcHeight(new GUIContent(text.Substring(0,mid).TrimEnd()+"…"),width)<=max)lo=mid;else hi=mid-1;}
                result=text.Substring(0,lo).TrimEnd()+"…";
            }
            fitCache[key]=result;return result;
        }

        // ── pointer helpers ──
        bool inWindow;
        Rect popupRect;
        bool PopupOpen=>popup!=null||dialog!=null;
        bool Over(Rect r) {
            var m=Event.current.mousePosition;
            if(!inWindow&&PopupOpen&&popupRect.Contains(m))return false;
            return r.Contains(m);
        }
        bool Pressed(Rect r,int button=0) {
            var e=Event.current;
            if(e.type!=EventType.MouseDown||e.button!=button||!Over(r))return false;
            GUIUtility.keyboardControl=0;
            e.Use();return true;
        }
        static Rect ToScreen(Rect r){var p=GUIUtility.GUIToScreenPoint(new Vector2(r.x,r.y));return new Rect(p.x,p.y,r.width,r.height);}

        // ── buttons ──
        bool Button(Rect r,string text,GUIStyle style=null,string tip=null) {
            if(tip!=null)Tip(r,tip);
            return UnityEngine.GUI.Button(r,KitText.Display(text),style??sButton);
        }
        // Icon-only button. `fallback` is shown when the icon font is unavailable.
        bool IconButton(Rect r,string glyph,string fallback,string tip,bool on=false,Color? tint=null) {
            Tip(r,tip);
            bool hit=UnityEngine.GUI.Button(r,hasIcons?"":KitText.Display(fallback),on?sMiniOn:sMini);
            Glyph(r,glyph,tint??(on?Color.white:(Color)kText));
            return hit;
        }
        bool IconTextButton(Rect r,string glyph,string text,string tip,GUIStyle style=null,Color? tint=null) {
            if(tip!=null)Tip(r,tip);
            style=style??sButton;
            float iw=hasIcons?S(16):0;
            bool hit=UnityEngine.GUI.Button(r,"",style);
            if(Painting) {
                text=KitText.Display(text);
                float tw=style.CalcSize(new GUIContent(text)).x-style.padding.horizontal;
                float total=iw+(iw>0?S(3):0)+tw,x=Mathf.Round(r.center.x-total*0.5f);
                if(iw>0)Glyph(new Rect(x,r.y,iw,r.height),glyph,tint??(Color)style.normal.textColor);
                var plain=style==sPrimary||style==sDanger?sBold:sLabel;
                Text(new Rect(x+iw+(iw>0?S(1):0),r.y,tw+S(6),r.height),text,plain,style.normal.textColor);
            }
            return hit;
        }
        float TextWidth(string text,GUIStyle style)=>style.CalcSize(new GUIContent(KitText.Display(text))).x;

        // ── tooltip ──
        string tipText,tipShown;
        Vector2 tipAt;
        float tipSince;
        void Tip(Rect r,string text) {
            if(string.IsNullOrEmpty(text)||!Painting||!Over(r))return;
            tipText=KitText.Display(text);tipAt=GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
        }
        void DrawTip() {
            if(Event.current.type!=EventType.Repaint)return;
            if(tipText!=tipShown){tipShown=tipText;tipSince=Time.realtimeSinceStartup;}
            string text=tipText;tipText=null;
            if(text==null||Time.realtimeSinceStartup-tipSince<0.35f||dragAsset!=null)return;
            float w=Mathf.Min(S(360),sTip.CalcSize(new GUIContent(text)).x+2),h=sTip.CalcHeight(new GUIContent(text),w);
            float x=Mathf.Min(tipAt.x+S(14),Screen.width-w-4),y=tipAt.y+S(18);
            if(y+h>Screen.height-4)y=tipAt.y-h-S(6);
            var r=new Rect(Mathf.Round(x),Mathf.Round(y),w,h);
            UnityEngine.GUI.Label(r,text,sTip);
        }

        // ── splitter ──
        float splitFrom,splitAt;
        readonly List<Rect> splitGlow=new List<Rect>();
        float Splitter(Rect r,float value,float min,float max,bool horizontal,float sign) {
            int id=GUIUtility.GetControlID(FocusType.Passive);var e=Event.current;
            float at=horizontal?e.mousePosition.x:e.mousePosition.y;
            switch(e.GetTypeForControl(id)) {
                case EventType.MouseDown:
                    if(e.button==0&&Over(r)){GUIUtility.hotControl=id;splitFrom=value;splitAt=at;e.Use();}break;
                case EventType.MouseDrag:
                    if(GUIUtility.hotControl==id){value=Mathf.Clamp(splitFrom+(at-splitAt)*sign/ui,min,max);e.Use();}break;
                case EventType.MouseUp:
                    if(GUIUtility.hotControl==id){GUIUtility.hotControl=0;e.Use();layoutDirty=true;}break;
                case EventType.Repaint:
                    if(GUIUtility.hotControl==id||Over(r))splitGlow.Add(r);break;
            }
            return value;
        }

        // ── text fields ──
        // A plain text field. It gets a control name so the editor knows when it has the keyboard (FieldDrawn).
        string TextBox(Rect r,string value,int limit) {
            string name="lab.text."+GUIUtility.GetControlID(FocusType.Passive);
            UnityEngine.GUI.SetNextControlName(name);
            string next=UnityEngine.GUI.TextField(r,value??"",limit,sField);
            FieldDrawn(name);
            return next;
        }
        string SearchField(Rect r,string value,string hint,string name) {
            float pad=hasIcons?S(18):S(5);
            var style=new GUIStyle(sField){padding=new RectOffset((int)pad,(int)S(16),sField.padding.top,sField.padding.bottom),fixedHeight=r.height};
            UnityEngine.GUI.SetNextControlName(name);
            string next=UnityEngine.GUI.TextField(r,value??"",80,style);
            FieldDrawn(name);
            Glyph(new Rect(r.x+S(2),r.y,S(16),r.height),IcSearch,kDim);
            if(string.IsNullOrEmpty(next)) {
                if(UnityEngine.GUI.GetNameOfFocusedControl()!=name||string.IsNullOrEmpty(Input.compositionString))
                    Text(new Rect(r.x+pad,r.y,r.width-pad-S(4),r.height),hint,sDim);
            } else {
                var x=new Rect(r.xMax-S(17),r.y+S(2),S(15),r.height-S(4));
                Glyph(x,IcClose,Over(x)?(Color)kBright:(Color)kDim);
                if(!hasIcons)Text(x,"×",sCenter);
                if(Pressed(x)){next="";GUIUtility.keyboardControl=0;}
            }
            return next;
        }

        // ── virtual list ──
        Vector2 VirtualList(Rect area,Vector2 scroll,int count,float rowHeight,Action<int,Rect> row) {
            float bar=count*rowHeight>area.height?skin.verticalScrollbar.fixedWidth:0;
            var view=new Rect(0,0,area.width-bar,Mathf.Max(count*rowHeight,1));
            scroll=UnityEngine.GUI.BeginScrollView(area,scroll,view,false,false);
            int first=Mathf.Max(0,Mathf.FloorToInt(scroll.y/rowHeight)),last=Mathf.Min(count-1,Mathf.CeilToInt((scroll.y+area.height)/rowHeight));
            for(int i=first;i<=last;i++)row(i,new Rect(0,i*rowHeight,view.width,rowHeight));
            UnityEngine.GUI.EndScrollView();
            return scroll;
        }
    }
}
