using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HamElinKit {
    // Translation is applied at presentation time. Commands, argument inference, saved
    // scenarios and IDs continue to use their original values in every language.
    internal static class KitText {
        static Dictionary<string,string> messages;
        static readonly Dictionary<string,string> composed=new Dictionary<string,string>(StringComparer.Ordinal);
        static Dictionary<char,string[]> fragments;
        internal static string Code { get; private set; }

        internal static bool SelectLanguage(string gameCode) {
            string code=KitLanguage.Resolve(gameCode).Code;
            if(code==Code)return false;
            messages=null;fragments=null;composed.Clear();
            if(code!="KR") {
                messages=HamShared.HamText.Read(code)??HamShared.HamText.Read("EN");
                fragments=messages.Keys.Where(k=>k.Length>0).GroupBy(k=>k[0])
                    .ToDictionary(g=>g.Key,g=>g.OrderByDescending(k=>k.Length).ToArray());
            }
            Code=code;
            return true;
        }

        static bool Hangul(char c)=>c>='가' && c<='힣';
        internal static string Display(string text) {
            if(messages==null || string.IsNullOrEmpty(text))return text;
            if(messages.TryGetValue(text,out var exact))return exact;
            bool hasKorean=false;
            foreach(char c in text)if(Hangul(c)){hasKorean=true;break;}
            if(!hasKorean)return text;
            if(composed.TryGetValue(text,out var cached))return cached;
            // Combined labels and legacy result strings contain names, numbers and IDs.
            // Match whole Korean fragments, leaving unknown words and separators intact.
            StringBuilder result=null;
            int copyFrom=0;
            for(int i=0;i<text.Length;i++) {
                if(!fragments.TryGetValue(text[i],out var options))continue;
                if(i>0 && Hangul(text[i-1]) && Hangul(text[i]))continue;
                foreach(var key in options) {
                    int end=i+key.Length;
                    if(end>text.Length || end<text.Length && Hangul(key[key.Length-1]) && Hangul(text[end]))continue;
                    if(string.CompareOrdinal(text,i,key,0,key.Length)!=0)continue;
                    if(result==null)result=new StringBuilder(text.Length+32);
                    result.Append(text,copyFrom,i-copyFrom).Append(messages[key]);
                    i=end-1;copyFrom=end;break;
                }
            }
            var display=result==null?text:result.Append(text,copyFrom,text.Length-copyFrom).ToString();
            if(composed.Count>=4096)composed.Clear();
            return composed[text]=display;
        }
    }
}
