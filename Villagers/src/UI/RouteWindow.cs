using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A guard's round, set on a map: click the lights in the order they should walk them. Nothing changes until it's
    /// kept. "Walk it myself" sets it in the world instead, with E on each light.
    /// </summary>
    internal class RouteWindow : KitWindow<RouteWindow>
    {
        private Villager m_v;
        private readonly List<ZDOID> m_walk = new List<ZDOID>();
        private List<Fireplace> m_lights;
        private string m_was;
        private float m_lookAt;

        private static Player Me => Player.m_localPlayer;

        public static bool Open(Villager v)
        {
            if (v == null || !v.IsValid || Me == null || !v.IsMine(Me) || !v.Holds(Villager.JobType.Guard)) return false;
            if (Tiers.Of(v) < Tiers.Homestead) { Me.Message(MessageHud.MessageType.Center, "Routes open at " + Tiers.Name(Tiers.Homestead)); return false; }
            return Open("VLG_Route", "patrol route", true, w =>
            {
                w.m_v = v;
                foreach (Patrol.Light l in Patrol.Points(v))
                {
                    ZDO z = Patrol.Find(l);
                    if (z != null) w.m_walk.Add(z.m_uid);
                }
                w.m_was = string.Join(";", w.m_walk);
            }) != null;
        }

        protected override bool Wide => true;
        protected override bool StillWanted(Player p) => m_v != null && m_v.IsValid && m_v.IsMine(p);

        protected override void Describe(Page page)
        {
            if (m_lights == null || Time.unscaledTime >= m_lookAt)
            {
                m_lookAt = Time.unscaledTime + 5f;
                m_lights = Look();
            }
            List<Fireplace> lights = m_lights.Where(l => l != null).ToList();
            var ids = lights.Select(l => Houses.IdOf(l)).ToList();
            m_walk.RemoveAll(id => ZDOMan.instance.GetZDO(id) == null);
            string n = m_v.VName;
            page.Icon = VillagerIcons.Find("piece:piece_groundtorch_wood|Torch");
            page.Title = $"{n}'s round";
            page.Sub = "Click lights in order";

            for (int i = 0; i < m_walk.Count; i++)
            {
                ZDOID id = m_walk[i];
                int at = ids.IndexOf(id);
                Row r = page.Left.Row(null, $"{i + 1}. {(at >= 0 ? LightName(lights[at]) : "A light")}", "", "", false, () => m_walk.Remove(id));
                r.Hover = "Click to remove";
            }
            if (m_walk.Count == 0) page.Left.Text("No lights yet", true);

            float view = 20f;
            foreach (Fireplace l in lights) view = Mathf.Max(view, Geo.FlatLen(l.transform.position - m_v.Center) + 4f);
            SettlementBanner stone = SettlementBanner.FindCovering(m_v.Center);
            var map = new MapView
            {
                Center = m_v.Center, Stone = m_v.Center, Range = m_v.Radius, View = view,
                Signs = stone != null ? Settlement.For(m_v.Center, m_v.Radius).Signs.Where(s => s && s.IsValid).ToList() : new List<RoleSign>(),
                People = new List<Villager> { m_v },
                Lights = lights.Select(l => l.transform.position).ToList(),
                Walk = m_walk.Select(id => ids.IndexOf(id)).Where(i => i >= 0).ToList(),
                OnLight = i => Toggle(ids[i]),
            };
            map.Write();
            page.Mid.Own(map.Shape, SettlementPanel.MapSize, (t, w) => map.Build(t, (w - SettlementPanel.MapSize) / 2f));

            Parts b = page.Body, f = page.Foot;
            List<Vector3> pts = m_walk.Select(id => ZDOMan.instance.GetZDO(id).GetPosition()).ToList();
            Patrol.Curve(pts, out _, out bool loop);
            float len = 0f;
            for (int i = 1; i < pts.Count; i++) len += Vector3.Distance(pts[i - 1], pts[i]);
            b.Head(VillagerIcons.For(m_v), n, m_walk.Count == 0 ? "Free roam" : m_walk.Count == 1 ? "1 light" : $"{m_walk.Count} lights, {len:0} m");
            if (lights.Count == 0) b.Text("No torches, braziers or fires yet");
            b.More("Walks them in order, tops up low lights");
            if (m_walk.Count > 2) b.Fact("At the end", loop ? "Loop" : "Back again");
            b.Fact("Lights", $"{m_walk.Count}/{Patrol.MaxPoints}");
            b.Fact("Walks", Shift());
            if (m_walk.Count > 2 && !loop) b.More("End near the first to loop");
            if (m_walk.Count == 0) b.More("None: free roam");
            bool changed = string.Join(";", m_walk) != m_was;
            f.Big("Save", Save, changed);
            f.Small("Start over", () => m_walk.Clear(), m_walk.Count > 0).Across = 2;
            f.Small("Walk", () => { Villager v = m_v; Close(); Patrol.StartOrCancel(Me, v); }).Across = 2;
        }

        private string Shift()
        {
            foreach (Villager.Slot s in ShiftUi.Three)
                if (ShiftUi.JobIn(m_v, s) == (int)Villager.JobType.Guard) return ShiftUi.Name(s);
            return m_v.Shifts.NightWatch ? "Night" : "On their shifts";
        }

        private void Toggle(ZDOID id)
        {
            if (m_walk.Remove(id)) return;
            if (m_walk.Count >= Patrol.MaxPoints) { Me.Message(MessageHud.MessageType.Center, $"{Patrol.MaxPoints} at most"); return; }
            m_walk.Add(id);
        }

        private void Save()
        {
            m_v.RequestPatrol(Patrol.Format(m_walk));
            m_was = string.Join(";", m_walk);
            Me.Message(MessageHud.MessageType.Center, m_walk.Count == 0 ? "Round cleared" : "Round saved");
        }

        private static string LightName(Fireplace l)
        {
            Piece p = l.GetComponent<Piece>();
            return Loc.Of(p != null ? p.m_name : l.m_name);
        }

        private List<Fireplace> Look()
        {
            var seen = new HashSet<Fireplace>();
            foreach (Collider col in Scan.Shared(m_v.Center, m_v.Radius + 40f))
            {
                Fireplace l = col != null ? col.GetComponentInParent<Fireplace>() : null;
                if (l != null && l.GetComponent<Piece>() != null && !Houses.IdOf(l).IsNone()) seen.Add(l);
            }
            return seen.OrderBy(l => Vector3.Distance(l.transform.position, m_v.Center)).Take(80).ToList();
        }
    }
}
