using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Pictures of buildings that aren't there yet: the real pieces put together out of sight, drawn by Jotunn's camera. They're
    /// made one after another, some pieces each frame, so the window doesn't wait for them. A picture once made is kept.
    /// </summary>
    internal static class PlanPicture
    {
        private const int W = 480, H = 320, MostKept = 120;
        private const double MsPerFrame = 3.0;

        private sealed class Work { public Design Of; public GameObject Away, Root; public int At; }

        private static readonly Dictionary<string, Sprite> s_done = new Dictionary<string, Sprite>();
        private static readonly List<KeyValuePair<Design, int>> s_wanted = new List<KeyValuePair<Design, int>>();
        private static readonly HashSet<string> s_failed = new HashSet<string>();
        private static Work s_work; // the last one put together stays, for turning it
        private static float s_usedAt;

        private static string Key(Design d, int turn) => d.Id + "|" + turn;

        /// <summary>The picture, or null while it's still to come. turn: 0 to 3, which corner it's seen from. soon: before the others.</summary>
        public static Sprite Of(Design d, int turn, bool soon)
        {
            string key = Key(d, turn);
            if (s_done.TryGetValue(key, out Sprite s) && s) return s;
            if (s_failed.Contains(key)) return null;
            s_usedAt = Time.unscaledTime;
            int at = s_wanted.FindIndex(w => w.Key == d && w.Value == turn);
            if (at > 0 && soon) s_wanted.RemoveAt(at);
            if (at < 0 || (at > 0 && soon)) s_wanted.Insert(soon ? 0 : s_wanted.Count, new KeyValuePair<Design, int>(d, turn));
            return null;
        }

        public static bool Failed(Design d, int turn) => s_failed.Contains(Key(d, turn));

        /// <summary>The window closed, or shows others: what it asked for before isn't needed.</summary>
        public static void Forget() => s_wanted.Clear();

        private static void Drop() { if (s_work != null && s_work.Away) UnityEngine.Object.Destroy(s_work.Away); s_work = null; }

        public static void Tick()
        {
            if (s_wanted.Count == 0)
            {
                if (s_work != null && Time.unscaledTime - s_usedAt > 20f) Drop();
                return;
            }
            Design d = s_wanted[0].Key;
            int turn = s_wanted[0].Value;
            try
            {
                if (s_work == null || s_work.Of != d || !s_work.Root)
                {
                    Drop();
                    var away = new GameObject("vlg_plan_picture");
                    away.SetActive(false); // nothing in it wakes up
                    UnityEngine.Object.DontDestroyOnLoad(away);
                    var root = new GameObject(d.Id);
                    root.transform.SetParent(away.transform, false);
                    s_work = new Work { Of = d, Away = away, Root = root };
                }
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                while (s_work.At < d.Parts.Count)
                {
                    PlanPart p = d.Parts[s_work.At++];
                    var holder = new GameObject(p.Prefab);
                    holder.transform.SetParent(s_work.Root.transform, false);
                    holder.transform.localPosition = PlanParts.Pos(p);
                    holder.transform.localRotation = PlanParts.Rot(p);
                    holder.transform.localScale = PlanParts.Scale(p);
                    Blueprint.Look(p.Prefab, holder.transform);
                    if ((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency > MsPerFrame) return;
                }
                s_wanted.RemoveAt(0);
                Sprite s = Shoot(s_work.Root, turn);
                if (s == null) { s_failed.Add(Key(d, turn)); return; }
                if (s_done.Count >= MostKept) Clear();
                s_done[Key(d, turn)] = s;
            }
            catch (Exception e)
            {
                VLog.Once("plan-picture", "Villagers: a building's picture couldn't be made: " + e);
                s_failed.Add(Key(d, turn));
                s_wanted.RemoveAll(w => w.Key == d && w.Value == turn);
                Drop();
            }
        }

        private static void Clear()
        {
            foreach (Sprite s in s_done.Values) if (s) { UnityEngine.Object.Destroy(s.texture); UnityEngine.Object.Destroy(s); }
            s_done.Clear();
        }

        /// <summary>Its front corner, a little from above. Jotunn's camera stands at +Z: the building turns, and leans its roof to it. In the same light at any hour, without the world's fog.</summary>
        private static Sprite Shoot(GameObject root, int turn)
        {
            bool fog = RenderSettings.fog;
            AmbientMode mode = RenderSettings.ambientMode;
            Color light = RenderSettings.ambientLight;
            try
            {
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f);
                return RenderManager.Instance.Render(new RenderManager.RenderRequest(root)
                {
                    Width = W, Height = H, FieldOfView = 20f, DistanceMultiplier = 1.05f, UseCache = false,
                    Rotation = Quaternion.Euler(18f, 0f, 0f) * Quaternion.Euler(0f, 180f - 35f + 90f * turn, 0f),
                });
            }
            finally { RenderSettings.fog = fog; RenderSettings.ambientMode = mode; RenderSettings.ambientLight = light; }
        }

        internal static void ResetWorld() { s_wanted.Clear(); s_failed.Clear(); Drop(); }

        /// <summary>The picture in a window, as wide as there's room. A click looks from the next corner.</summary>
        public static Action Show(Transform into, float w, Func<Sprite> picture, Func<bool> failed, Action click)
        {
            float h = w * H / W;
            Image back = KitLook.Box(into, "picture", new Color(0.13f, 0.15f, 0.17f, 1f));
            UiKit.Place(back.gameObject, 0f, 0f, w, h);
            back.raycastTarget = true;
            UiKit.Click(back.gameObject, _ => { click(); KitWindows.Changed(); });
            Image img = UiKit.Icon(back.transform, null, 0f, 0f, 10f);
            UiKit.Place(img.gameObject, 0f, 0f, w, h);
            Text t = KitLook.Words(back.transform, UiKit.SizeSmall, KitLook.Soft, TextAnchor.MiddleCenter);
            UiKit.Place(t.gameObject, 0f, 0f, w, h);
            return () =>
            {
                Sprite s = picture();
                KitLook.SetIcon(img, s);
                KitLook.Say(t, s != null ? "" : failed() ? "No picture" : "Drawing it");
            };
        }

        public static float Tall(float w) => w * H / W;
    }
}
