using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>Who lives in a village. Villagers makes and runs them (VillagersLink); the village says who, where, and what they sell.</summary>
    public sealed partial class VillageMarker
    {
        private float m_peopleAt;

        private void PeopleSecond(VillageDef d)
        {
            if (!VillagersLink.Present || Time.time < m_peopleAt || !m_state.Ground || !m_settled) return;
            m_peopleAt = Time.time + 10f;
            if (!AllStands(d) && m_state.Made.Count == 0) return; // the first ones come when there's a village to live in
            List<string> here = VillagersLink.Slots(Id, Centre, 200f);
            if (here == null) return;
            bool twice = false;
            foreach (IGrouping<string, string> s in here.GroupBy(x => x).Where(g => g.Count() > 1)) { twice = true; VillagersLink.Remove(Id, s.Key); }
            if (twice) return;
            // someone who's away, a fisherman without water, or whom the village's file doesn't know any more
            foreach (string slot in here.Where(x => m_state.Away.ContainsKey(x) || (m_state.Shore < 0 && d.Workers.Exists(w => w.Kind == WorkKind.Fish && w.Slot == x)) || !d.AllPeople.Any(p => p.Slot == x)).ToList()) VillagersLink.Remove(Id, slot);

            List<PersonDef> make = VillageRules.ToMake(d, m_state, here, World.Now, World.Day, ModConfig.ReplaceDays.Value, out bool changed);
            if (changed) Save();
            if (AllStands(d))
                foreach (PersonDef p in make)
                    if (VillagersLink.Make(Id, p, HomeOf(p), d.Tier)) Plugin.Log.LogInfo($"{d.Name}: {p.Slot} ({p.Role}) came to live there");

            string goods = VillageRules.ShopList(d, m_state, Pack.Known);
            string offer = ModConfig.TopReward.Value ? VillageRules.OfferSlot(d, m_state, ModConfig.Paths.Value) : "";
            foreach (PersonDef p in VillageRules.People(d, m_state).Where(p => here.Contains(p.Slot)))
                VillagersLink.Keep(Id, p.Slot, HomeOf(p), Feasting ? Mathf.Min(1.5f, p.Range) : p.Range, p.Role == PersonRole.Trader ? goods : "", p.Slot == offer ? 0 : -1);
        }

        /// <summary>Where they live. During a feast: in a ring round the fire in the middle (guards stay at their posts).</summary>
        private Vector3 HomeOf(PersonDef p)
        {
            Vector3 at = Spot(p.X, p.Z);
            if (Feasting && p.Role != PersonRole.Guard)
            {
                P3 seat = VillageRules.Ring(3.2f, 9, 0)[(int)((uint)PartRules.Id(p.Slot) % 9)];
                at = Spot(seat.X, seat.Z);
            }
            // on a floor, if there's one there; not on the roof over it
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 2f, LayerMask.GetMask("piece", "static_solid", "terrain"))) at.y = hit.point.y;
            return at;
        }

        internal int SendPeopleAway()
        {
            List<string> here = VillagersLink.Slots(Id, Centre, 250f);
            if (here == null) return 0;
            int n = here.Count(slot => VillagersLink.Remove(Id, slot));
            m_state.Made.Clear();
            m_state.Gone.Clear();
            Save();
            return n;
        }
    }
}
