using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        AudioSource renderAudio;
        Effect renderEffect;
        float renderAudioUntil;
        const string MediaPage = "render.media";

        void RegisterRenderMedia()
        {
            Page(RenderGroup, MediaPage, "효과와 소리", "선택한 칸에 시각 효과를 표시하거나 효과음과 음악의 한 구간을 듣습니다.", DrawRenderMedia);
            Catalog("render.effects", RenderEffectChoices);
            Catalog("render.sounds", RenderSoundChoices);
            Cmd(MediaPage, "render.effect", "효과 미리보기", "선택한 칸에 효과 프리팹의 복제본을 재생합니다.", false, a => {
                string id = a[0].Trim();
                float scale = RenderNumber(a[1], 0.1f, 4, "크기");
                var point = TargetPoint;
                if (point == null || !point.IsValid) throw new ArgumentException("유효한 지도 칸을 선택하세요.");
                var manager = EffectManager.Instance;
                if (!manager || manager.effects == null) throw new InvalidOperationException("효과 관리자가 준비되지 않았습니다.");
                Effect prefab = null;
                if (manager.effects.map != null) manager.effects.map.TryGetValue(id, out prefab);
                if (!prefab) prefab = manager.effects.list.FirstOrDefault(item => item && string.Equals(item.name, id, StringComparison.OrdinalIgnoreCase));
                if (!prefab) prefab = Resources.Load<Effect>("Media/Effect/General/" + id);
                if (!prefab || prefab.GetType() != typeof(Effect)) throw new ArgumentException("독립 재생할 수 있는 효과를 선택하세요. " + id);
                StopRenderEffect();
                renderZone = EClass._zone;
                renderEffect = Instantiate(prefab);
                try
                {
                    renderEffect.pool = false;
                    renderEffect.SetScale(scale);
                    renderEffect.Play(point.Position());
                }
                catch { StopRenderEffect(); throw; }
                return "효과 재생 · " + id + " (" + point.x + ", " + point.z + ")";
            }, new Arg("효과", "heal", "", "render.effects"), new Arg("크기 배율", "1", "0.1~4"));
            Cmd(MediaPage, "render.sound", "소리 미리듣기", "전용 오디오 소스로 재생합니다. 변형 번호 0은 기본 클립을 선택합니다.", false, PlayRenderSound,
                new Arg("소리", "ui/click_short", "", "render.sounds"), new Arg("음량 배율", "0.7", "0~1"),
                new Arg("재생 길이 (초)", "4", "0.1~30"), new Arg("변형 번호", "0", "0은 기본, 1부터 변형"));
            Cmd(MediaPage, "render.media.stop", "효과와 소리 중지", "이 도구에서 재생한 시각 효과와 소리를 멈춥니다.", false, a => {
                StopRenderMedia(); return "시청각 미리보기 중지";
            });
        }

        static IEnumerable<Choice> RenderEffectChoices()
        {
            var ids = new SortedSet<string>(RenderEffectPaths, StringComparer.OrdinalIgnoreCase);
            var manager = EffectManager.Instance;
            if (manager && manager.effects != null)
            {
                if (manager.effects.map != null)
                    foreach (var item in manager.effects.map)
                        if (item.Value && item.Value.GetType() == typeof(Effect)) ids.Add(item.Key);
                foreach (var item in manager.effects.list)
                    if (item && item.GetType() == typeof(Effect) && !ids.Any(k => string.Equals(RenderLeaf(k), item.name, StringComparison.OrdinalIgnoreCase))) ids.Add(item.name);
            }
            return ids.Select(id => new Choice(id, RenderLeaf(id), id.StartsWith("element/") ? "원소 효과" : id.StartsWith("firework/") ? "불꽃놀이" : "시각 효과"));
        }

        static string RenderLeaf(string path) { return path.Substring(path.LastIndexOf('/') + 1); }

        static IEnumerable<Choice> RenderSoundChoices()
        {
            var ids = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in RenderSoundPaths)
            {
                string group;
                switch (id.Split('/')[0])
                {
                    case "bgm": group = "배경 음악"; break;
                    case "ui": group = "인터페이스"; break;
                    case "footstep": group = "발걸음"; break;
                    case "impact": group = "타격"; break;
                    case "drop": group = "낙하"; break;
                    case "material": group = "재질"; break;
                    case "ambience": group = "환경음"; break;
                    case "jingle": group = "짧은 음악"; break;
                    case "animal": group = "동물"; break;
                    default: group = "효과음"; break;
                }
                ids[id] = group;
            }
            if (SoundManager.current)
                foreach (var p in SoundManager.current.dictData)
                    if (p.Value && !ids.ContainsKey(p.Key)) ids[p.Key] = "게임에 로드된 소리";
            foreach (var id in MOD.sounds.Keys) ids[id] = "설치한 모드";
            return ids.Select(p => new Choice(p.Key, RenderLeaf(p.Key), p.Value));
        }

        string PlayRenderSound(string[] args)
        {
            string id = args[0].Trim();
            float volume = RenderNumber(args[1], 0, 1, "음량"), seconds = RenderNumber(args[2], 0.1f, 30, "재생 길이");
            int variant;
            if (!int.TryParse(args[3], out variant) || variant < 0) throw new ArgumentException("변형 번호는 0 이상의 정수입니다.");
            SoundData data = null;
            var manager = SoundManager.current;
            if (manager && MOD.sounds.ContainsKey(id)) data = manager.GetData(id);
            if (!data && manager) manager.dictData.TryGetValue(id, out data);
            if (!data) data = Resources.Load<SoundData>("Media/Sound/" + id);
            if (!data && manager) data = manager.GetData(id);
            if (!data) throw new ArgumentException("소리를 찾을 수 없습니다. " + id);
            int count = data.variations == null ? 0 : data.variations.Length;
            if (variant > count) throw new ArgumentException("이 소리의 변형 개수는 " + count + "개입니다.");
            var clip = data.clip;
            float pitch = data.pitch, gain = data.volume;
            if (variant == 0 && !clip && count > 0) variant = Array.FindIndex(data.variations, v => v != null && v.clip) + 1;
            if (variant > 0)
            {
                var variation = data.variations[variant - 1];
                clip = variation != null ? variation.clip : null;
                if (clip) { pitch = variation.pitch; gain = variation.volume; }
            }
            if (!clip) throw new ArgumentException("선택한 소리에 재생할 클립이 없습니다.");
            StopRenderAudio();
            renderZone = EClass._zone;
            var obj = new GameObject("ElinDevTools.AudioPreview") { hideFlags = HideFlags.HideAndDontSave };
            obj.transform.SetParent(transform, false);
            renderAudio = obj.AddComponent<AudioSource>();
            try
            {
                renderAudio.playOnAwake = false; renderAudio.loop = false; renderAudio.spatialBlend = 0;
                renderAudio.outputAudioMixerGroup = data.output ? data.output : (manager ? manager.defaultOutput : null);
                renderAudio.clip = clip; renderAudio.pitch = pitch; renderAudio.volume = Mathf.Clamp01(volume * gain);
                renderAudio.time = Mathf.Clamp(data.startAt, 0, Mathf.Max(0, clip.length - 0.01f));
                renderAudioUntil = Time.realtimeSinceStartup + seconds;
                renderAudio.Play();
            }
            catch { StopRenderAudio(); throw; }
            return string.Format(KitText.Display("미리듣기 · {0} ({1:0.0}초, 변형 {2}/{3})"), clip.name, clip.length, variant, count);
        }

        void DrawRenderMedia()
        {
            if (WorldReady && TargetPoint != null) GUILayout.Label(KitText.Display("효과 위치  (" + TargetPoint.x + ", " + TargetPoint.z + ")"));
            GUILayout.Label(KitText.Display(renderAudio && renderAudio.clip ? "재생 중  " + renderAudio.clip.name + "  " + renderAudio.time.ToString("0.0") + "초" : "소리 재생 대기"));
        }

        void TickRenderMedia()
        {
            if (renderAudio && Time.realtimeSinceStartup >= renderAudioUntil) StopRenderAudio();
        }
        void StopRenderAudio()
        {
            if (renderAudio) { renderAudio.Stop(); Destroy(renderAudio.gameObject); }
            renderAudio = null;
        }
        void StopRenderEffect()
        {
            if (renderEffect)
            {
                if (EffectManager.Instance && EffectManager.Instance.list.Contains(renderEffect)) renderEffect.Kill();
                else Destroy(renderEffect.gameObject);
            }
            renderEffect = null;
        }
        void StopRenderMedia() { StopRenderAudio(); StopRenderEffect(); }
    }
}
