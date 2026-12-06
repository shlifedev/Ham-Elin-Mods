using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Picture for a data row or a live object: a game sprite, a colour swatch or a font glyph.
    struct Thumb {
        public Sprite Sprite;
        public Color Tint;
        public string Glyph;
        public bool Swatch;
        public bool Any=>Sprite||Glyph!=null||Swatch;
    }
    public sealed partial class Lab {
        const string ElementIcons="Media/Graphics/Icon/Element/icon_elements";
        readonly Dictionary<string,Thumb> thumbCache=new Dictionary<string,Thumb>();
        readonly Dictionary<string,float> thumbStamp=new Dictionary<string,float>();

        // The game stores a material tint as 6 bits per channel around a 0.5 neutral.
        static Color TintOf(int packed) {
            if(packed==0||packed==104025)return Color.white;
            return new Color(Mathf.Min(1f,packed%262144/4096*0.04f),Mathf.Min(1f,packed%4096/64*0.04f),Mathf.Min(1f,packed%64*0.04f),1f);
        }
        static Thumb RowThumb(RenderRow row,SourceMaterial.Row material=null) {
            if(row==null)return default(Thumb);
            try {
                var sprite=row.GetSprite();
                if(!sprite||!sprite.texture)return default(Thumb);
                return new Thumb{Sprite=sprite,Tint=TintOf(row.GetColorInt(material??row.DefaultMaterial))};
            } catch(Exception) { return default(Thumb); }
        }
        static Thumb Icon(string glyph,Color? tint=null)=>new Thumb{Glyph=glyph,Tint=tint??(Color)kText};
        static Thumb SheetThumb(string id,string fallback) {
            Sprite s=null;
            try { if(!string.IsNullOrEmpty(id))s=SpriteSheet.Get(ElementIcons,id); } catch(Exception) { }
            return s?new Thumb{Sprite=s,Tint=Color.white}:Icon(fallback);
        }
        static Thumb ElementThumb(SourceElement.Row row) {
            if(row==null)return default(Thumb);
            if(CtIsAct(row)) {
                try {
                    var sprite=row.GetSprite();
                    if(sprite) {
                        Color tint=Color.white;
                        if(!string.IsNullOrEmpty(row.aliasRef)&&EClass.setting.elements.ContainsKey(row.aliasRef))tint=EClass.setting.elements[row.aliasRef].colorSprite;
                        tint.a=1;return new Thumb{Sprite=sprite,Tint=tint};
                    }
                } catch(Exception) { }
                return Icon(IcBolt);
            }
            Sprite s=null;
            try {
                s=SpriteSheet.Get(ElementIcons,"ele_"+row.alias)??(string.IsNullOrEmpty(row.aliasParent)?null:SpriteSheet.Get(ElementIcons,"ele_"+row.aliasParent))
                    ??SpriteSheet.Get(ElementIcons,"cat_"+row.category);
            } catch(Exception) { }
            if(s)return new Thumb{Sprite=s,Tint=Color.white};
            return Icon(row.category=="feat"?IcStarOn:row.category=="skill"?IcWrench:row.category=="attribute"?IcPulse:IcTag);
        }
        struct CardPic { public Card Card; public Thumb Thumb; public float At; }
        readonly Dictionary<int,CardPic> cardThumbs=new Dictionary<int,CardPic>();
        // Tables ask for this per row on every GUI event. For a character with a picture of its own
        // (sprite_override) Card.GetSprite reads the file's date and builds a new Sprite on each call,
        // so the picture is kept for a moment, as ThumbFor does for live sources.
        Thumb CardThumb(Card c) {
            if(c==null||c.isDestroyed)return default(Thumb);
            float now=Time.realtimeSinceStartup;
            if(cardThumbs.TryGetValue(c.uid,out var hit)&&hit.Card==c&&now-hit.At<0.75f)return hit.Thumb;
            if(cardThumbs.Count>4000)cardThumbs.Clear();
            var t=Icon(c.isChara?IcPerson:IcBox);
            try {
                var sprite=c.GetSprite();
                if(sprite&&sprite.texture)t=new Thumb{Sprite=sprite,Tint=c.isChara?Color.white:TintOf(c.colorInt)};
            } catch(Exception) { }
            cardThumbs[c.uid]=new CardPic{Card=c,Thumb=t,At=now};
            return t;
        }
        Card LiveCard(string key) {
            if(!WorldReady||string.IsNullOrEmpty(key))return null;
            if(key=="pc")return EClass.pc;
            if(key=="target")return TargetCard;
            if(!int.TryParse(key,out int uid))return null;
            foreach(var c in CtActors())if(c.uid==uid)return c;
            foreach(var t in CtItems())if(t.uid==uid)return t;
            return null;
        }
        static string WeatherGlyph(string id) {
            id=(id??"").ToLowerInvariant();
            return id.Contains("snow")||id.Contains("blizzard")?"":id.Contains("rain")||id.Contains("storm")||id.Contains("cloud")||id.Contains("ether")?IcCloud:IcSun;
        }
        Thumb BuildThumb(string source,string id) {
            if(string.IsNullOrEmpty(id)||!EClass.core||!EClass.core.sources||!EClass.sources.initialized)return default(Thumb);
            var src=EClass.sources;
            switch(source) {
                case "ct.things": case "thing": return src.things.map.TryGetValue(id,out var thing)?RowThumb(thing):default(Thumb);
                case "ct.charas": case "chara": return src.charas.map.TryGetValue(id,out var chara)?RowThumb(chara):default(Thumb);
                case "ct.materials": return src.materials.alias.TryGetValue(id,out var mat)?new Thumb{Swatch=true,Tint=mat.matColor}:default(Thumb);
                case "world.materials": return int.TryParse(id,out int mid)&&src.materials.map.TryGetValue(mid,out var mat2)?new Thumb{Swatch=true,Tint=mat2.matColor}:default(Thumb);
                case "world.floors": case "floor": return int.TryParse(id,out int f)&&src.floors.map.TryGetValue(f,out var floor)?RowThumb(floor):default(Thumb);
                case "world.blocks": case "block": return int.TryParse(id,out int b)&&src.blocks.map.TryGetValue(b,out var block)?RowThumb(block):default(Thumb);
                case "world.objs": case "obj": return int.TryParse(id,out int o)&&src.objs.map.TryGetValue(o,out var obj)?RowThumb(obj):default(Thumb);
                case "ct.elements": case "ct.feats": case "ct.acts": case "ct.spells": case "ct.resists": case "ct.skills": case "element":
                    return src.elements.alias.TryGetValue(id,out var element)?ElementThumb(element):default(Thumb);
                case "ct.stats": case "stat":
                    return src.stats.alias.TryGetValue(id,out var stat)?SheetThumb(string.IsNullOrEmpty(stat.element)?stat.alias:stat.element,IcPulse):default(Thumb);
                case "ct.recipes": {
                    var recipe=RecipeManager.Get(id);
                    return recipe!=null?RowThumb(recipe.row):Icon(IcWrench);
                }
                case "ct.races": return Icon(IcPeople);
                case "ct.jobs": return Icon(IcTag);
                case "ct.bless": return Icon(id=="1"?IcSun:id=="0"?IcTarget:IcMoon,id=="1"?(Color)kWarn:id=="0"?(Color)kText:(Color)kBad);
                case "ct.hostility": return Icon(id=="1"?IcSkull:id=="8"?IcHeart:IcPerson,id=="1"?(Color)kBad:id=="3"?(Color)kText:(Color)kGood);
                case "ct.items": case "ct.actors": case "ct.castTargets": case "ct.owners": case "ct.dest": case "ct.stations": case "world.merchants":
                    if(id=="ground"||id=="point")return Icon(IcTarget,kAccent);
                    if(id=="target"&&TargetCard==null)return Icon(IcCursor,kAccent);
                    var live=LiveCard(id);
                    return live!=null?CardThumb(live):Icon(IcCursor,kDim);
                case "world.zones": case "world.siteTypes": return Icon(IcMap);
                case "world.weatherTypes": return Icon(WeatherGlyph(id),kWarn);
                case "world.factions": return Icon(IcFlag);
                case "world.religions": return Icon(IcSun);
                case "world.questRows": case "world.activeQuests": case "world.offeredQuests": return Icon(IcBook);
                case "world.policies": case "world.plans": return Icon(IcDoc);
                case "world.resources": return Icon(IcBag);
                case "world.access": return Icon(id=="Public"?IcUnlock:IcLock);
                case "render.effects": case "effect": return Icon(IcBolt,kWarn);
                case "render.sounds": case "sound": return Icon(IcSound);
                case "render.profiles": case "render.lights": return Icon(IcSun);
                case "activity.games": return Icon(IcGamepad);
                case "cheat.rules": case "cheat.logs": { var rule=RuleByField(id); return Icon(rule!=null?rule.Icon:IcSliders,kWarn); }
                case "cheat.presets": { var preset=cheatPresets.FirstOrDefault(x=>x.Id==id); return Icon(preset!=null?preset.Icon:IcBolt,kWarn); }
            }
            return default(Thumb);
        }
        static bool LiveSource(string source) {
            switch(source){case "ct.items": case "ct.actors": case "ct.castTargets": case "ct.owners": case "ct.dest": case "ct.stations": case "world.merchants": return true;}
            return false;
        }
        Thumb ThumbFor(string source,string id) {
            if(source==null||id==null)return default(Thumb);
            string key=source+"|"+id;
            bool live=LiveSource(source);
            if(thumbCache.TryGetValue(key,out var t)&&(!live||(thumbStamp.TryGetValue(key,out float at)&&Time.realtimeSinceStartup-at<0.75f)))return t;
            if(thumbCache.Count>20000){thumbCache.Clear();thumbStamp.Clear();}
            t=BuildThumb(source,id);
            // A sprite the game has not built yet returns empty; try again on a later frame.
            if(!t.Any&&!live&&(!EClass.core||!EClass.core.sources||!EClass.sources.initialized))return t;
            thumbCache[key]=t;if(live)thumbStamp[key]=Time.realtimeSinceStartup;
            return t;
        }
        static Rect SpriteUv(Sprite s,out float w,out float h) {
            Rect px;
            try { px=s.textureRect; } catch(Exception) { px=s.rect; }
            if(px.width<=0||px.height<=0)px=s.rect;
            w=px.width;h=px.height;var tex=s.texture;
            return new Rect(px.x/tex.width,px.y/tex.height,px.width/tex.width,px.height/tex.height);
        }
        void DrawThumb(Rect r,Thumb t,float alpha=1f) {
            if(!Painting)return;
            if(t.Sprite) {
                if(!t.Sprite.texture)return;
                var uv=SpriteUv(t.Sprite,out float w,out float h);
                float scale=Mathf.Min(r.width/w,r.height/h);
                // Keep pixel art crisp: snap to half steps once there is room for them.
                if(scale>=1f)scale=Mathf.Floor(scale*2f)*0.5f;
                var target=new Rect(Mathf.Round(r.center.x-w*scale*0.5f),Mathf.Round(r.center.y-h*scale*0.5f),Mathf.Round(w*scale),Mathf.Round(h*scale));
                var old=UnityEngine.GUI.color;var c=t.Tint;c.a=alpha;UnityEngine.GUI.color=c;
                UnityEngine.GUI.DrawTextureWithTexCoords(target,t.Sprite.texture,uv);
                UnityEngine.GUI.color=old;
            } else if(t.Swatch) {
                float n=Mathf.Min(r.width,r.height)-S(4);
                var box=new Rect(Mathf.Round(r.center.x-n*0.5f),Mathf.Round(r.center.y-n*0.5f),n,n);
                Fill(box,new Color(0,0,0,alpha));var c=t.Tint;c.a=alpha;Fill(new Rect(box.x+1,box.y+1,box.width-2,box.height-2),c);
            } else if(t.Glyph!=null) {
                var c=t.Tint;c.a*=alpha;Glyph(r,t.Glyph,c,r.height>=S(34));
            }
        }
    }
}
