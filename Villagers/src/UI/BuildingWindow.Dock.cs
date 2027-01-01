using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A Dock's window is where trips are sent from: a wide one, with the Camps and Ships tabs before the building's own. Any
    /// Dock of a settlement speaks for all of it: its people, chests, carts, and the ships at all its Docks.
    /// </summary>
    internal partial class BuildingWindow
    {
        internal const string Camps = "Camps", Ships = "Ships";

        private SettlementBanner m_banner; // the stone that covers the sign
        private readonly Dictionary<string, string> m_groups = new Dictionary<string, string>();

        private bool m_trips; // opened as a Dock's: wide, with its two tabs more

        protected override bool Wide => m_trips;
        protected override float Every => m_trips ? 1f : 0.5f;

        /// <summary>Made a Dock, or no longer one: the other shape of window.</summary>
        protected override void Tick(Player p)
        {
            if (HasTrips(m_sign) != m_trips) { Open(m_sign, Main); return; }
            base.Tick(p);
        }

        private static bool HasTrips(RoleSign s) => s != null && s.IsValid && SettlementBanner.FindCovering(s.transform.position) is SettlementBanner b && b
            && (s.CurrentRole == RoleSign.Role.Dock || (Tree.On && s.CurrentRole == RoleSign.Role.Storehouse && Tree.Has(b, TreeRules.Camps)));

        /// <summary>The Dock trips are sent from here: the nearest of this settlement's, or null. With the tech tree a Storage site sends carts too, but no ships.</summary>
        internal static RoleSign DockOf(SettlementBanner b, bool ships = false)
        {
            if (b == null) return null;
            Vector3 from = Me != null ? Me.transform.position : b.transform.position;
            IEnumerable<RoleSign> from2 = ships || !Tree.On ? DockSigns.In(b.transform.position, b.Range) : RoleSign.All.Where(s => s && s.IsValid && Vector3.Distance(s.transform.position, b.transform.position) <= b.Range + 5f);
            return from2.Where(HasTrips).Where(s => SettlementBanner.FindCovering(s.transform.position) == b)
                .OrderBy(s => s.CurrentRole == RoleSign.Role.Dock ? 0 : 1).ThenBy(s => (s.transform.position - from).sqrMagnitude).FirstOrDefault();
        }

        /// <summary>At this Dock, on its Camps or Ships tab. pick: the camp, or the place a ship goes. False when it may not be used.</summary>
        internal static bool OpenTrips(RoleSign dock, string tab, string pick = null)
        {
            if (!HasTrips(dock) || !PrivateArea.CheckAccess(dock.transform.position) || !Open(dock, tab) || Shown == null) return false;
            if (pick == null) return true;
            if (tab == Ships) Shown.Group = pick;
            else Shown.Pick = pick;
            Shown.Redraw();
            return true;
        }

        /// <summary>At this Dock, with a trip to this camp filled in. Nobody leaves until it's sent.</summary>
        internal static bool OpenPlan(RoleSign dock, string camp, int kind, bool crypt, int days)
        {
            if (!OpenTrips(dock, Camps, camp)) return false;
            Shown.FreshTrip();
            Shown.m_tripKind = kind;
            Shown.m_tripCrypt = crypt;
            Shown.m_tripDays = days;
            Shown.Redraw();
            return true;
        }

        // ---------- groups at the left, as in the settlement's window ----------

        private string Group
        {
            get => m_groups.TryGetValue(m_tab, out string s) ? s : m_tab == Camps ? "all" : "";
            set => m_groups[m_tab] = value;
        }

        private void Tag(Page page, string id, string name, string count = "", bool hot = false) =>
            page.Left.Tag(name, count, Group == id, () => { if (Group != id) { Group = id; Pick = null; } }, hot);

        private static string N(int n) => n > 0 ? n.ToString() : "";

        /// <summary>Keeps the pick on something that's there: the one picked, or else the first.</summary>
        private T Picked<T>(List<T> there, Func<T, string> id) where T : class
        {
            T at = there.Find(x => id(x) == Pick);
            if (at == null && there.Count > 0) at = there[0];
            Pick = at != null ? id(at) : null;
            return at;
        }

        // ---------- the settlement ----------

        private Vector3 Center => m_banner.transform.position;
        private float Radius => m_banner.Range;
        private Settlement Place => Settlement.For(Center, Radius);

        private List<Villager> Residents() => Villager.Instances
            .Where(v => v && v.IsValid && v.CurrentMode != Villager.Mode.Wild && v.HasHome && Vector3.Distance(v.HomePos, Center) < 3f)
            .OrderBy(v => v.VName).ToList();

        /// <summary>May you use what belongs to the settlement? Says why not.</summary>
        private bool Allowed()
        {
            if (m_banner == null) return false;
            if (PrivateArea.CheckAccess(m_banner.transform.position, 0f, true, false)) return true;
            Say(Ward);
            return false;
        }
    }
}
