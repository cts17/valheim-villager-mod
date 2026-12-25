using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager who fell walks back to their tombstone, once they're back, and takes their things.
    ///
    /// Every villager gets an id that survives death (vlg_uid). Their tombstone is marked with it, and the death record
    /// carries it and where they fell, so the villager who comes back knows which tombstone is theirs and where it is.
    /// A follower goes when the tombstone is within ReclaimFollowRange of you; a worker goes when it's within
    /// ReclaimHomeRange of their settlement (not at night). Further away, the hover says how far, so you can take them.
    /// Anything that doesn't fit in their pack stays in the tombstone, and you can still loot it yourself.
    /// One raised at their tombstone (GraveMark) doesn't walk: they stand up with their things, dressed and fed (TakeAtOnce).
    /// </summary>
    internal static class TombReclaim
    {
        internal static readonly int K_Uid = "vlg_uid".GetStableHashCode();           // on villagers and their packs
        internal static readonly int K_TombUid = "vlg_tombuid".GetStableHashCode();   // on a villager's tombstone
        private static readonly int K_TombVillager = "vlg_tombvlg".GetStableHashCode(); // on a villager's tombstone: 1
        private static readonly int K_Pending = "vlg_tomb".GetStableHashCode();       // on the villager: 1 = a tombstone to get back
        private static readonly int K_Pos = "vlg_tombpos".GetStableHashCode();
        private static readonly int K_Retry = "vlg_tombretry".GetStableHashCode();    // game time (s) before trying again after giving up

        internal static readonly int K_AtOnce = "vlg_tombnow".GetStableHashCode();  // on the villager: 1 = raised at it, takes their things where they stand

        internal const float GiveUpSeconds = 120f;
        private const float WaitingRange = 10f;

        internal static long EnsureUid(ZDO z)
        {
            if (z == null) return 0L;
            long u = z.GetLong(K_Uid, 0L);
            if (u != 0L) return u;
            u = ((long)Random.Range(1, int.MaxValue) << 31) ^ Random.Range(1, int.MaxValue);
            z.Set(K_Uid, u);
            return u;
        }

        internal static void Tag(GameObject tomb, long uid)
        {
            if (tomb == null) return;
            ZNetView nv = tomb.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return;
            nv.GetZDO().Set(K_TombVillager, 1);
            if (uid != 0L) nv.GetZDO().Set(K_TombUid, uid);
        }

        /// <summary>A villager's tombstone (it carries your player id as its owner, so the game would treat it as yours).</summary>
        internal static bool IsVillagers(TombStone t)
        {
            ZNetView nv = t != null ? t.GetComponent<ZNetView>() : null;
            if (nv == null || !nv.IsValid()) return false;
            ZDO z = nv.GetZDO();
            return z.GetInt(K_TombVillager, 0) == 1 || z.GetLong(K_TombUid, 0L) != 0L;
        }

        /// <summary>The lasting id of the villager whose tombstone this is, or 0.</summary>
        internal static long UidOf(TombStone t)
        {
            ZNetView nv = t != null ? t.GetComponent<ZNetView>() : null;
            return nv != null && nv.IsValid() ? nv.GetZDO().GetLong(K_TombUid, 0L) : 0L;
        }

        private static readonly HashSet<long> s_standing = new HashSet<long>();
        private static float s_standingAt = -100f;

        /// <summary>This villager's tombstone is loaded on this game. One look round for everyone who asks, at most every 2 s.</summary>
        internal static bool Stands(long uid)
        {
            if (uid == 0L) return false;
            if (Time.time >= s_standingAt + 2f || Time.time < s_standingAt)
            {
                s_standingAt = Time.time;
                s_standing.Clear();
                foreach (TombStone t in Object.FindObjectsByType<TombStone>(FindObjectsSortMode.None)) s_standing.Add(UidOf(t));
            }
            return s_standing.Contains(uid);
        }

        internal static void Remember(ZDO z, Vector3 pos)
        {
            z.Set(K_Pending, 1);
            z.Set(K_Pos, pos);
            z.Set(K_Retry, 0L);
        }

        public static bool Pending(Villager v) => v.IsValid && v.Zdo.GetInt(K_Pending, 0) == 1;
        public static Vector3 Pos(Villager v) => v.Zdo.GetVec3(K_Pos, v.transform.position);

        internal static void Clear(Villager v) => v.Zdo.Set(K_Pending, 0);

        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

        /// <summary>Close enough to go now (and not resting after giving up).</summary>
        public static bool InReach(Villager v)
        {
            if (!VillagerConfig.ReclaimTombstone.Value || !Pending(v)) return false;
            if (Now < v.Zdo.GetLong(K_Retry, 0L)) return false;
            Vector3 pos = Pos(v);
            if (v.CurrentMode == Villager.Mode.Follow)
            {
                Player owner = v.FindOwnerPlayer();
                return Geo.FlatDist(owner ? owner.transform.position : v.transform.position, pos) <= VillagerConfig.ReclaimFollowRange.Value;
            }
            if (v.CurrentMode == Villager.Mode.Wait) return Geo.FlatDist(v.transform.position, pos) <= WaitingRange; // raised beside it
            if (v.CurrentMode == Villager.Mode.Work)
                return v.HasHome && Geo.FlatDist(v.HomePos, pos) <= VillagerConfig.ReclaimHomeRange.Value;
            return false;
        }

        /// <summary>A hover line for the villager's owner.</summary>
        public static string HoverLine(Villager v)
        {
            if (!VillagerConfig.ReclaimTombstone.Value || !Pending(v)) return "";
            float d = Geo.FlatDist(v.transform.position, Pos(v));
            if (InReach(v)) return $"\n<color=#bbbbbb>Getting their things back from their tombstone ({d:0} m)</color>";
            if (Now < v.Zdo.GetLong(K_Retry, 0L)) return $"\n<color=#ffcc66>Couldn't reach their tombstone ({d:0} m away); they'll try again later</color>";
            string how = v.CurrentMode == Villager.Mode.Work && v.HasHome
                ? $"more than {VillagerConfig.ReclaimHomeRange.Value:0} m from the settlement; take them there as a follower"
                : $"take them within {VillagerConfig.ReclaimFollowRange.Value:0} m of it";
            return $"\n<color=#ffcc66>Their tombstone is {d:0} m away ({how})</color>";
        }

        /// <summary>The villager's tombstone, if it's loaded within radius of pos.</summary>
        public static TombStone Find(Villager v, Vector3 pos, float radius)
        {
            long uid = v.Zdo.GetLong(K_Uid, 0L);
            TombStone best = null;
            float bestD = radius;
            foreach (TombStone t in Object.FindObjectsByType<TombStone>(FindObjectsSortMode.None)) // the newer Unity call
            {
                if (t == null) continue;
                ZNetView nv = t.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;
                ZDO z = nv.GetZDO();
                long tag = z.GetLong(K_TombUid, 0L);
                if (tag == 0L || tag != uid) continue;
                float d = Vector3.Distance(t.transform.position, pos);
                if (d <= bestD) { bestD = d; best = t; }
            }
            return best;
        }

        /// <summary>Moves what fits from the tombstone into the villager's pack. True when done (whatever the result).</summary>
        public static bool Take(Villager v, TombStone t)
        {
            Container c = t.GetComponent<Container>();
            if (c == null || c.GetInventory() == null) { Gone(v); return true; }
            if (c.IsInUse() || ChestUtil.OpenElsewhere(c))
            {
                v.SetStatus("waiting, someone has my tombstone open");
                return false;
            }
            if (!c.m_nview.IsOwner()) c.m_nview.ClaimOwnership();
            if (!c.m_nview.IsOwner()) return false;

            Inventory from = c.GetInventory();
            Inventory pack = v.Pack;
            int left = Move(from, pack);
            v.EquipBest(); // what they wear leaves the pack rows for its gear cells
            if (left > 0) // room now for what they were carrying besides
            {
                left = Move(from, pack);
                v.EquipBest();
            }
            v.m_food.Tick(0f); // eats now, and the health it gives counts at once
            Clear(v);
            v.SetStatus("");
            Net.Tell(v.OwnerId, left == 0
                ? $"{v.VName} got their things back from their tombstone"
                : $"{v.VName} took back what fit in their pack; {left} stack{(left == 1 ? " is" : "s are")} still in their tombstone");
            return true;
        }

        /// <summary>Moves what fits, gear first. Returns how many stacks didn't.</summary>
        private static int Move(Inventory from, Inventory pack)
        {
            int left = 0;
            foreach (ItemDrop.ItemData it in from.GetAllItems().OrderByDescending(i => i.IsEquipable()).ToList())
            {
                ItemDrop.ItemData copy = it.Clone();
                copy.m_equipped = false;
                if (pack.CanAddItem(copy) && pack.AddItem(copy)) from.RemoveItem(it);
                else left++;
            }
            return left;
        }

        /// <summary>
        /// Raised at their tombstone: takes their things from it where they stand. True when there's nothing more to do
        /// here; false to ask again in a moment (it isn't loaded on this game yet, or someone has it open).
        /// </summary>
        internal static bool TakeAtOnce(Villager v, ref float missing, float dt)
        {
            if (v.m_humanoid.IsDead() || !Pending(v)) { v.Zdo.Set(K_AtOnce, 0); return true; }
            if (!v.HasPackLink || !v.PackReady || v.IsDown) return false;
            TombStone t = Find(v, Pos(v), 25f);
            if (t == null)
            {
                missing += dt;
                if (missing < 10f) return false;
                v.Zdo.Set(K_AtOnce, 0); // emptied, most likely: they look for it on foot, as after any death
                return true;
            }
            if (!Take(v, t)) return false;
            v.Zdo.Set(K_AtOnce, 0);
            return true;
        }

        /// <summary>At the spot and no tombstone: someone emptied it, or it was never made.</summary>
        public static void Gone(Villager v)
        {
            Clear(v);
            Net.Tell(v.OwnerId, $"{v.VName} found their tombstone already emptied");
        }

        public static void GiveUp(Villager v)
        {
            v.Zdo.Set(K_Retry, (long)Now + 300L);
            Net.Tell(v.OwnerId, $"{v.VName} couldn't reach their tombstone and will try again later");
        }
    }

    /// <summary>
    /// Emptying a villager's tombstone gives no one Corpse Run. The game gives it to the player whose id the tombstone
    /// carries, and a villager's carries yours, so it would be yours whoever emptied it.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(TombStone), "GiveBoost")]
    internal static class NoBoostFromVillagerTomb
    {
        private static bool Prefix(TombStone __instance) => !TombReclaim.IsVillagers(__instance);
    }

    /// <summary>Walking back to the tombstone and taking their things (see TombReclaim).</summary>
    internal class TombLayer : BrainLayer
    {
        public TombLayer(Villager v) : base(v) { }
        public override string Name => "tombstone";

        private float m_trip, m_search, m_missing;
        private TombStone m_tomb;

        public override bool Wants()
        {
            if (V.CurrentMode == Villager.Mode.Wild) return false;
            if (!V.PackReady || V.IsDown || V.m_humanoid.IsDead()) return false;
            if (Orders.GatherActive(V, out _)) return false;
            if (V.CurrentMode == Villager.Mode.Work && Routine.IsSleepTime(V)) return false;
            return TombReclaim.InReach(V) && !BardJob.OnStage(V); // it keeps till the music is over
        }

        public override bool Tick(float dt)
        {
            m_trip += dt;
            Vector3 spot = m_tomb ? m_tomb.transform.position : TombReclaim.Pos(V);
            Vector3 me = V.transform.position;
            float d = Vector3.Distance(me, spot);

            // Once within 25 m the tombstone is loaded if it's there: look for it once a second.
            if (d < 25f && m_tomb == null)
            {
                m_search -= dt;
                if (m_search <= 0f)
                {
                    m_search = 1f;
                    m_tomb = TombReclaim.Find(V, TombReclaim.Pos(V), 15f);
                    if (m_tomb == null)
                    {
                        m_missing += 1f;
                        if (m_missing >= 5f) { TombReclaim.Gone(V); return false; }
                    }
                }
            }

            if (m_tomb != null && d <= 2.5f)
            {
                V.StopMoving();
                V.SetStatus("taking my things back from my tombstone");
                if (TombReclaim.Take(V, m_tomb)) m_tomb = null;
                return false;
            }
            if (m_trip > TombReclaim.GiveUpSeconds)
            {
                TombReclaim.GiveUp(V);
                return false;
            }
            if (V.CurrentMode == Villager.Mode.Work) V.SetStatus("going to my tombstone to get my things back");
            V.MoveTo(spot, m_tomb != null ? 2f : 1.5f, dt);
            return false;
        }

        public override void Leave()
        {
            V.StopMoving();
            m_trip = 0f;
            m_search = 0f;
            m_missing = 0f;
            m_tomb = null;
        }
    }
}
