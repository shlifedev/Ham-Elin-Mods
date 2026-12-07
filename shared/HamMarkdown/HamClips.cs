using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace HamShared {
    // A short silent video in a page, written like a picture: ![alt](clips/repeat.webm). It plays
    // in a loop with the game's video player. WebM with VP8 is decoded by Unity itself on every
    // platform; an MP4 depends on the system's decoder. Until the first frame is ready the box has
    // a 16:9 placeholder, then it takes the clip's own size, scaled like a picture.
    internal sealed class HamClip : MonoBehaviour {
        internal static bool IsClip(string source) {
            if (string.IsNullOrEmpty(source) || source.Contains("://") || source.StartsWith("icon:") || source.StartsWith("res:")) return false;
            string ext = Path.GetExtension(source);
            return ext.Equals(".webm", StringComparison.OrdinalIgnoreCase) || ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase);
        }

        VideoPlayer player;
        RawImage image;
        int wanted;
        float room;
        internal string File { get; private set; }
        internal string Error { get; private set; }
        internal bool Ready { get; private set; }
        internal int Width => player != null ? (int)player.width : 0;
        internal int Height => player != null ? (int)player.height : 0;
        internal long Frame => player != null ? player.frame : -1;
        internal bool Playing => player != null && player.isPlaying;
        internal RawImage Image => image;

        // wanted is the width from "alt|240" (0 when not given); room is the width of the column.
        internal static HamClip Create(Transform into, string file, int wanted, float room) {
            var node = HamWeb.Node("Clip", into);
            var image = node.gameObject.AddComponent<RawImage>();
            image.color = HamWeb.Subtle;
            image.raycastTarget = false;
            float w = Mathf.Min(wanted > 0 ? wanted : 640, room);
            HamWeb.Size(image, w, Mathf.Round(w * 9 / 16));
            var clip = node.gameObject.AddComponent<HamClip>();
            clip.image = image;
            clip.wanted = wanted;
            clip.room = room;
            clip.File = file;
            var player = node.gameObject.AddComponent<VideoPlayer>();
            clip.player = player;
            player.playOnAwake = false;
            player.source = VideoSource.Url;
            player.url = file;
            player.renderMode = VideoRenderMode.APIOnly;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.isLooping = true;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;
            player.timeReference = VideoTimeReference.Freerun;
            player.prepareCompleted += clip.Prepared;
            player.errorReceived += clip.Failed;
            player.Prepare();
            return clip;
        }

        void Prepared(VideoPlayer source) {
            HamLog.Guard("clip ready", () => {
                Ready = true;
                float w = source.width, h = source.height;
                if (w > 0 && h > 0) {
                    float scale = wanted > 0 ? wanted / w : 1;
                    if (w * scale > room) scale = room / w;
                    HamWeb.Size(image, Mathf.Round(w * scale), Mathf.Round(h * scale));
                }
                image.texture = source.texture;
                image.color = Color.white;
                source.Play();
            });
        }

        void Failed(VideoPlayer source, string message) {
            Error = message;
            HamLog.Warn("Clip " + File + " failed: " + message);
        }

        void Update() {
            if (player != null && player.texture != null && image.texture != player.texture) image.texture = player.texture;
        }

        void OnDestroy() {
            if (player == null) return;
            player.prepareCompleted -= Prepared;
            player.errorReceived -= Failed;
        }
    }
}
