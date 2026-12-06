using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HamElinKit {
    internal sealed class KitLanguage {
        internal readonly string Code, NativeName;
        KitLanguage(string code,string nativeName){Code=code;NativeName=nativeName;}
        internal static readonly KitLanguage[] All={
            new KitLanguage("EN","English"),new KitLanguage("JP","日本語"),
            new KitLanguage("CN","简体中文"),new KitLanguage("ZHTW","繁體中文"),
            new KitLanguage("KR","한국어"),new KitLanguage("DE","Deutsch"),
            new KitLanguage("ES","Español"),new KitLanguage("FR","Français"),
            new KitLanguage("PTBR","Português (Brasil)"),new KitLanguage("RU","Русский"),
            new KitLanguage("TR","Türkçe"),new KitLanguage("VN","Tiếng Việt")
        };
        internal static KitLanguage Find(string code)=>Array.Find(All,l=>l.Code==code);
        // The language for a language code of the game, or English when the kit has no catalog for it.
        internal static KitLanguage Resolve(string gameCode)=>Find(HamShared.HamText.Code(gameCode))??All[0];
    }
    public sealed partial class Lab {
        const string FollowLanguage="게임 언어 따르기";
        readonly Dictionary<string,Texture2D> flagTextures=new Dictionary<string,Texture2D>();
        GUIStyle languageNameStyle;
        Rect languageButtonRect;
        string observedGameLanguage,observedLanguageOverride;
        KitLanguage displayedLanguage;

        void UpdateDisplayLanguage() {
            string gameCode=Lang.langCode;
            bool gameChanged=observedGameLanguage!=gameCode;
            if(!gameChanged && displayedLanguage!=null && prefs.LanguageOverride==observedLanguageOverride)return;
            var manual=KitLanguage.Find(prefs.LanguageOverride);
            displayedLanguage=manual??KitLanguage.Resolve(gameCode);
            observedGameLanguage=gameCode;
            observedLanguageOverride=prefs.LanguageOverride;
            if(KitText.SelectLanguage(displayedLanguage.Code) || gameChanged)RefreshLanguage();
        }
        void ChooseLanguage(int index) {
            prefs.LanguageOverride=index==0?null:KitLanguage.All[index-1].Code;
            ClosePopup();
            SavePreferences();
            // The next Update refreshes asset names and schedules a new skin outside OnGUI.
        }
        void BuildLanguageStyle() {
            languageNameStyle=new GUIStyle(sLabel);
            var font=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Malgun Gothic","Microsoft YaHei","Microsoft JhengHei","Yu Gothic","Noto Sans","Noto Sans CJK KR","Noto Sans CJK SC","Noto Sans CJK TC","Noto Sans CJK JP","Arial Unicode MS"},F);
            if(font){languageNameStyle.font=font;owned.Add(font);}
        }
        void DrawFlag(KitLanguage language,Rect slot) {
            if(!Painting)return;
            if(!flagTextures.TryGetValue(language.Code,out var texture)) {
                using(var stream=typeof(Lab).Assembly.GetManifestResourceStream(HamShared.HamBuild.ResourcePrefix+".Flag."+language.Code+".png"))
                using(var bytes=new MemoryStream()) {
                    stream.CopyTo(bytes);
                    texture=new Texture2D(2,2,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                    ImageConversion.LoadImage(texture,bytes.ToArray(),true);
                    owned.Add(texture);flagTextures.Add(language.Code,texture);
                }
            }
            var flag=new Rect(slot.x,Mathf.Round(slot.center.y-S(12)*.5f),S(16),S(12));
            Image(flag,texture,Color.white);
        }
        void DrawLanguageButton(ref float right,float y,float height) {
            var language=displayedLanguage??KitLanguage.Resolve(KitText.Code);
            float nameWidth=languageNameStyle.CalcSize(new GUIContent(language.NativeName)).x;
            float width=Mathf.Clamp(nameWidth+S(42),S(66),Screen.width<S(800)?S(95):S(155));
            var r=new Rect(right-width,y,width,height);
            languageButtonRect=r;right=r.x-S(3);
            bool open=UnityEngine.GUI.Button(r,GUIContent.none,sMini);
            Tip(r,"표시 언어");
            DrawFlag(language,new Rect(r.x+S(6),y,S(16),height));
            DrawName(new Rect(r.x+S(26),y,width-S(40),height),language.NativeName,languageNameStyle);
            Tri(new Rect(r.xMax-S(15),y,S(12),height),true,kText);
            if(open)OpenLanguageMenu(r);
        }
        void OpenLanguageMenu(Rect anchor) {
            var languages=KitLanguage.All;
            int selected=Array.FindIndex(languages,l=>l.Code==prefs.LanguageOverride)+1;
            float width=TextWidth(FollowLanguage,sLabel);
            foreach(var language in languages)
                width=Mathf.Max(width,languageNameStyle.CalcSize(new GUIContent(language.NativeName)).x);
            width+=S(65);
            var edge=new Rect(anchor.xMax-width,anchor.y,width,anchor.height);
            var rect=PlacePopup(edge,width,Mathf.Min(RH*(languages.Length+1)+S(6),Screen.height-anchor.yMax-S(6)));
            popup=new PopupState{Languages=true,Rect=rect,Opened=Time.frameCount,Cursor=selected,Focus=false};
            popup.Scroll.y=Mathf.Max(0,(selected+1)*RH-rect.height+S(6));
            GUIUtility.keyboardControl=0;
        }
        void DrawLanguageMenu(PopupState p) {
            int count=KitLanguage.All.Length+1;
            var area=new Rect(S(3),S(3),p.Rect.width-S(6),p.Rect.height-S(6));
            var e=Event.current;
            if(e.type==EventType.KeyDown) {
                if(e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter){e.Use();ChooseLanguage(p.Cursor);return;}
                int step=e.keyCode==KeyCode.DownArrow?1:e.keyCode==KeyCode.UpArrow?-1:0;
                if(step!=0){
                    p.Cursor=Mathf.Clamp(p.Cursor+step,0,count-1);
                    p.Scroll.y=Mathf.Clamp(p.Scroll.y,(p.Cursor+1)*RH-area.height,p.Cursor*RH);
                    e.Use();
                }
            }
            p.Scroll=VirtualList(area,p.Scroll,count,RH,(index,row)=>{
                var language=index==0?KitLanguage.Resolve(observedGameLanguage):KitLanguage.All[index-1];
                string name=index==0?KitText.Display(FollowLanguage):language.NativeName;
                bool selected=index==0?KitLanguage.Find(prefs.LanguageOverride)==null:language.Code==prefs.LanguageOverride;
                if(row.Contains(e.mousePosition))Fill(row,kSel);
                else if(index==p.Cursor)Fill(row,kHover);
                DrawFlag(language,new Rect(row.x+S(4),row.y,S(16),row.height));
                DrawName(new Rect(row.x+S(25),row.y,row.width-S(47),row.height),name,index==0?sLabel:languageNameStyle);
                if(selected)Image(new Rect(row.xMax-S(18),Mathf.Round(row.center.y-S(6)),S(12),S(12)),checkOn,Color.white);
                if(UnityEngine.GUI.Button(row,GUIContent.none,GUIStyle.none))ChooseLanguage(index);
            });
        }
    }
}
