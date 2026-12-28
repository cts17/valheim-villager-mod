using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>The Buildings tab: each building's sign with what it lacks, then the doors villagers may or may not use.</summary>
    internal partial class SettlementPanel
    {
        internal static string NameOf(RoleSign s) => s.BuildingName.Length > 0 ? s.BuildingName : RoleSign.RoleName(s.CurrentRole);

        private static string SortOf(RoleSign.Role r)
        {
            switch (r)
            {
                case RoleSign.Role.House: return "homes";
                case RoleSign.Role.Storehouse: return "stores";
                case RoleSign.Role.Tavern: case RoleSign.Role.Market: return "guests";
                case RoleSign.Role.ReligiousSite: return "sacred";
                default: return "work";
            }
        }

        /// <summary>What a building lacks, or "".</summary>
        private string Lacks(RoleSign s)
        {
            RoleSign.Role r = s.CurrentRole;
            if (!Tiers.RoleOpen(r, Tiers.Of(m_banner))) return Tiers.OpensAt(Tiers.RoleTier(r));
            if (r == RoleSign.Role.Tavern && s.TableCount == 0) return "No dining table";
            if (r == RoleSign.Role.House && s.BedCount == 0) return "No beds";
            if (r == RoleSign.Role.Storehouse && s.ChestCount == 0) return "No chests";
            return "";
        }

        private void BuildingsTab(Page page)
        {
            page.Find = Group == "doors" ? "Find a door" : "Find a building";
            Settlement place = Place;
            List<RoleSign> all = place.Signs.Where(s => s && s.IsValid).OrderBy(s => (int)s.CurrentRole).ThenBy(s => Vector3.Distance(s.transform.position, Center)).ToList();
            var lacks = all.ToDictionary(s => s, Lacks);
            List<Door> doors = VillagerConfig.DoorKeepOut.Value ? Doors(place) : new List<Door>();
            int bad = lacks.Count(kv => kv.Value.Length > 0);
            Tag(page, "all", "All", N(all.Count));
            Tag(page, "bad", "Problems", N(bad), bad > 0);
            page.Left.Line();
            Tag(page, "homes", "Homes", N(all.Count(s => SortOf(s.CurrentRole) == "homes")));
            Tag(page, "work", "Workplaces", N(all.Count(s => SortOf(s.CurrentRole) == "work")));
            Tag(page, "stores", "Storage", N(all.Count(s => SortOf(s.CurrentRole) == "stores")));
            Tag(page, "guests", "Food, trade", N(all.Count(s => SortOf(s.CurrentRole) == "guests")));
            Tag(page, "sacred", "Sacred", N(all.Count(s => SortOf(s.CurrentRole) == "sacred")));
            if (VillagerConfig.DoorKeepOut.Value) { page.Left.Line(); Tag(page, "doors", "Doors", N(doors.Count)); }
            if (Group == "doors") { DoorsPage(page, place, doors); return; }

            List<RoleSign> shown = all.Where(s => (Group == "all" || (Group == "bad" ? lacks[s].Length > 0 : SortOf(s.CurrentRole) == Group)) && (Finds(NameOf(s)) || Finds(RoleSign.RoleName(s.CurrentRole)))).ToList();
            RoleSign at = Picked(shown, SignKey);
            foreach (RoleSign x in shown)
            {
                RoleSign s = x;
                bool trouble = lacks[s].Length > 0;
                Row r = page.Mid.Row(VillagerIcons.Building(s.CurrentRole), NameOf(s), $"{RoleSign.RoleName(s.CurrentRole)}, {Off(s.transform.position)}", trouble ? lacks[s] : Tells(s), s == at, () => Pick = SignKey(s));
                if (trouble) r.RightColor = KitLook.Needs;
            }
            if (all.Count == 0) page.Mid.Text("No building signs yet");
            else if (shown.Count == 0) page.Mid.Text("Nothing here.", true);
            if (at != null) BuildingPane(page.Body, page.Foot, at);
        }

        private static string SignKey(RoleSign s) => s.Zdo.m_uid.ToString();

        /// <summary>The one number that matters for a building of this kind.</summary>
        private static string Tells(RoleSign s)
        {
            switch (s.CurrentRole)
            {
                case RoleSign.Role.House: return $"{Houses.ResidentNames(s).Count}/{s.BedCount} beds";
                case RoleSign.Role.Farm: case RoleSign.Role.Dock: case RoleSign.Role.Market: case RoleSign.Role.ReligiousSite: case RoleSign.Role.Guardhouse: return "";
                default: return $"{s.ChestCount} chest{(s.ChestCount == 1 ? "" : "s")}";
            }
        }

        private void BuildingPane(Parts b, Parts f, RoleSign s)
        {
            RoleSign.Role role = s.CurrentRole;
            string lack = Lacks(s);
            b.Head(VillagerIcons.Building(role), NameOf(s), $"{RoleSign.RoleName(role)}, {RoleSign.ReachName(s.ReachLevel).ToLowerInvariant()}");
            if (lack.Length > 0)
                b.Text(UiKit.Col(KitLook.HexNeeds, lack + "."));
            b.More(RoleSign.WhoWorks(role));
            if (role == RoleSign.Role.Tavern && s.TableCount == 0) b.More("No table: they eat from any chest");
            b.Fact("Pieces", s.PieceCount.ToString());
            b.Fact("Chests", s.ChestCount.ToString());
            b.Fact("Beds", s.BedCount.ToString());
            List<string> who = Houses.ResidentNames(s);
            b.Fact("Residents", who.Count > 0 ? string.Join(", ", who) : "Nobody");
            List<Villager> workers = BuildingWindow.Workers(s);
            if (workers.Count > 0)
            {
                b.Cap("Workers");
                foreach (Villager x in workers)
                {
                    Villager v = x;
                    b.Row(VillagerIcons.For(v), v.VName, Now(new Person { V = v }, out Color? c), "", false, v.IsMine(Me) ? () => OpenVillager(v) : (Action)null).SubColor = c;
                }
            }
            f.Big("Open\nOpen its sign", () => Away(() => BuildingWindow.Open(s)));
            if (RoleSign.HasList(role)) f.Small(RoleSign.ListAction(role), () => Away(() => { if (!s.EditList()) Say("Warded"); }));
            if (m_tab != Tab.Map) f.Small("Map", () => GoTo(Tab.Map, "buildings", "sign" + SignKey(s)));
        }

        // ---------- doors ----------

        private static List<Door> Doors(Settlement place) => place.PiecesWith<Door>().Where(d => d && d.m_nview != null && d.m_nview.IsValid()).ToList();

        internal static string DoorName(Door d)
        {
            Piece p = d.GetComponent<Piece>();
            return Localization.instance.Localize(p != null ? p.m_name : d.m_name);
        }

        private void DoorsPage(Page page, Settlement place, List<Door> doors)
        {
            string Where(Door d) { RoleSign s = RoleSign.Owning(d.transform.position); return s != null ? NameOf(s) + ", " + Off(d.transform.position) : Off(d.transform.position); }
            string Id(Door d) => d.m_nview.GetZDO().m_uid.ToString();
            List<Door> shown = doors.Where(d => Finds(DoorName(d)) || Finds(Where(d))).OrderByDescending(KeepOut.Closed).ThenBy(d => Vector3.Distance(d.transform.position, Center)).ToList();
            Door at = Picked(shown, Id);
            bool closed = shown.Count > 0 && KeepOut.Closed(shown[0]), was = closed;
            if (closed) page.Mid.Cap("Players only");
            else if (shown.Count > 0) page.Mid.Cap("Open");
            foreach (Door x in shown)
            {
                Door d = x;
                bool shut = KeepOut.Closed(d);
                if (was && !shut) { page.Mid.Cap("Open"); was = false; }
                page.Mid.Row(DoorIcon(d), DoorName(d), Where(d), "", d == at, () => Pick = Id(d));
            }
            if (shown.Count == 0) page.Mid.Text("No doors here.", true);
            if (at == null) return;
            page.Body.Head(DoorIcon(at), DoorName(at), Where(at));
            DoorChoice(page.Body, at);
            page.Foot.Small("Map", () => { Vector3 p = at.transform.position; Away(() => Roster.ShowOnMap(p)); });
        }

        internal static Sprite DoorIcon(Door d) { Piece p = d.GetComponent<Piece>(); return p != null ? p.m_icon : null; }

        /// <summary>Who may use a door, taken at a click.</summary>
        internal static void DoorChoice(Parts b, Door d)
        {
            bool shut = KeepOut.Closed(d);
            b.Cap("Access");
            b.Row(VillagerIcons.Find(VillagerIcons.TabVillagers), "Everyone", "", "", !shut, () => { if (shut) KeepOut.Toggle(Me, d); }).About = DoorWindow.OpenAbout;
            b.Row(VillagerIcons.Find("ui:mapicon_player_32|piece:wood_door"), "Players only", "", "", shut, () => { if (!shut) KeepOut.Toggle(Me, d); }).About = DoorWindow.ShutAbout;
        }
    }
}
