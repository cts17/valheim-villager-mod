using System;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The tax collector (TaxCollector, with SpringTax on): walks in once a spring's bill is there, waits by the stone, and goes
    /// once it's paid or summer comes. Talking to them opens the Year page, where it's paid; the page works just as well without
    /// them. The bill is Tax's business: when a collector is killed or can't get there, nothing about it changes, and no other
    /// comes that spring.
    ///
    /// They're a resident (see Residents) of a village of our own, whose slots are the stones they were sent to: so they can't be
    /// hired, aren't counted among a settlement's people, and need nothing from it.
    /// </summary>
    internal static class Collector
    {
        internal const string Village = "vlg_collector";
        private const float Every = 5f, Stay = 300f; // seconds; told to stay again well before it's over
        private static float s_at;

        internal static void ResetWorld() { s_at = 0f; }

        internal static bool Is(Villager v) => v != null && v.IsResident && v.Zdo.GetString(Residents.K_Village, "") == Village;

        /// <summary>By where it stands: the game gives everything a new id each time a world is loaded.</summary>
        private static string SlotOf(SettlementBanner b)
        {
            Vector3 p = b.transform.position;
            return $"{Mathf.RoundToInt(p.x)}_{Mathf.RoundToInt(p.y)}_{Mathf.RoundToInt(p.z)}";
        }

        internal static SettlementBanner StoneOf(Villager v)
        {
            string slot = v.Zdo.GetString(Residents.K_Slot, "");
            return SettlementBanner.All.FirstOrDefault(b => b && b.NView != null && b.NView.IsValid() && SlotOf(b) == slot);
        }

        /// <summary>There's something for one to wait for here.</summary>
        private static bool Due(SettlementBanner b) =>
            Tax.On(out YearRules.Now now) && VillagerConfig.TaxCollector.Value && now.Season == YearRules.Spring && Tax.BookOf(b) is TaxRules.Book k && k.Open && k.Left > 0;

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + Every;
            if (ZNet.instance == null || ZNetScene.instance == null || EnvMan.instance == null) return;
            foreach (Villager v in Villager.Instances.ToArray()) // those here see to it that they stay or go, also with the tax turned off
            {
                if (!v || !v.IsRunHere || !Is(v) || v.IsDown || v.IsLeaving) continue;
                try { See(v); }
                catch (Exception e) { VLog.Once("collector", "Couldn't look after a tax collector: " + e.Message); }
            }
        }

        private static void See(Villager v)
        {
            SettlementBanner b = StoneOf(v);
            if (b == null)
            {
                v.m_collectorMisses = Net.AreaLoaded(v.ResidentHome, 8f) ? v.m_collectorMisses + 1 : 0; // the stone is gone, once all round it is here
                if (v.m_collectorMisses >= 3) v.StartLeaving();
                return;
            }
            // just loaded, or the Seasons mod can't say: they wait a while for it
            if (Tax.Wanted && VillagerConfig.TaxCollector.Value && !Tax.On(out _) && ++v.m_collectorMisses < 60) return;
            v.m_collectorMisses = 0;
            if (Due(b))
            {
                Residents.Work(Village, v.Zdo.GetString(Residents.K_Slot, ""), v.ResidentHome, b.transform.position, "", 0f, Stay);
                return;
            }
            Speech.Say(v, Tax.BookOf(b).Settled ? "Every coin of it. Until next spring, then." : "Nothing more for me here. Good day to you.");
            v.StartLeaving();
        }

        /// <summary>
        /// From the tax's own look, on the stone's game with one of its people in the world: sends one, by day, once a spring. True
        /// when this spring has had its collector.
        /// </summary>
        internal static bool Send(SettlementBanner b)
        {
            if (!VillagerConfig.TaxCollector.Value) return false;
            float day = Routine.DayFraction();
            if (day < 0.3f || day > 0.65f) return false; // time to get there before dark
            string slot = SlotOf(b);
            Vector3 stone = b.transform.position;
            if (Residents.Slots(Village, stone, b.Range + 60f).Contains(slot)) return true; // last year's, or sent by a game that left at once
            if (!Newcomers.AtEdge(stone, out Vector3 at)) return false; // nowhere to come from just now
            Vector3 spot = SpotBy(stone, at);
            GameObject go = Residents.Make(Village, slot, Residents.Plain, at, 2f, Newcomers.PickTier(b.NView.GetZDO()), "");
            Villager v = go != null ? go.GetComponent<Villager>() : null;
            if (v == null) return false;
            v.Zdo.Set(Residents.K_Home, spot); // made at the edge; this is where they're going
            Year.Tell(b, $"{b.NameOr("Settlement")}: the tax collector is here for {Tax.BookOf(b).Left} coins", false);
            return true;
        }

        /// <summary>A few metres from the stone, on the side they come from where the ground is level enough.</summary>
        private static Vector3 SpotBy(Vector3 stone, Vector3 from)
        {
            Vector3 d = from - stone; d.y = 0f;
            d = d.sqrMagnitude < 0.01f ? Vector3.forward : d.normalized;
            foreach (float turn in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f })
            {
                Vector3 p = stone + Quaternion.Euler(0f, turn, 0f) * d * 4f;
                if (Floors.Down(new Vector3(p.x, stone.y, p.z), 1.5f, 2.5f, out RaycastHit floor) && Floors.Room(floor.point)) return floor.point;
            }
            return stone + d * 4f;
        }

        /// <summary>E on them, on your game.</summary>
        internal static bool Talk(Villager v, Player p)
        {
            SettlementBanner b = StoneOf(v);
            if (b == null || v.IsLeaving || !Due(b)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} is leaving"); return true; }
            if (!Tax.MayPay(p, b)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} is here for {b.NameOr("the settlement")}'s tax"); return true; }
            SettlementPanel.OpenYear(b);
            return true;
        }

        internal static string About(Villager v)
        {
            SettlementBanner b = v.IsLeaving ? null : StoneOf(v);
            return b != null && Due(b) ? $"{Tax.BookOf(b).Left} coins to pay" : "Leaving";
        }
    }
}
