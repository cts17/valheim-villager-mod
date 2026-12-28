using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Pick a bed or a seat for a villager, or a pickup chest for a building, from a list. "I will walk up to one" does
    /// it the other way: the next E on one in the world.
    /// </summary>
    internal class PlacePicker : KitWindow<PlacePicker>
    {
        private enum What { Bed, Seat, Chest }

        private What m_what;
        private Villager m_v;
        private RoleSign m_sign;
        private string m_pick;
        private List<Component> m_there;
        private float m_lookAt;

        private static Player Me => Player.m_localPlayer;

        public static bool Bed(Villager v) => Open(What.Bed, v, null);
        public static bool Seat(Villager v) => Open(What.Seat, v, null);
        public static bool Chest(RoleSign s) => s != null && PrivateArea.CheckAccess(s.transform.position) && Open(What.Chest, null, s);

        private static bool Open(What what, Villager v, RoleSign s) =>
            Open("VLG_PlacePicker", "list of places", false, w => { w.m_what = what; w.m_v = v; w.m_sign = s; }) != null;

        protected override bool StillWanted(Player p) => m_what == What.Chest ? m_sign != null && m_sign.IsValid : m_v != null && m_v.IsValid && m_v.IsMine(p);

        private string N => m_v.VName;

        protected override void Describe(Page page)
        {
            Vector3 center = m_what == What.Chest ? m_sign.transform.position : m_v.HasHome ? m_v.HomePos : m_v.transform.position;
            SettlementBanner stone = SettlementBanner.FindCovering(center);
            if (m_there == null || Time.unscaledTime >= m_lookAt)
            {
                m_lookAt = Time.unscaledTime + 3f;
                m_there = Look(stone);
            }
            page.Id = m_what.ToString();
            page.Icon = VillagerIcons.Find(m_what == What.Bed ? VillagerIcons.Bed : m_what == What.Seat ? VillagerIcons.Wait : "piece:piece_chest_wood");
            page.Title = m_what == What.Bed ? $"{N}'s bed" : m_what == What.Seat ? $"{N}'s seat" : "Pickup chest";
            page.Sub = m_what == What.Bed ? $"Now: {VillagerPanel.SleepsAt(m_v)}" : m_what == What.Seat ? "" : SettlementPanel.NameOf(m_sign);

            List<Component> there = m_there.Where(c => c != null).ToList();
            Component at = there.Find(c => Id(c) == m_pick) ?? there.Find(Mine) ?? there.Find(c => Bad(c).Length == 0) ?? there.FirstOrDefault();
            m_pick = at != null ? Id(at) : null;
            page.PickId = m_pick ?? "";
            foreach (IGrouping<string, Component> g in there.Where(c => Bad(c).Length == 0).GroupBy(Building))
            {
                page.Left.Cap(g.Key);
                Rows(page.Left, g, at);
            }
            List<Component> no = there.Where(c => Bad(c).Length > 0).ToList();
            if (no.Count > 0) { page.Left.Cap("Can't be used"); Rows(page.Left, no, at); }

            Parts b = page.Body, f = page.Foot;
            if (at == null) Nothing(b);
            else Pane(b, f, at, stone);
            if (m_what == What.Bed) f.Small("Walk\nPick one on foot", () => { Villager v = m_v; Close(); Houses.StartMove(Me, v); });
            else if (m_what == What.Seat) f.Small("Walk\nPick one on foot", () => { Villager v = m_v; Close(); Houses.StartMove(Me, v); });
            else f.Small("Walk\nPick one on foot", () => { RoleSign s = m_sign; Close(); Pickup.StartChoosing(s, Me); });
            if (m_what == What.Chest) f.Small("Auto", () => Pickup.Reset(m_sign, Me), Pickup.IsChosen(m_sign));
        }

        private void Nothing(Parts b)
        {
            if (m_what == What.Bed)
            {
                b.Head(VillagerIcons.Find(VillagerIcons.Bed), "No beds yet", "");
                b.Text("Build one, hang a House sign");
            }
            else if (m_what == What.Seat)
            {
                b.Head(VillagerIcons.Find(VillagerIcons.Wait), "No seats yet", "");
                b.Text("Add a seat by the Market sign");
            }
            else
            {
                b.Head(VillagerIcons.Find("piece:piece_chest_wood"), "No chests yet", "");
                b.Text("Build one inside");
            }
        }

        private static string Id(Component c) => c.GetInstanceID().ToString();

        private bool Mine(Component c)
        {
            switch (m_what)
            {
                case What.Bed: return Houses.BedOf(m_v) == c;
                case What.Seat: return Seats.SeatOf(m_v) == c;
                default: return Pickup.ChestOf(m_sign) == c;
            }
        }

        /// <summary>Who has it now, or null.</summary>
        private Villager Owner(Component c) => c is Bed b ? Houses.OwnerOfBed(Houses.IdOf(b)) : c is Chair s ? Seats.OwnerOf(s) : null;

        /// <summary>Why it can't be theirs, or "".</summary>
        private string Bad(Component c)
        {
            if (c is Bed b) return Houses.PlayerOwned(b) ? "A player's" : !Houses.IsBedFor(m_v, b) ? "For its workers" : "";
            if (c is Container k) return ChestUtil.IsChest(k) ? "" : "Private";
            return "";
        }

        private static string Building(Component c)
        {
            RoleSign s = RoleSign.Owning(c.transform.position);
            return s != null ? SettlementPanel.NameOf(s) : "Elsewhere";
        }

        private static string NameOf(Component c)
        {
            Piece p = c.GetComponentInParent<Piece>();
            return p != null ? Loc.Of(p.m_name) : "Place";
        }

        private static Sprite IconOf(Component c)
        {
            Piece p = c.GetComponentInParent<Piece>();
            return p != null ? p.m_icon : null;
        }

        private void Rows(Parts p, IEnumerable<Component> them, Component at)
        {
            foreach (Component x in them)
            {
                Component c = x;
                string bad = Bad(c);
                Villager o = Owner(c);
                Row r = p.Row(IconOf(c), NameOf(c), "", bad.Length > 0 ? bad : Mine(c) ? "Now" : o != null ? o.VName : c is Container ? "" : "Free", c == at, () => m_pick = Id(c));
                r.Grey = bad.Length > 0;
                if (Mine(c)) r.RightColor = KitLook.Good;
            }
        }

        private void Pane(Parts b, Parts f, Component c, SettlementBanner stone)
        {
            string bad = Bad(c);
            Villager o = Owner(c);
            bool mine = Mine(c);
            string where = Me != null ? Roster.Where(new Roster.Entry { Pos = c.transform.position }, Me.transform.position) : "";
            b.Head(IconOf(c), NameOf(c), $"{Building(c)}, {where}");
            switch (m_what)
            {
                case What.Bed:
                    var bed = (Bed)c;
                    b.Fact("Sleeps here", bad == "A player's" ? "A player" : o != null ? o.VName : "Nobody");
                    if (bad.Length > 0 && bad != "A player's") b.Text(UiKit.Col(KitLook.HexBad, "Workers only"));
                    b.More(bad.Length > 0 ? "House, Tavern or workplace only" : !mine && o != null ? $"Moves {o.VName} out" : "Its chest comes with it");
                    b.Fact("Roof", Roofed(bed) ? "Yes" : "No", Roofed(bed) ? KitLook.Good : KitLook.Bad);
                    f.Big("Choose", () => { m_v.RequestBed(Houses.IdOf(bed)); Say("Bed set"); }, !mine && bad.Length == 0);
                    break;
                case What.Seat:
                    b.Fact("Trades here", o != null ? o.VName : "Nobody");
                    f.Big("Choose", () => { m_v.RequestSeat(Houses.IdOf(c)); Say("Seat set"); }, !mine);
                    break;
                default:
                    b.Fact("Pickup chest", mine ? "Yes" : "No");
                    b.More("Finished gear waits here");
                    f.Big("Choose", () => { m_sign.SetLink(Pickup.K_Chest, Houses.IdOf(c)); Say("Pickup chest set"); }, bad.Length == 0 && !(mine && Pickup.IsChosen(m_sign)));
                    break;
            }
            f.Small("Map", () => { Vector3 at = c.transform.position; Close(); Roster.ShowOnMap(at); });
        }

        private static bool Roofed(Bed b)
        {
            try { return Cover.IsUnderRoof(b.GetSpawnPoint()); }
            catch { return true; }
        }

        private static void Say(string s) { Me?.Message(MessageHud.MessageType.Center, s); KitWindows.Changed(); }

        private List<Component> Look(SettlementBanner stone)
        {
            var seen = new HashSet<Component>();
            if (m_what == What.Chest) return Pickup.ChestsIn(m_sign).Where(c => c != null && seen.Add(c)).Cast<Component>().OrderBy(c => Vector3.Distance(c.transform.position, m_sign.transform.position)).ToList();
            if (stone == null) return new List<Component>();
            foreach (Collider col in Scan.Shared(stone.transform.position, stone.Range))
            {
                if (col == null) continue;
                Component c = m_what == What.Bed ? (Component)col.GetComponentInParent<Bed>() : col.GetComponentInParent<Chair>();
                if (c == null || Houses.IdOf(c).IsNone()) continue;
                if (m_what == What.Bed ? Houses.BedBuildingAt(c.transform.position) == null : !Seats.InMarket(c)) continue;
                seen.Add(c);
            }
            return seen.OrderBy(Building).ThenBy(c => Vector3.Distance(c.transform.position, stone.transform.position)).ToList();
        }
    }
}
