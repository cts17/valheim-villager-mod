using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Raising a fallen villager where they fell. Every fallen villager leaves an unseen marker with their record
    /// there (Respawner's spirit); this is what makes it something you can walk up to.
    ///
    /// While their tombstone stands, Shift+E on it opens the grave's window (E still takes their things). Without one, because
    /// they had nothing on them or it's been emptied, a gravestone of our own shows at the spot, and E on that opens it. It has a price of its own
    /// (TombRaiseCost). Any player may pay. The server decides, so of two who pay at once the
    /// second gets their coins back; see Respawner and RaiseRules for where they stand up.
    /// </summary>
    internal class GraveMark : MonoBehaviour, Hoverable, Interactable
    {
        private static readonly List<GraveMark> s_all = new List<GraveMark>();

        private ZNetView m_nview;
        private GameObject m_stone;     // our own gravestone, once it was needed
        private float m_lookAt, m_since, m_askedAt = -100f;
        private string m_read;
        private DeathRecord m_rec;

        private static bool On => VillagerConfig.PaidRaising.Value && VillagerConfig.RaiseAtTombstone.Value;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_since = Time.time;
            m_lookAt = Time.time + 1f;
            if (Valid) s_all.Add(this);
        }

        private void OnDestroy() => s_all.Remove(this);

        private bool Valid => m_nview != null && m_nview.IsValid();

        /// <summary>Still waiting to be raised (nobody has paid, and no Priest has).</summary>
        internal bool Open => this && On && Waiting && Rec != null;

        private bool Waiting => Valid && m_nview.GetZDO().GetBool(Respawner.K_Wait, false) && !m_nview.GetZDO().GetBool(Respawner.K_Raised, false);

        internal DeathRecord Rec
        {
            get
            {
                string s = Valid ? m_nview.GetZDO().GetString(Respawner.K_Record, "") : "";
                if (s != m_read) { m_read = s; m_rec = DeathRecord.Parse(s); }
                return m_rec;
            }
        }

        /// <summary>The marker that belongs to a villager's tombstone, while they can be raised at it; else null.</summary>
        internal static GraveMark For(TombStone t)
        {
            long uid = On ? TombReclaim.UidOf(t) : 0L;
            if (uid == 0L) return null;
            foreach (GraveMark m in s_all) if (m && m.Waiting && m.Rec != null && m.Rec.Uid == uid) return m;
            return null;
        }

        /// <summary>"[E] Raise for 450 coins", for a hover.</summary>
        internal string Line(string keys)
        {
            DeathRecord rec = Rec;
            if (rec == null) return "";
            Player p = Player.m_localPlayer;
            string whose = p != null && rec.OwnerId != p.GetPlayerID() ? $"\n<color={KitLook.HexSoft}>Owner: {rec.OwnerName}</color>" : "";
            return $"{whose}\n[<color=yellow><b>{keys}</b></color>] Raise for {Respawner.TombCost} coins";
        }

        /// <summary>Pays, on the game of whoever does.</summary>
        internal void Pay(Player p)
        {
            if (p == null || !On || !Waiting || Rec == null || Time.time < m_askedAt + 5f) return; // asked: the server's answer is on its way
            if (Respawner.AskRaiseHere(p, m_nview.GetZDO().m_uid, Rec)) m_askedAt = Time.time;
        }

        // ---------- a gravestone of our own ----------

        private void Update()
        {
            if (Time.time < m_lookAt) return;
            m_lookAt = Time.time + 2f;
            DeathRecord rec = On && Waiting ? Rec : null;
            // their pack can take a while to become a tombstone (open on another game), and a place loads bit by bit
            bool show = rec != null && Time.time - m_since > (rec.HasTomb ? 25f : 3f) && !TombReclaim.Stands(rec.Uid);
            if (show && m_stone == null) m_stone = Build();
            if (m_stone != null && m_stone.activeSelf != show) m_stone.SetActive(show);
        }

        /// <summary>The look of the game's tombstone, copied from its prefab, on the ground below where they fell (or afloat).</summary>
        private GameObject Build()
        {
            GameObject from = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("Player_tombstone") : null;
            if (from == null) return null;
            Vector3 at = transform.position;
            if (Physics.Raycast(at + Vector3.up, Vector3.down, out RaycastHit hit, 60f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) at = hit.point;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            if (at.y < water - 0.5f) at.y = water - 0.3f;

            var go = new GameObject("vlg_grave") { layer = LayerMask.NameToLayer("piece_nonsolid") }; // aimed at, but nobody bumps into it
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            Transform root = from.transform;
            LODGroup lod = from.GetComponentInChildren<LODGroup>(true);
            var near = new HashSet<Renderer>(lod != null && lod.lodCount > 0 ? lod.GetLODs()[0].renderers : new Renderer[0]);
            foreach (MeshRenderer r in from.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || !r.enabled || (near.Count > 0 && !near.Contains(r))) continue;
                var part = new GameObject(r.name);
                part.transform.SetParent(go.transform, false);
                part.transform.localPosition = root.InverseTransformPoint(r.transform.position);
                part.transform.localRotation = Quaternion.Inverse(root.rotation) * r.transform.rotation;
                part.transform.localScale = r.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.6f, 0f);
            box.size = new Vector3(1f, 1.2f, 0.8f);
            return go;
        }

        public string GetHoverText()
        {
            if (!On || !Waiting || Rec == null) return "";
            return Localization.instance.Localize($"{Rec.Name}'s grave\n<color={KitLook.HexSoft}>{GraveWindow.JobOf(Rec)}</color>" + Line("$KEY_Use"));
        }

        public string GetHoverName() => Rec != null ? Rec.Name : "";

        // Required by Hoverable in current Valheim: extra height for the hover text.
        public float GetHoverOffset() => 0f;

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || user != Player.m_localPlayer) return false;
            return GraveWindow.Open(this, null);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }

    /// <summary>A villager's tombstone says what raising them there costs.</summary>
    [HarmonyPatch(typeof(TombStone), "GetHoverText")]
    internal static class TombStone_Hover_Raise
    {
        private static void Postfix(TombStone __instance, ref string __result)
        {
            if (string.IsNullOrEmpty(__result)) return;
            GraveMark m = GraveMark.For(__instance);
            if (m != null) __result += Localization.instance.Localize(m.Line("$KEY_AltPlace + $KEY_Use"));
        }
    }

    /// <summary>Shift+E on it opens the grave's window; E takes their things, as on any tombstone.</summary>
    [HarmonyPatch(typeof(TombStone), "Interact")]
    internal static class TombStone_Interact_Raise
    {
        // positional: who, hold, alt
        private static bool Prefix(TombStone __instance, Humanoid __0, bool __1, bool __2, ref bool __result)
        {
            if (__1 || !__2 || __0 != Player.m_localPlayer) return true;
            GraveMark m = GraveMark.For(__instance);
            if (m == null || !GraveWindow.Open(m, __instance)) return true;
            __result = true;
            return false;
        }
    }
}
