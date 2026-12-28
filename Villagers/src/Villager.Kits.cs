using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A gear kit for each fighting role. In the villager panel each role (Melee, Tank,
    /// Archer, Mage, Healer) has a small icon: click it to save the villager's gear picks as that role's kit. Switching to a
    /// role (panel or wheel) that has a kit takes its picks, and the villager goes to the settlement's chests: first they
    /// put back the pieces the old role picked that the new one doesn't, then they fetch the new kit's pieces they don't
    /// carry. A piece in no chest (another villager wears it, or it's gone) is listed as missing in the panel. Chests kept
    /// for a player are never taken from (they aren't the settlement's).
    ///
    /// Kits are per villager (vlg_kit0..4: the ten gear picks joined by ;), kept through death. vlg_kit_short: what was
    /// missing at the last switch.
    /// </summary>
    public partial class Villager
    {
        internal const string SaveKitRpc = "VLG_SaveKit", FetchRpc = "VLG_FetchPick";
        internal static string KitKey(int role) => "vlg_kit" + role;
        internal static readonly int K_KitShort = "vlg_kit_short".GetStableHashCode();

        private float m_kitUntil;
        private readonly List<string> m_kitBack = new List<string>(), m_kitFetch = new List<string>(), m_kitShort = new List<string>();
        private Container m_kitChest;
        private Vector3? m_kitSpot;
        private bool m_kitLooked;
        private string m_kitItem;
        private bool m_kitPutting;

        /// <summary>A role's kit: ten picks ("" for Auto), or null when none is saved.</summary>
        internal string[] Kit(int role)
        {
            if (!IsValid || role < 0 || role >= CombatRole.Count) return null;
            string s = Zdo.GetString(KitKey(role), "");
            if (s.Length == 0) return null;
            string[] f = s.Split(';');
            if (f.Length != GearLocks.Count) return null;
            return f;
        }

        internal bool KitBusy => m_kitUntil > 0f;

        internal string KitShort => IsValid ? Zdo.GetString(K_KitShort, "") : "";

        internal bool RequestSaveKit(Player p, CombatRole.Role r)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return false;
            m_nview.InvokeRPC(SaveKitRpc, (int)r);
            return true;
        }

        /// <summary>A piece you picked that they don't carry: they fetch it from the settlement's chests, as for a kit.</summary>
        internal bool RequestFetch(Player p, string prefab)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild || string.IsNullOrEmpty(prefab)) return false;
            m_nview.InvokeRPC(FetchRpc, prefab);
            return true;
        }

        private void RPC_Fetch(long sender, string prefab)
        {
            if (!m_nview.IsOwner() || string.IsNullOrEmpty(prefab) || ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab(prefab) == null) return;
            if (!m_kitFetch.Contains(prefab)) m_kitFetch.Add(prefab);
            m_kitShort.Clear();
            m_kitUntil = Time.time + 150f;
            Zdo.Set(K_KitShort, "");
        }

        private void RPC_SaveKit(long sender, int role)
        {
            if (!m_nview.IsOwner() || role < 0 || role >= CombatRole.Count) return;
            var picks = new string[GearLocks.Count];
            for (int i = 0; i < picks.Length; i++) picks[i] = GearLocks.Of(this, (GearLocks.Slot)i);
            Zdo.Set(KitKey(role), string.Join(";", picks));
        }

        /// <summary>From the role RPC, on the runner: the new role's kit, if it has one, becomes the gear picks, and the errand starts.</summary>
        private void LoadKit(int role)
        {
            string[] kit = Kit(role);
            if (kit == null) return;
            m_kitBack.Clear(); m_kitFetch.Clear(); m_kitShort.Clear();
            for (int i = 0; i < GearLocks.Count; i++)
            {
                string old = GearLocks.Of(this, (GearLocks.Slot)i);
                string now = kit[i];
                if (now.Length > 0 && ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(now) == null) now = "";
                // the old role's piece goes back where the new kit names another
                if (old.Length > 0 && now.Length > 0 && old != now && !kit.Contains(old)) m_kitBack.Add(old);
                Zdo.Set(GearLocks.Key((GearLocks.Slot)i), now);
                if (now.Length > 0 && !m_kitFetch.Contains(now)) m_kitFetch.Add(now);
            }
            m_packDirty = true;
            m_gearForce = true;
            m_kitUntil = Time.time + 150f;
            m_kitChest = null;
            m_kitItem = null;
            Zdo.Set(K_KitShort, "");
        }

        private bool Carries(string prefab) => Pack.GetAllItems().Any(it => ItemUtil.PrefabName(it) == prefab);

        /// <summary>From the orders layer. True while putting back or fetching a kit.</summary>
        internal bool KitTick(float dt)
        {
            if (m_kitUntil <= 0f) return false;
            if (!IsRunHere || !PackReady || IsDown || CurrentMode == Mode.Wild || Time.time > m_kitUntil || (m_combat != null && m_combat.Target != null))
            {
                FinishKit(Time.time > m_kitUntil ? "ran out of time" : null);
                return false;
            }
            SettlementBanner at = SettlementBanner.FindCovering(transform.position) ?? (HasHome ? SettlementBanner.FindAtHome(HomePos) : null);
            if (at == null) { foreach (string f in m_kitFetch) if (!Carries(f)) m_kitShort.Add(UiKit.ItemName(f)); FinishKit(null); return false; }
            Vector3 c = at.transform.position;
            float r = at.Range;

            if (m_kitItem == null)
            {
                // 1. back: the old role's pieces they no longer pick (once they've taken them off)
                while (m_kitBack.Count > 0)
                {
                    string p = m_kitBack[0];
                    ItemDrop.ItemData it = Pack.GetAllItems().FirstOrDefault(x => ItemUtil.PrefabName(x) == p);
                    if (it == null) { m_kitBack.RemoveAt(0); continue; }
                    if (it.m_equipped) return false; // dressing again first
                    Container chest = ChestUtil.FindChestWithRoom(c, r, Pack, x => ItemUtil.PrefabName(x) == p, transform.position);
                    m_kitBack.RemoveAt(0);
                    if (chest == null) continue; // no room anywhere: they keep it
                    m_kitItem = p; m_kitChest = chest; m_kitPutting = true; m_kitSpot = null; m_kitLooked = false;
                    break;
                }
                // 2. fetch: the new kit's pieces they don't carry
                while (m_kitItem == null && m_kitFetch.Count > 0)
                {
                    string p = m_kitFetch[0];
                    m_kitFetch.RemoveAt(0);
                    if (Carries(p)) continue;
                    Container chest = ChestUtil.FindChestWith(c, r, x => ItemUtil.PrefabName(x) == p, transform.position);
                    if (chest == null) { m_kitShort.Add(UiKit.ItemName(p)); continue; }
                    m_kitItem = p; m_kitChest = chest; m_kitPutting = false; m_kitSpot = null; m_kitLooked = false;
                }
                if (m_kitItem == null) { FinishKit(null); return false; }
            }
            if (!ChestUtil.IsUsableChest(m_kitChest)) { if (!m_kitPutting) m_kitFetch.Add(m_kitItem); m_kitItem = null; return true; }
            string what = m_kitItem;
            SetStatus($"{(m_kitPutting ? "putting back" : "fetching")} {UiKit.ItemName(what)} for the new role");
            if (!ChestWalk.Reach(this, m_kitChest, ref m_kitSpot, ref m_kitLooked, dt)) return true;
            StopMoving();
            if (m_kitPutting) ChestUtil.Deposit(m_kitChest, Pack, x => ItemUtil.PrefabName(x) == what && !x.m_equipped);
            else if (ChestUtil.Take(m_kitChest, Pack, x => ItemUtil.PrefabName(x) == what, 1) <= 0) m_kitShort.Add(UiKit.ItemName(what));
            else { m_packDirty = true; m_gearForce = true; }
            m_kitItem = null;
            m_kitChest = null;
            return true;
        }

        private void FinishKit(string why)
        {
            m_kitUntil = 0f;
            m_kitItem = null;
            m_kitChest = null;
            if (why != null) m_kitShort.Add(why);
            string shortOf = string.Join(", ", m_kitShort.Distinct());
            Zdo.Set(K_KitShort, shortOf);
            m_packDirty = true;
            m_gearForce = true;
            if (shortOf.Length > 0) Net.Tell(OwnerId, $"{VName}'s kit is missing: {shortOf}");
        }
    }
}
