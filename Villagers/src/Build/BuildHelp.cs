using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A player building along. With the hammer out near a building that's going up, the pieces that may go up now are drawn in
    /// light. Use builds the one you look at, out of your pack first, then out of the chests. Held down, it goes on with the next
    /// you look at. A piece you place yourself just where the plan has it counts as well.
    /// </summary>
    internal static class BuildHelp
    {
        private const float Every = 0.45f; // between two pieces with the key held

        private sealed class Spot { public int I; public Vector3 At; public Quaternion Back; public Vector3 Mid, Half; }

        private static BuildSite s_site;
        private static readonly List<Spot> s_open = new List<Spot>();
        private static int s_target = -1, s_shownOf = -1, s_version;
        private static PlanGlow s_all, s_one;
        private static float s_siteAt, s_openAt, s_glowAt, s_nextAt, s_lackAt, s_keyAt = -1f;
        private static string s_lack = "", s_text = "";
        private static PieceTable s_table;
        private static bool s_builds;

        internal static void ResetWorld() { Clear(); s_table = null; }

        private static void Clear()
        {
            s_site = null; s_target = -1; s_shownOf = -1; s_version = 0; s_siteAt = 0f; s_openAt = 0f; s_glowAt = 0f; s_text = "";
            s_open.Clear();
            s_all?.Throw(); s_all = null;
            s_one?.Throw(); s_one = null;
        }

        /// <summary>A tool that builds walls, not a hoe or a cultivator.</summary>
        private static bool Hammer(Player p)
        {
            PieceTable t = p.m_buildPieces;
            if (!p.InPlaceMode() || t == null || t.m_pieces == null) return false;
            if (t != s_table) { s_table = t; s_builds = t.m_pieces.Any(x => x != null && x.name == "woodwall"); }
            return s_builds;
        }

        /// <summary>Every frame on a player's PC. busy: a window, the chat or a menu has the keys.</summary>
        public static void Tick(Player p, bool busy)
        {
            if (!VillagerConfig.BuildForMe.Value || BuildSite.All.Count == 0 || PlanPlacer.On || p.IsDead() || !Hammer(p)) { if (s_site is object) Clear(); return; }
            if (Time.time >= s_siteAt) { s_siteAt = Time.time + 0.5f; Near(p); }
            if (s_site is null) return;
            if (!s_site || s_site.Now != BuildSite.State.Building) { Clear(); return; }
            int version = BuildMarks.Of(s_site.Id).Version;
            if (Time.time >= s_openAt || version != s_version) { s_openAt = Time.time + 0.5f; s_version = version; Open(p); }
            Target(p);
            Draw();
            s_keyAt = s_target >= 0 && !busy ? Time.unscaledTime : -1f;
            if (busy || s_target < 0 || Time.time < s_nextAt || !ZInput.GetButton("Use")) return; // on a gamepad that button opens the build menu
            s_nextAt = Time.time + Every;
            Build(p, s_target);
        }

        private static void Near(Player p)
        {
            BuildSite best = null;
            float bestD = float.MaxValue;
            foreach (BuildSite s in BuildSite.All)
            {
                if (!s || s.Now != BuildSite.State.Building) continue;
                Vector3 d = s.At - p.transform.position; d.y = 0f;
                if (d.magnitude - s.Reach > 8f || d.magnitude >= bestD || !s.CanEdit || !s.Loaded) continue;
                bestD = d.magnitude; best = s;
            }
            if (best == s_site) return;
            Clear();
            s_site = best;
            s_siteAt = Time.time + 0.5f;
            if (best != null) best.Learn(p);
        }

        /// <summary>The pieces within reach that may go up now.</summary>
        private static void Open(Player p)
        {
            s_open.Clear();
            List<int> open = PlanLoads.Open(s_site.View(i => false)).ToList();
            foreach (int i in open)
            {
                Vector3 at = s_site.PosOf(i);
                if ((at - p.transform.position).sqrMagnitude > 12f * 12f) continue;
                PlanPart part = s_site.Parts[i];
                Bounds b = s_site.InfoOf(i).Box;
                Vector3 size = PlanParts.Scale(part);
                s_open.Add(new Spot { I = i, At = at, Back = Quaternion.Inverse(s_site.RotOf(i)), Mid = Vector3.Scale(b.center, size), Half = Vector3.Scale(b.extents, size) });
            }
            if (PlanPlacer.Shown == s_site) { s_all?.Throw(); s_all = null; s_glowAt = 0f; return; } // drawn already, with all the rest
            if (Time.time < s_glowAt) return;
            s_glowAt = Time.time + 1.5f;
            s_all?.Throw();
            s_all = new PlanGlow(s_site.Parts, open);
        }

        private static float[] Three(Vector3 v) => new[] { v.x, v.y, v.z };

        private static void Target(Player p)
        {
            s_target = -1;
            Transform cam = GameCamera.instance != null ? GameCamera.instance.transform : null;
            if (cam == null) { s_text = ""; return; }
            Vector3 from = cam.position, dir = cam.forward, eye = p.GetEyePoint();
            float solid = Physics.Raycast(from, dir, out RaycastHit hit, 60f, Mover.SolidMask, QueryTriggerInteraction.Ignore) ? hit.distance + 0.4f : 60f;
            float near = Vector3.Dot(eye - from, dir) - 0.5f, best = solid, reach = Mathf.Max(5f, p.m_maxPlaceDistance) + 1f;
            foreach (Spot s in s_open)
            {
                float t = PlanAim.Hit(Three(s.Back * (from - s.At)), Three(s.Back * dir), Three(s.Mid), Three(s.Half));
                if (t < near || t < 0f || t >= best || (from + dir * t - eye).sqrMagnitude > reach * reach) continue;
                best = t;
                s_target = s.I;
            }
            if (s_target < 0) { s_text = ""; return; }
            if (s_target != s_shownOf || s_one == null)
            {
                s_shownOf = s_target;
                s_one?.Throw();
                s_one = new PlanGlow(s_site.Parts, new[] { s_target });
                s_lackAt = 0f;
            }
            if (Time.time < s_lackAt) return;
            s_lackAt = Time.time + 0.5f;
            Words(p, s_target);
        }

        private static void Words(Player p, int i)
        {
            PlanCost cost = s_site.Costs[i];
            s_lack = "";
            var takes = new List<string>();
            if (cost != null && !p.NoCostCheat())
                foreach (KeyValuePair<string, int> n in cost.Needs)
                {
                    s_site.InChests().TryGetValue(n.Key, out int chests);
                    bool enough = p.GetInventory().CountItems(n.Key) + chests >= n.Value;
                    if (!enough && s_lack.Length == 0) s_lack = Loc.Of(n.Key);
                    takes.Add(enough ? $"{Loc.Of(n.Key)} {n.Value}" : $"<color=#FF8060>{Loc.Of(n.Key)} {n.Value}</color>");
                }
            string text = s_site.InfoOf(i).Name + (takes.Count > 0 ? "\n" + string.Join(", ", takes) : "") + "\n[<color=yellow><b>$KEY_Use</b></color>] Build";
            s_text = Localization.instance != null ? Localization.instance.Localize(text) : text;
        }

        private static void Draw()
        {
            s_all?.Draw(s_site.At, s_site.Yaw, new Color(0.45f, 0.8f, 1f));
            if (s_target < 0) return;
            Color c = s_lack.Length > 0 ? new Color(1f, 0.35f, 0.25f) : new Color(0.5f, 1f, 0.45f);
            s_one?.Draw(s_site.At, s_site.Yaw, c);
            s_one?.Draw(s_site.At, s_site.Yaw, c); // twice as strong as the rest
        }

        private static void Say(string s) => Player.m_localPlayer?.Message(MessageHud.MessageType.Center, s);

        private static void Build(Player p, int i)
        {
            BuildSite site = s_site;
            s_openAt = 0f;
            if (!PrivateArea.CheckAccess(site.PosOf(i)) || site.Stands(i)) return;
            s_lackAt = 0f;
            Words(p, i);
            if (s_lack.Length > 0) { Say($"Needs {s_lack}"); return; }
            float stamina = p.GetBuildStamina();
            if (!p.HaveStamina(stamina)) { if (Hud.instance != null) Hud.instance.StaminaBarEmptyFlash(); return; }
            if (!site.PutPaid(i, p)) { Say("Step aside, or try again"); return; } // someone stands there, or a chest was just emptied
            p.UseStamina(stamina);
            p.FaceLookDirection();
            ItemDrop.ItemData tool = p.GetRightItem();
            if (tool == null) return;
            string swing = tool.m_shared.m_attack?.m_attackAnimation ?? "";
            if (swing.Length > 0 && p.m_zanim != null) p.m_zanim.SetTrigger(swing);
            if (tool.m_shared.m_useDurability) tool.m_durability -= p.GetPlaceDurability(tool) * Game.m_durabilityRate;
        }

        // ---------- placed by hand, just where the plan has one ----------

        private static void Placed(Piece piece, Vector3 pos, Quaternion rot)
        {
            if (piece == null || BuildSite.All.Count == 0) return;
            string name = Utils.GetPrefabName(piece.gameObject);
            foreach (BuildSite s in BuildSite.All)
            {
                if (!s || (s.Now != BuildSite.State.Building && s.Now != BuildSite.State.Paused) || (s.At - pos).magnitude > s.Reach + 30f) continue;
                BuildMarks.Set set = BuildMarks.Of(s.Id);
                List<PlanPart> parts = s.Parts;
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i].Prefab != name || set.Stands.ContainsKey(i) || (s.PosOf(i) - pos).sqrMagnitude > 0.15f * 0.15f) continue;
                    Quaternion want = s.RotOf(i);
                    if (!PlanAim.Turns(name).Any(t => Quaternion.Angle(want * Quaternion.Euler(0f, t, 0f), rot) < 8f)) continue;
                    var near = new List<Piece>();
                    Piece.GetAllPiecesInRadius(pos, 0.3f, near);
                    Piece mine = near.Find(x => x && x.m_nview != null && x.m_nview.IsValid() && (x.transform.position - pos).sqrMagnitude < 0.01f
                        && Utils.GetPrefabName(x.gameObject) == name && x.m_nview.GetZDO().GetLong(BuildMarks.K_Of, 0L) == 0L);
                    if (mine != null) BuildMarks.Mark(mine, s.Id, i, true);
                    return;
                }
            }
        }

        internal static void PlacePostfix(Piece piece, Vector3 pos, Quaternion rot)
        {
            try { Placed(piece, pos, rot); }
            catch (Exception e) { VLog.Once("plan-placed", "Villagers: couldn't see whether a piece you placed belongs to a building: " + e); }
        }

        /// <summary>The same key goes through the snap points of the piece in hand: not while it builds.</summary>
        internal static void KeyPostfix(string name, ref bool __result)
        {
            if (__result && name == "TabRight" && s_keyAt >= 0f && Time.unscaledTime - s_keyAt < 0.1f) __result = false;
        }

        internal static void CrosshairPostfix(Hud __instance)
        {
            if (s_target >= 0 && s_text.Length > 0 && __instance.m_hoverName != null) __instance.m_hoverName.text = s_text;
        }
    }
}
