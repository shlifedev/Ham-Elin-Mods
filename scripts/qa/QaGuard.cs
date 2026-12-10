using System;
using System.IO;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// What every QA plugin needs to keep a test run off the player's real saves, in one place so a fix
// reaches Fixture.cs and UiFixture.cs alike. Add-QaFixture (QaCommon.ps1) compiles this file into
// each plugin DLL, so each plugin has its own copy of the class.
static class QaGuard {
    static string root;
    // Sends the game's data, save and cloud save paths into the run folder and keeps the run away from
    // Steam achievements. Throws before any patch unless runRoot is a folder New-QaPlayer marked.
    // Returns the Harmony instance for the patches a plugin adds itself.
    internal static Harmony Install(string runRoot,string harmonyId) {
        if(!Path.IsPathRooted(runRoot)||!File.Exists(Path.Combine(runRoot,"qa.marker")))throw new Exception("Missing isolated fixture");
        // Every target is found first: a name the game dropped stops the run before a partial redirect.
        var paths=Array.ConvertAll(new[]{"RootData","RootSave","RootSaveCloud"},n=>Need(AccessTools.PropertyGetter(typeof(CorePath),n),"CorePath."+n));
        var steam=Array.ConvertAll(new[]{"GetAchievement","ResetAchievement","ResetAllAchievement"},n=>Need(AccessTools.Method(typeof(Steam),n),"Steam."+n));
        root=runRoot;
        var h=new Harmony(harmonyId);
        foreach(var getter in paths)h.Patch(getter,prefix:new HarmonyMethod(typeof(QaGuard),nameof(Redirect)));
        foreach(var method in steam)h.Patch(method,prefix:new HarmonyMethod(typeof(QaGuard),nameof(Skip)));
        return h;
    }
    static MethodInfo Need(MethodInfo target,string name)=>target??throw new Exception("Missing "+name+": the isolated fixture cannot be guarded");
    static bool Skip()=>false;
    static bool Redirect(MethodBase __originalMethod,ref string __result) {
        string sub=__originalMethod.Name=="get_RootData"?"":__originalMethod.Name=="get_RootSave"?"Save":"Cloud Save";
        __result=Path.Combine(root,sub).TrimEnd('/','\\')+"/";return false;
    }
    // The Modding Kit warns when the copied save lists a mod the test player does not run (for
    // example a save made under an older package id). Answer it the way a player continues playing.
    internal static bool DismissMissingModWarning() {
        var dialog=EClass.ui!=null?EClass.ui.GetLayer<Dialog>():null;
        if(!dialog || !dialog.textDetail)return false;
        string probe="es_warn_missing_mods".lang("\u0001");int cut=probe.IndexOf('\u0001');
        string head=(cut>0?probe.Substring(0,cut):"").Trim();
        if(head.Length<4 || !dialog.textDetail.text.Contains(head))return false;
        dialog.Close();return true;
    }
    // Writes the finished frame to name.png in the run folder. Two frames pass first, so a screen opened
    // by the same step is laid out. saved runs after the file is written, done whether or not it was.
    internal static IEnumerator Capture(string name,Action saved,Action done=null) {
        yield return null;yield return null;yield return new WaitForEndOfFrame();
        var prior=RenderTexture.active;
        var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        try {
            RenderTexture.active=null;texture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);texture.Apply();
            File.WriteAllBytes(Path.Combine(root,name+".png"),texture.EncodeToPNG());saved?.Invoke();
        } finally { RenderTexture.active=prior;UnityEngine.Object.Destroy(texture);done?.Invoke(); }
    }
}
