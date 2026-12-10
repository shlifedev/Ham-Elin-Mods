using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        Texture2D renderA, renderB;
        string renderCaption;
        int renderCompareMode;
        float renderWipe = 0.5f;
        static readonly string[] RenderCompareModes = { "나란히", "겹쳐 보기", "원본 A", "미리보기 B" };

        void CaptureRenderPair(Camera cam)
        {
            // Both renders use the same main camera and the same submitted tile batches.
            int width = Mathf.Max(1, cam.pixelWidth), height = Mathf.Max(1, cam.pixelHeight);
            float scale = Mathf.Min(1, 1920f / Mathf.Max(width, height));
            width = Mathf.Max(1, Mathf.RoundToInt(width * scale));
            height = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            var previousTarget = cam.targetTexture;
            var previousActive = RenderTexture.active;
            float previousSize = cam.orthographicSize;
            var previousRect = cam.rect;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            Texture2D a = null, b = null;
            try
            {
                cam.targetTexture = target;
                cam.rect = new Rect(0, 0, 1, 1);
                cam.orthographicSize = previousSize / renderZoom;
                a = ReadRenderCamera(cam, target);
                cam.orthographicSize = previousSize;
                ApplyRenderFrame(cam);
                b = ReadRenderCamera(cam, target);
                var scene = EClass.scene;
                var profile = renderProfile ? renderProfile : scene.profile;
                var light = renderLightProfile ? renderLightProfile : profile.light;
                var pose = cam.transform;
                string caption = string.Format(renderCulture,
                    "{0}  ·  {1} × {2}  ·  프레임 {3}\n지역 {4} ({5})  ·  카메라 위치 {6}, 회전 {7}\nA {8} / B {9}  ·  조명 {10}  ·  시각 {11}\n확대 {12:0.00}배  ·  광량 {13:0.00}  ·  안개 {14:0.00}  ·  밝기 {15:0.00}  ·  채도 {16:0.00}",
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), width, height, Time.frameCount, EClass._zone.Name, EClass._zone.uid,
                    pose.position.ToString("F4"), pose.rotation.eulerAngles.ToString("F3"), scene.profile.name, profile.name, light.name,
                    renderUseHour ? renderHour.ToString("0.00", renderCulture) : "지역 시각 (" + EClass.world.date.hour.ToString("00") + ":" + EClass.world.date.min.ToString("00") + ")",
                    renderZoom, renderLight, renderFog, renderBrightness, renderSaturation)
                    + "\n비네트 " + (renderNoVignette ? "끔" : "게임 설정") + "  ·  선명화 " + (renderNoSharpen ? "끔" : "게임 설정");
                ClearRenderPair();
                renderA = a; renderB = b; a = null; b = null; renderCaption = caption;
                Note("같은 구도로 원본 A와 미리보기 B를 촬영했습니다.");
            }
            finally
            {
                RestoreRenderFrame();
                cam.targetTexture = previousTarget; cam.rect = previousRect; cam.orthographicSize = previousSize;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                if (a) Destroy(a);
                if (b) Destroy(b);
            }
        }

        static Texture2D ReadRenderCamera(Camera camera, RenderTexture target)
        {
            RenderTexture.active = target;
            GL.Clear(true, true, camera.backgroundColor);
            camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                texture.Apply(false, false);
                return texture;
            }
            catch { Destroy(texture); throw; }
        }

        internal void ClearRenderPair()
        {
            if (renderA) Destroy(renderA);
            if (renderB) Destroy(renderB);
            renderA = null; renderB = null; renderCaption = null;
        }

        void DrawRenderPair()
        {
            if (!renderA || !renderB) { GUILayout.Label(KitText.Display("아래 촬영 명령으로 비교할 사진 두 장을 만드세요.")); return; }
            GUILayout.Label(KitText.Display(renderCaption));
            renderCompareMode = GUILayout.Toolbar(renderCompareMode, Array.ConvertAll(RenderCompareModes, KitText.Display));
            if (renderCompareMode == 1) renderWipe = RenderSlider("분할선 (왼쪽 A)", renderWipe, 0, 1);
            float aspect = (float)renderA.width / renderA.height;
            var slot = GUILayoutUtility.GetAspectRect(aspect * (renderCompareMode == 0 ? 2 : 1), GUILayout.MaxHeight(420), GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            float desired = aspect * (renderCompareMode == 0 ? 2 : 1);
            float w = Mathf.Min(slot.width, slot.height * desired), h = w / desired;
            var rect = new Rect(slot.center.x - w * 0.5f, slot.center.y - h * 0.5f, w, h);
            if (renderCompareMode == 0)
            {
                rect.width *= 0.5f;
                UnityEngine.GUI.DrawTexture(rect, renderA); rect.x += rect.width; UnityEngine.GUI.DrawTexture(rect, renderB);
            }
            else if (renderCompareMode == 1)
            {
                UnityEngine.GUI.DrawTexture(rect, renderB);
                var left = new Rect(rect.x, rect.y, rect.width * renderWipe, rect.height);
                UnityEngine.GUI.DrawTextureWithTexCoords(left, renderA, new Rect(0, 0, renderWipe, 1));
                UnityEngine.GUI.DrawTexture(new Rect(left.xMax, rect.y, 1, rect.height), Texture2D.whiteTexture);
            }
            else UnityEngine.GUI.DrawTexture(rect, renderCompareMode == 2 ? renderA : renderB);
        }

        string ExportRenderPair()
        {
            if (!renderA || !renderB) throw new InvalidOperationException("먼저 원본과 미리보기를 촬영하세요.");
            string root = Path.Combine(DataDir, "captures");
            string folder = Path.Combine(root, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string stage = folder + ".partial";
            Directory.CreateDirectory(stage);
            string a = Path.Combine(stage, "A.png"), b = Path.Combine(stage, "B.png"), info = Path.Combine(stage, "settings.txt");
            try
            {
                File.WriteAllBytes(a, renderA.EncodeToPNG()); File.WriteAllBytes(b, renderB.EncodeToPNG());
                File.WriteAllText(info, renderCaption, new UTF8Encoding(true));
                Directory.Move(stage, folder);
            }
            finally
            {
                if (Directory.Exists(stage)) { File.Delete(a); File.Delete(b); File.Delete(info); Directory.Delete(stage); }
            }
            return "비교 자료 저장 · " + folder;
        }

        const int FrameCapacity = 240;
        readonly float[] renderTimes = new float[FrameCapacity], renderStamps = new float[FrameCapacity], renderSorted = new float[FrameCapacity];
        readonly int[] renderNumbers = new int[FrameCapacity];
        int renderHead, renderCount;
        bool renderSampling = true;
        float renderMean, renderP95, renderMax, renderNextStats;
        void SampleRenderFrame()
        {
            if (!renderSampling) return;
            float ms = Time.unscaledDeltaTime * 1000;
            if (ms <= 0 || float.IsNaN(ms) || float.IsInfinity(ms)) return;
            renderTimes[renderHead] = ms; renderNumbers[renderHead] = Time.frameCount;
            renderStamps[renderHead] = Time.realtimeSinceStartup;
            renderHead = (renderHead + 1) % FrameCapacity;
            renderCount = Math.Min(renderCount + 1, FrameCapacity);
        }

        void DrawRenderFrames()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(KitText.Display(renderSampling ? "기록 일시정지" : "기록 재개"))) { renderSampling = !renderSampling; renderNextStats = 0; }
            if (GUILayout.Button(KitText.Display("그래프 비우기"))) { renderHead = renderCount = 0; renderNextStats = 0; }
            if (GUILayout.Button(KitText.Display("CSV 저장")) && renderCount > 0)
            {
                try { Note(ExportRenderFrames()); } catch (Exception ex) { Note("CSV 저장 실패 · " + ex.Message); }
            }
            GUILayout.EndHorizontal();
            if (renderCount == 0) { GUILayout.Label(KitText.Display("기록된 프레임이 없습니다.")); return; }
            if (Time.realtimeSinceStartup >= renderNextStats)
            {
                renderNextStats = Time.realtimeSinceStartup + 0.2f;
                Array.Copy(renderTimes, renderSorted, renderCount); Array.Sort(renderSorted, 0, renderCount);
                float sum = 0;
                for (int i = 0; i < renderCount; i++) sum += renderSorted[i];
                renderMean = sum / renderCount; renderP95 = renderSorted[Mathf.CeilToInt(renderCount * 0.95f) - 1]; renderMax = renderSorted[renderCount - 1];
            }
            GUILayout.Label(string.Format(KitText.Display("평균 {0:0.0} FPS   ·   평균 {1:0.0} ms   ·   95백분위 {2:0.0} ms   ·   최장 {3:0.0} ms"), 1000f / renderMean, renderMean, renderP95, renderMax));
            float limit = Mathf.Max(33.34f, renderMax);
            GUILayout.Label(string.Format(KitText.Display("세로축 0 ~ {0:0.0} ms    기준선 16.7 ms (60 FPS)    오른쪽이 최신 프레임"), limit));
            Rect graph = GUILayoutUtility.GetRect(50, 145, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                var previous = UnityEngine.GUI.color;
                UnityEngine.GUI.color = new Color(0.08f, 0.11f, 0.14f); UnityEngine.GUI.DrawTexture(graph, Texture2D.whiteTexture);
                float dx = graph.width / FrameCapacity;
                for (int i = 0; i < renderCount; i++)
                {
                    float ms = renderTimes[(renderHead - renderCount + i + FrameCapacity) % FrameCapacity];
                    float height = Mathf.Clamp01(ms / limit) * graph.height;
                    UnityEngine.GUI.color = ms > 33.34f ? new Color(1, 0.48f, 0.3f) : new Color(0.32f, 0.78f, 0.72f);
                    UnityEngine.GUI.DrawTexture(new Rect(graph.x + (FrameCapacity - renderCount + i) * dx, graph.yMax - height, dx, height), Texture2D.whiteTexture);
                }
                UnityEngine.GUI.color = Color.gray; UnityEngine.GUI.DrawTexture(new Rect(graph.x, graph.yMax - graph.height * (1000f / 60 / limit), graph.width, 1), Texture2D.whiteTexture);
                UnityEngine.GUI.color = previous;
            }
            GUILayout.Label(KitText.Display("표본 " + renderCount + "프레임    ·    " + SystemInfo.graphicsDeviceName + "    ·    " + Screen.width + " × " + Screen.height));
        }

        string ExportRenderFrames()
        {
            var csv = new StringBuilder("frame,realtime_s,frame_ms\r\n");
            for (int i = 0; i < renderCount; i++)
            {
                int j = (renderHead - renderCount + i + FrameCapacity) % FrameCapacity;
                csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:F4},{2:F4}\r\n", renderNumbers[j], renderStamps[j], renderTimes[j]);
            }
            string dir = Path.Combine(DataDir, "performance"); Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "frames-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".csv");
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true)); return "프레임 기록 저장 · " + path;
        }
    }
}
