using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// What an errand has out there: stolen goods, something to find, a fire to light, the place to bring something to or to guard.
    /// E on it does what there is to do. It's no item, so it can't get lost; the village puts it there and takes it away.
    /// </summary>
    public sealed class ErrandThing : MonoBehaviour, Hoverable, Interactable
    {
        /// <summary>Its looks: goods, small goods, a fireplace and its flame, a post. Set on the prefab.</summary>
        public GameObject m_goods, m_small, m_fire, m_flame, m_post;
        private ZNetView m_view;
        private float m_look;

        private void Awake() => m_view = GetComponent<ZNetView>();

        private VillageMarker Village => m_view != null && m_view.IsValid() ? VillageMarker.Find(m_view.GetZDO().GetString(VillageMarker.K_Thing, "")) : null;
        private int No => m_view.GetZDO().GetInt(VillageMarker.K_ThingNo, 0);
        private int Point => m_view.GetZDO().GetInt(VillageMarker.K_ThingPoint, 0);

        private bool Errand(out VillageMarker m, out ErrandDef e)
        {
            m = Village;
            e = m != null && m.Def != null && m.State != null && m.State.ErrandNo == No && m.State.ErrandIs != ErrandState.Offered ? VillageRules.ErrandOf(m.Def, m.State) : null;
            return e != null;
        }

        private void Update()
        {
            if (Time.time < m_look) return;
            m_look = Time.time + 0.5f;
            if (!Errand(out VillageMarker m, out ErrandDef e)) return;
            Show(m_goods, e.Kind == ErrandKind.Stolen);
            Show(m_small, e.Kind == ErrandKind.Search);
            Show(m_fire, e.Kind == ErrandKind.Beacons || e.Kind == ErrandKind.Deliver);
            Show(m_flame, e.Kind == ErrandKind.Deliver || (e.Kind == ErrandKind.Beacons && VillageRules.Burns(m.State, Point, World.Now)));
            Show(m_post, e.Kind == ErrandKind.Guard);
        }

        private static void Show(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

        public float GetHoverOffset() => 0f; // required by Hoverable in current Valheim
        public string GetHoverName() => !Errand(out _, out ErrandDef e) ? "Something someone lost" : e.Kind == ErrandKind.Stolen || e.Kind == ErrandKind.Search ? e.Thing : e.Place;

        public string GetHoverText()
        {
            string s = GetHoverName();
            if (Errand(out VillageMarker m, out ErrandDef e)) s += "\n" + Words(m, e, out _);
            return Localization.instance != null ? Localization.instance.Localize(s) : s;
        }

        /// <summary>What there is to do here now, or why there's nothing (then can is false).</summary>
        private string Words(VillageMarker m, ErrandDef e, out bool can)
        {
            VillageState s = m.State;
            string Key(string what) => $"[<color=yellow><b>$KEY_Use</b></color>] {what}";
            can = false;
            if (e.Night && !World.Night) return "Not before dark";
            switch (e.Kind)
            {
                case ErrandKind.Stolen:
                    if (s.ErrandFoes.Count > 0) return $"The thieves are still about ({s.ErrandFoes.Count})";
                    can = true;
                    return Key($"Take back to {m.Def.Name}");
                case ErrandKind.Search:
                    can = true;
                    return Key("Pick up") + $"\n{s.ErrandGot.Count} of {s.ErrandPoints.Count} found";
                case ErrandKind.Beacons:
                    int burn = 0;
                    for (int i = 0; i < s.ErrandPoints.Count; i++) if (VillageRules.Burns(s, i, World.Now)) burn++;
                    can = true;
                    return Key(VillageRules.Burns(s, Point, World.Now) ? $"Put more wood on (burns for another {Left(s.ErrandGot[Point])})" : "Light it") + $"\n{burn} of {s.ErrandPoints.Count} burn";
                case ErrandKind.Deliver:
                    if (s.ErrandIs != ErrandState.Back || Player.m_localPlayer == null || s.Carrier != Player.m_localPlayer.GetPlayerID()) return $"They're waiting for {e.Thing}";
                    can = true;
                    return Key($"Hand over {e.Thing}") + $"\nAnother {Left(s.ErrandEnds)}";
                case ErrandKind.Guard:
                    if (s.ErrandIs == ErrandState.Back) return s.ErrandEnds > World.Now ? $"Hold on for another {Left(s.ErrandEnds)}" : $"{s.ErrandFoes.Count} left to drive off";
                    can = true;
                    return Key("Stand guard here");
            }
            return "";
        }

        private static string Left(double until) => $"{Mathf.Max(0, Mathf.CeilToInt((float)(until - World.Now)))} seconds";

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || user != Player.m_localPlayer || !Errand(out VillageMarker m, out ErrandDef e)) return false;
            string words = Words(m, e, out bool can);
            if (!can) { user.Message(MessageHud.MessageType.Center, words); return true; }
            m.Act("reach", $"{No}:{Point}");
            string say = e.Kind == ErrandKind.Stolen ? $"You have {e.Thing}. Bring it back to {m.Def.Name}"
                : e.Kind == ErrandKind.Guard ? "Stay close. They're coming"
                : e.Kind == ErrandKind.Search && m.State.ErrandGot.Count + 1 < m.State.ErrandPoints.Count ? $"{m.State.ErrandGot.Count + 1} of {m.State.ErrandPoints.Count}" : "";
            if (say.Length > 0) user.Message(MessageHud.MessageType.Center, say);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }

    /// <summary>
    /// What the player on this game notices of an errand with a clock while they're out there: how much time is left, and that they
    /// can't run with something that spills. Told to the village's game; what comes of it is decided there.
    /// </summary>
    internal static class OnTheWay
    {
        private static float s_next, s_ran;
        private static int s_told;

        public static void Tick()
        {
            Player p = Player.m_localPlayer;
            if (p == null || Time.time < s_next) return;
            const float step = 0.2f;
            s_next = Time.time + step;
            bool carries = false;
            foreach (VillageMarker m in VillageMarker.All)
            {
                if (!m || m.Def == null || m.State == null || m.State.ErrandIs != ErrandState.Back) continue;
                ErrandDef e = VillageRules.ErrandOf(m.Def, m.State);
                if (e == null) continue;
                bool mine = e.Kind == ErrandKind.Deliver && m.State.Carrier == p.GetPlayerID();
                bool guard = e.Kind == ErrandKind.Guard && Utils.DistanceXZ(p.transform.position, new Vector3(m.State.ErrandX, 0f, m.State.ErrandZ)) < 40f;
                if (!mine && !guard) continue;
                int left = Mathf.Max(0, Mathf.CeilToInt((float)(m.State.ErrandEnds - World.Now)));
                if (left != s_told && left > 0 && (left % 15 == 0 || left <= 5))
                {
                    s_told = left;
                    p.Message(MessageHud.MessageType.TopLeft, guard ? $"{left} seconds to go" : $"{left} seconds left for {e.Thing}");
                }
                if (!mine) continue;
                carries = true;
                if (!p.IsRunning() && !p.IsSwimming()) { s_ran = Mathf.Max(0f, s_ran - step); continue; }
                s_ran += step;
                if (s_ran > 1.4f)
                {
                    s_ran = 0f;
                    m.Act("spill", m.State.ErrandNo.ToString());
                    p.Message(MessageHud.MessageType.Center, $"There goes {e.Thing}. They'll have another for you in the village");
                }
                else if (s_ran > step * 1.5f && s_ran <= step * 2.5f) p.Message(MessageHud.MessageType.Center, "Careful! Don't run with that");
            }
            if (!carries) s_ran = 0f;
        }
    }
}
