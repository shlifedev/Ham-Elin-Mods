using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit
{
    // Core.LateUpdate submits the tile meshes specifically to Camera.main.
    [DefaultExecutionOrder(31000)]
    public sealed class RenderLabDriver : MonoBehaviour
    {
        internal Lab Owner;
        private void OnEnable() { StartCoroutine(EndRenderFrames()); }
        private IEnumerator EndRenderFrames()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (Owner) Owner.RestoreRenderFrame();
            }
        }
        private void LateUpdate()
        {
            if (Owner) Owner.RenderLateFrame();
        }
        private void OnDisable()
        {
            StopAllCoroutines();
            if (Owner) Owner.RestorePreview();
        }
        private void OnDestroy()
        {
            Owner?.ClearRenderPair();
        }
    }

    public sealed partial class Lab
    {
        const string RenderGroup = "화면과 소리";
        const string ScenePage = "render.scene";
        const string PairPage = "render.compare";
        const string FramePage = "render.frames";
        readonly CultureInfo renderCulture = CultureInfo.InvariantCulture;
        bool renderLive, renderPairPending, renderUseHour;
        bool renderNoVignette, renderNoSharpen;
        float renderHour = 12, renderZoom = 1, renderLight = 1, renderFog = 1;
        float renderBrightness, renderSaturation;
        SceneProfile renderProfile;
        SceneLightProfile renderLightProfile;
        Zone renderZone;
        Material renderMaterial;
        readonly RenderFrame renderFrame = new RenderFrame();

        void RegisterRender()
        {
            gameObject.AddComponent<RenderLabDriver>().Owner = this;
            Page(RenderGroup, ScenePage, "장면 미리보기", "실제 게임 카메라에서 조명과 색감을 확인합니다. 창을 닫으면 원래 화면으로 돌아갑니다.", DrawRenderScene);
            Page(RenderGroup, PairPage, "같은 구도 비교", "한 프레임에서 원본과 미리보기를 연속 촬영합니다. 두 사진에 같은 확대율을 적용합니다.", DrawRenderPair);
            Page("성능", FramePage, "프레임 시간", "최근 240프레임의 실제 경과 시간을 밀리초 단위로 기록합니다.", DrawRenderFrames);
            Catalog("render.profiles", () => new[] { new Choice("current", "현재 지역") }.Concat(
                Resources.LoadAll<SceneProfile>("Scene/Profile").OrderBy(p => p.name).Select(p => new Choice(p.name, p.name.Replace("SceneProfile_", ""), "장면 색상과 조명"))));
            Catalog("render.lights", () => new[] { new Choice("profile", "장면 기본 조명") }.Concat(
                Resources.LoadAll<SceneLightProfile>("Scene/Profile/Light").OrderBy(p => p.name).Select(p => new Choice(p.name, p.name, "시간대별 광량 곡선"))));
            Cmd(ScenePage, "render.look", "프로필 적용", "선택한 장면의 태양, 하늘, 바다, 안개 색과 조명 곡선을 사용합니다.", false, a => {
                var profile = RenderAsset<SceneProfile>(a[0], "current", "Scene/Profile");
                var light = RenderAsset<SceneLightProfile>(a[1], "profile", "Scene/Profile/Light");
                renderProfile = profile; renderLightProfile = light; BeginRenderPreview();
                return "장면 미리보기 적용";
            }, new Arg("장면", "current", "", "render.profiles"), new Arg("조명", "profile", "", "render.lights"));
            Cmd(ScenePage, "render.adjust", "미리보기 수치 적용", "시간, 카메라 확대율, 광량, 안개, 후처리 밝기와 채도를 지정합니다.", false, a => {
                bool follow = a[0].Trim() == "-1";
                float hour = follow ? renderHour : RenderNumber(a[0], 0, 24, "시각");
                float zoom = RenderNumber(a[1], 1, 3, "확대율"), light = RenderNumber(a[2], 0, 3, "광량");
                float fog = RenderNumber(a[3], 0, 3, "안개"), b = RenderNumber(a[4], -1, 1, "밝기"), s = RenderNumber(a[5], -1, 1, "채도");
                renderUseHour = !follow; renderHour = hour; renderZoom = zoom; renderLight = light;
                renderFog = fog; renderBrightness = b; renderSaturation = s; BeginRenderPreview();
                return "화면 수치 적용";
            }, new Arg("시각", "-1", "-1은 현재 시각, 그 외 0~24"), new Arg("확대율", "1", "1~3"), new Arg("광량 배율", "1", "0~3"),
               new Arg("안개 배율", "1", "0~3"), new Arg("후처리 밝기 보정", "0", "-1~1"), new Arg("후처리 채도 보정", "0", "-1~1"));
            Cmd(ScenePage, "render.restore", "원래 화면 복원", "임시 카메라·조명 보정을 해제하고 시청각 미리보기를 멈춥니다.", false, a => {
                RestorePreview(); return "미리보기 종료";
            });
            Cmd(PairPage, "render.capture", "원본과 미리보기 촬영", "현재 카메라에서 실험 도구 창을 제외한 A와 B를 촬영합니다.", false, a => {
                renderZone = EClass._zone; renderPairPending = true; return "다음 렌더 프레임에 촬영";
            });
            Cmd(PairPage, "render.export", "비교 자료 내보내기", "A와 B의 PNG 및 촬영 당시의 설정을 저장합니다.", false, a => ExportRenderPair());
            RegisterRenderMedia();
        }

        static T RenderAsset<T>(string id, string fallback, string folder) where T : UnityEngine.Object
        {
            if (string.Equals(id.Trim(), fallback, StringComparison.OrdinalIgnoreCase)) return null;
            var result = Resources.LoadAll<T>(folder).FirstOrDefault(p => string.Equals(p.name, id.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!result) throw new ArgumentException("프로필을 찾을 수 없습니다. " + id);
            return result;
        }

        static float RenderNumber(string text, float low, float high, string label)
        {
            float value;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || float.IsNaN(value) || value < low || value > high)
                throw new ArgumentException(label + " 범위는 " + low + " ~ " + high + "입니다.");
            return value;
        }

        void BeginRenderPreview()
        {
            renderZone = EClass._zone;
            renderLive = true;
        }

        void DrawRenderScene()
        {
            if (!WorldReady) { Help("지역을 불러오면 미리보기를 사용할 수 있습니다.", IcInfo); return; }
            var scene = EClass.scene;
            ReadRow("지역 프로필", (scene.profile ? scene.profile.name.Replace("SceneProfile_", "") : "없음") + "   ·   " + EClass.world.date.hour.ToString("00") + ":" + EClass.world.date.min.ToString("00"));
            ReadRow("미리보기", (renderProfile ? renderProfile.name.Replace("SceneProfile_", "") : "현재 지역") + "   ·   조명 " + (renderLightProfile ? renderLightProfile.name : "기본"));
            bool live = ToggleRow("게임 화면에 적용", renderLive, "켜면 아래 값이 실제 게임 화면에 바로 반영됩니다. 창을 닫으면 원래대로 돌아갑니다.");
            if (live != renderLive) { if (live) BeginRenderPreview(); else { renderLive = false; RestoreRenderFrame(); } }
            if (Fold("rs.light", "조명", IcSun))
            {
                renderUseHour = ToggleRow("시각 고정", renderUseHour, "끄면 게임의 현재 시각을 따릅니다.");
                if (renderUseHour) renderHour = FloatRow("시각", renderHour, 0, 24, "0.0", "0~24시", 12);
                renderLight = FloatRow("광량 배율", renderLight, 0, 3, "0.00", null, 1);
                renderFog = FloatRow("안개 배율", renderFog, 0, 3, "0.00", null, 1);
            }
            if (Fold("rs.post", "카메라와 후처리", IcCamera))
            {
                renderZoom = FloatRow("확대율", renderZoom, 1, 3, "0.00", null, 1);
                renderBrightness = FloatRow("밝기 보정", renderBrightness, -1, 1, "0.00", null, 0);
                renderSaturation = FloatRow("채도 보정", renderSaturation, -1, 1, "0.00", null, 0);
                renderNoVignette = ToggleRow("비네트 끄기", renderNoVignette);
                renderNoSharpen = ToggleRow("선명화 끄기", renderNoSharpen);
            }
            ButtonRow((IcUndo, "모두 기본값", "슬라이더를 처음 값으로 되돌립니다. 각 줄을 우클릭해도 그 값만 되돌아갑니다.", () => {
                renderUseHour = false; renderHour = 12; renderZoom = renderLight = renderFog = 1; renderBrightness = renderSaturation = 0; renderNoVignette = renderNoSharpen = false;
            }, 0, true), (IcCamera, "A/B 촬영", "원본과 미리보기를 같은 구도로 찍어 ‘같은 구도 비교’ 탭에 띄웁니다.", () => { Do("render.capture"); Go(PairPage); }, 0, true));
        }

        float RenderSlider(string label, float value, float low, float high) { return FloatRow(label, value, low, high); }

        void RenderTick()
        {
            RestoreRenderFrame(); // Also covers a frame where Unity skipped the end-of-frame coroutine.
            SampleRenderFrame();
            if (renderZone != null && (!WorldReady || !ReferenceEquals(renderZone, EClass._zone))) RestorePreview();
            TickRenderMedia();
        }

        internal void RenderLateFrame()
        {
            if (!isActiveAndEnabled) { if (renderZone != null) RestorePreview(); return; }
            if (!renderLive && !renderPairPending) return;
            if (!WorldReady || !ReferenceEquals(renderZone, EClass._zone)) { RestorePreview(); return; }
            try
            {
                var camera = EClass.scene.cam;
                if (!camera || !camera.orthographic) throw new InvalidOperationException("지역의 직교 카메라를 찾을 수 없습니다.");
                if (renderPairPending)
                {
                    renderPairPending = false;
                    CaptureRenderPair(camera);
                }
                if (renderLive) ApplyRenderFrame(camera);
            }
            catch (Exception ex)
            {
                RestorePreview(); Note("화면 미리보기 중단 · " + ex.Message);
            }
        }

        // Snapshot only rendering inputs. Never write to the clock, zone, settings, or shared profile assets.
        sealed class RenderFrame
        {
            internal Camera Camera;
            internal ScreenGrading Grading;
            internal Material Original;
            internal float Size, Night, Power, Fog;
            internal readonly Color[] Colors = new Color[6];
            internal bool Active;
        }
        static readonly int[] RenderColors = { Shader.PropertyToID("_SunColor"), Shader.PropertyToID("_FogColor"),
            Shader.PropertyToID("_SeaColor"), Shader.PropertyToID("_SkyColor"), Shader.PropertyToID("_SkyBGColor"), Shader.PropertyToID("_FowColor") };
        static readonly int RenderNight = Shader.PropertyToID("_NightRate"), RenderPower = Shader.PropertyToID("_LightPower"),
            RenderFog = Shader.PropertyToID("_FogStrength");

        void ApplyRenderFrame(Camera cam)
        {
            RestoreRenderFrame();
            var frame = renderFrame;
            var scene = EClass.scene;
            var profile = renderProfile ? renderProfile : scene.profile;
            var light = renderLightProfile ? renderLightProfile : profile.light;
            var color = profile.color;
            var grading = scene.camSupport.grading;
            float hour = Mathf.Min(renderHour, 24f - renderHour);
            float time = renderUseHour ? Mathf.Clamp01(hour / 24f + EClass.setting.dayRatioMod) : scene.timeRatio;
            frame.Camera = cam; frame.Size = cam.orthographicSize;
            frame.Grading = grading; frame.Original = grading ? grading.material : null;
            frame.Night = Shader.GetGlobalFloat(RenderNight); frame.Power = Shader.GetGlobalFloat(RenderPower);
            frame.Fog = Shader.GetGlobalFloat(RenderFog);
            for (int i = 0; i < RenderColors.Length; i++) frame.Colors[i] = Shader.GetGlobalColor(RenderColors[i]);
            frame.Active = true;
            cam.orthographicSize = frame.Size / renderZoom;
            Shader.SetGlobalFloat(RenderNight, light.nightRatioCurve.Evaluate(time));
            Shader.SetGlobalFloat(RenderPower, light.lightPower.Evaluate(time) * light.lightPowerMod * renderLight);
            Color fog = color.fog.Evaluate(time);
            Shader.SetGlobalFloat(RenderFog, fog.a * 0.1f * renderFog);
            Shader.SetGlobalColor(RenderColors[0], (EClass._zone.IsSnowCovered ? color.sunSnow : color.sun).Evaluate(time));
            Shader.SetGlobalColor(RenderColors[1], fog);
            Shader.SetGlobalColor(RenderColors[2], color.sea.Evaluate(time));
            Shader.SetGlobalColor(RenderColors[3], color.sky.Evaluate(time));
            Shader.SetGlobalColor(RenderColors[4], color.skyBG.Evaluate(time));
            var fow = EClass._map.fowProfile ? EClass._map.fowProfile : EClass._zone.biome.fowProfile;
            Color fowColor = color.fow.Evaluate(time);
            if (fow && fow.type == FOWType.Color) fowColor = fow.color;
            if (fow && fow.type == FOWType.ColorAdd) fowColor *= fow.color;
            Shader.SetGlobalColor(RenderColors[5], fowColor);
            if (!frame.Original) return;
            if (!renderMaterial || renderMaterial.shader != frame.Original.shader)
            {
                if (renderMaterial) Destroy(renderMaterial);
                renderMaterial = new Material(frame.Original) { hideFlags = HideFlags.HideAndDontSave };
            }
            renderMaterial.CopyPropertiesFromMaterial(frame.Original);
            renderMaterial.SetFloat("_Brightness", frame.Original.GetFloat("_Brightness") + renderBrightness);
            renderMaterial.SetFloat("_Saturation", frame.Original.GetFloat("_Saturation") + renderSaturation);
            renderMaterial.SetFloat("_FogDensity", frame.Original.GetFloat("_FogDensity") * renderFog);
            if (renderNoVignette) renderMaterial.DisableKeyword("VIGNETTE_ON");
            if (renderNoSharpen) renderMaterial.DisableKeyword("SHARPEN_ON");
            grading.material = renderMaterial;
        }

        internal void RestoreRenderFrame()
        {
            var frame = renderFrame;
            if (!frame.Active) return;
            frame.Active = false;
            if (frame.Camera) frame.Camera.orthographicSize = frame.Size;
            if (frame.Grading && frame.Grading.material == renderMaterial) frame.Grading.material = frame.Original;
            Shader.SetGlobalFloat(RenderNight, frame.Night);
            Shader.SetGlobalFloat(RenderPower, frame.Power);
            Shader.SetGlobalFloat(RenderFog, frame.Fog);
            for (int i = 0; i < RenderColors.Length; i++) Shader.SetGlobalColor(RenderColors[i], frame.Colors[i]);
            frame.Camera = null; frame.Grading = null; frame.Original = null;
        }

        internal void RestorePreview()
        {
            renderLive = false; renderPairPending = false; renderZone = null;
            RestoreRenderFrame();
            if (renderMaterial) Destroy(renderMaterial);
            renderMaterial = null;
            StopRenderMedia();
        }
    }
}
