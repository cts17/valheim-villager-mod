using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A building sign's own window, opened with E on the sign: what kind of building it is, how big, who sleeps there,
    /// what goes for this kind alone, then its list where it has one (a menu, meads, armory, goods, amounts wanted), then
    /// a Tavern's songs. Anyone the ward lets in can change it.
    /// </summary>
    internal partial class BuildingWindow : KitWindow<BuildingWindow>
    {
        private const string Main = "Building", Songs = "Songs";

        private RoleSign m_sign;
        private string m_tab = Main;
        private Vector3 m_from; // where you stood when it opened: a villager or the settlement's window opens it from afar
        private readonly Dictionary<string, string> m_picks = new Dictionary<string, string>();

        private static Player Me => Player.m_localPlayer;
        private static void Say(string s) => Me?.Message(MessageHud.MessageType.Center, s);
        private const string Ward = "Warded";

        // ---------- opening ----------

        public static bool Open(RoleSign sign) => Open(sign, Main);

        /// <summary>On its list. The brewer's is on the Tavern's sign while there's no Brewery.</summary>
        public static bool OpenList(RoleSign sign, RoleSign.Role list) => Open(sign, ListName(list));

        /// <summary>On one line of a tab (the first tab when none is given).</summary>
        public static bool Open(RoleSign sign, string tab, string pick)
        {
            if (!Open(sign, tab ?? Main) || Shown == null) return false;
            if (pick != null) { Shown.Pick = pick; Shown.Redraw(); }
            return true;
        }

        private static bool Open(RoleSign sign, string tab)
        {
            if (sign == null || Me == null || !sign.IsValid) return false;
            return Open("VLG_Building", "building's window", false, w => { w.m_sign = sign; w.m_tab = tab; w.m_from = Me.transform.position; }) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_sign != null && m_sign.IsValid && (Vector3.Distance(p.transform.position, m_sign.transform.position) < 12f || Vector3.Distance(p.transform.position, m_from) < 8f);

        private static void Away(Action then) { Close(); then(); }

        // ---------- what it shows ----------

        private string Pick
        {
            get => m_picks.TryGetValue(m_tab, out string s) ? s : null;
            set => m_picks[m_tab] = value;
        }

        /// <summary>The name of a list's tab, "" for a building without one.</summary>
        private static string ListName(RoleSign.Role r) =>
            r == RoleSign.Role.Tavern ? "Menu" : r == RoleSign.Role.Brewery ? "Meads" : r == RoleSign.Role.Market ? "Goods" : r == RoleSign.Role.Storehouse ? "Wanted" : RoleSign.IsArmory(r) ? "Armory" : "";

        protected override void Describe(Page page)
        {
            RoleSign s = m_sign;
            RoleSign.Role role = s.CurrentRole;
            var lists = new List<RoleSign.Role>();
            if (RoleSign.HasList(role)) lists.Add(role);
            if (s.HoldsMeads) lists.Add(RoleSign.Role.Brewery);
            var tabs = new List<string> { Main };
            tabs.AddRange(lists.Select(ListName));
            if (role == RoleSign.Role.Tavern) tabs.Add(Songs);
            if (!tabs.Contains(m_tab)) m_tab = Main;

            SettlementBanner stone = SettlementBanner.FindCovering(s.transform.position);
            page.Id = m_tab + role;
            page.Icon = VillagerIcons.Building(role);
            page.Title = s.BuildingName.Length > 0 ? s.BuildingName : RoleSign.RoleName(role);
            page.Sub = (s.BuildingName.Length > 0 ? RoleSign.RoleName(role) + ", " : "") + (stone != null ? SettlementPanel.FromStone(s.transform.position - stone.transform.position) : "No settlement");
            if (tabs.Count > 1)
                foreach (string x in tabs) { string t = x; page.Tab(t, m_tab == t, () => { if (m_tab != t) { ClearFind(); m_tab = t; } }); }

            if (m_tab == Main) BuildingTab(page, stone);
            else if (m_tab == Songs) SongParts.Fill(page, BardJob.BardAt(s.transform.position), Pick, x => Pick = x, Finds);
            else ListTab(page, lists.Find(l => ListName(l) == m_tab));
            page.PickId = Pick ?? "";
        }

        private bool Line(Page page, string id, Sprite icon, string name, string right, Color? c = null, string about = null)
        {
            Row r = page.Left.Row(icon, name, "", right, Pick == id, () => Pick = id);
            r.RightColor = c;
            r.About = about;
            return Pick == id;
        }

        // ---------- the Building tab ----------

        private void BuildingTab(Page page, SettlementBanner stone)
        {
            RoleSign s = m_sign;
            RoleSign.Role role = s.CurrentRole;
            bool tavern = role == RoleSign.Role.Tavern, shrine = role == RoleSign.Role.ReligiousSite, pickup = Pickup.HasPickup(s);
            List<Villager> guards = role == RoleSign.Role.Guardhouse ? Guards(stone) : new List<Villager>();
            var ids = new List<string> { "kind", "name", "size", "outline", "people" };
            if (tavern) { ids.Add("meals"); ids.Add("table"); }
            if (pickup) ids.Add("pickup");
            if (shrine) { ids.Add("style"); ids.Add("gather"); }
            ids.AddRange(guards.Select(g => "g" + g.Zdo.m_uid));
            if (role == RoleSign.Role.Guardhouse && guards.Count == 0) ids.Add("noguard");
            List<Villager> workers = Workers(s);
            ids.AddRange(workers.Select(w => "w" + w.Zdo.m_uid));
            if (workers.Count == 0 && JobsAt(s).Count > 0) ids.Add("nowork");
            if (Pick == null || !ids.Contains(Pick)) Pick = "kind";

            Line(page, "kind", VillagerIcons.Building(role), "Kind", RoleSign.RoleName(role));
            Line(page, "name", VillagerIcons.Find("Feathers"), "Name", s.BuildingName.Length > 0 ? s.BuildingName : "None");
            Line(page, "size", VillagerIcons.Find("Hammer"), "Size", VillagerPanel.Sure(RoleSign.ReachName(s.ReachLevel)), null, "How far it follows the walls");
            Line(page, "outline", VillagerIcons.Find("piece:wood_wall_roof|piece:woodwall|Wood"), "Outline", s.Drawn ? "Drawn" : "Found", null, "What's inside counts. Something missing? Rescan or draw");
            List<string> who = Houses.ResidentNames(s);
            Line(page, "people", VillagerIcons.Find(VillagerIcons.Bed), "People", s.BedCount > 0 ? $"{who.Count}/{s.BedCount}" : "No beds", null, "Set beds on a villager's Work tab");
            WorkerRows(page, workers);
            if (tavern || pickup || shrine || role == RoleSign.Role.Guardhouse) page.Left.Cap(role == RoleSign.Role.Guardhouse ? "Rounds" : RoleSign.RoleName(role));
            if (tavern)
            {
                Line(page, "meals", VillagerIcons.Find("CookedMeat|Tankard"), "Meals", s.MenuOnly ? "At the table" : "Anywhere", null, "Companions eat what they carry");
                Line(page, "table", VillagerIcons.Find("piece:piece_table_oak|piece:piece_table"), "Dining table", s.TableCount > 0 ? s.TableCount == 1 ? "Yes" : s.TableCount.ToString() : "Missing", s.TableCount > 0 ? (Color?)null : KitLook.Needs, "Finer tables hold more");
            }
            if (pickup) Line(page, "pickup", VillagerIcons.Find("piece:piece_chest_wood"), "Pickup chest", Pickup.IsChosen(s) ? "Chosen" : "Nearest", null, "Finished gear waits here");
            if (shrine)
            {
                Line(page, "style", VillagerIcons.Building(role), "Style", s.Style == Faith.Style.Church ? "Church" : "Nordic shrine", null, $"Gathers every {Nth(VillagerConfig.GatherEvery.Value)} morning. Raises happiness".Replace("  ", " "));
                Line(page, "gather", VillagerIcons.Find("piece:fire_pit|Torch"), Faith.Titles(s.Style).Gathering, When(), null, "Raises happiness\nThe fallen rise free at dusk");
            }
            foreach (Villager g in guards)
            {
                Patrol.Resolve(Patrol.Points(g), out int gone);
                int n = Patrol.Points(g).Count;
                Line(page, "g" + g.Zdo.m_uid, VillagerIcons.For(g), g.VName, gone > 0 ? $"{gone} missing" : n > 0 ? $"{n} light{(n == 1 ? "" : "s")}" : "Own way", gone > 0 ? KitLook.Needs : (Color?)null, "Guards walk from light to light");
            }
            if (role == RoleSign.Role.Guardhouse && guards.Count == 0) Line(page, "noguard", VillagerIcons.Find("SpearFlint"), "No guards yet", "");

            Parts b = page.Body, f = page.Foot;
            switch (Pick)
            {
                case "name":
                    b.Head(VillagerIcons.Find("Feathers"), "Name", s.BuildingName.Length > 0 ? s.BuildingName : "None yet");
                    f.Big(s.BuildingName.Length > 0 ? "Rename" : "Name\nName it", () => { if (s.CanEdit) Away(s.Rename); else Say(Ward); });
                    break;
                case "size":
                    b.Head(VillagerIcons.Find("Hammer"), "Size", "Reach");
                    string[] says = { "One room", "A few rooms", "Great hall" };
                    for (int i = 0; i < 3; i++)
                    {
                        int k = i;
                        b.Row(VillagerIcons.Find("Hammer"), VillagerPanel.Sure(RoleSign.ReachName(i)), "", "", s.ReachLevel == i, () => s.SetReach(Me, k)).About = says[i];
                    }
                    break;
                case "outline":
                    b.Head(VillagerIcons.Find("piece:wood_wall_roof|piece:woodwall|Wood"), "Outline", s.Drawn ? "Drawn" : "Auto");
                    if (s.OutlineBox(out Bounds box)) b.Fact("Size", $"{box.size.x:0} by {box.size.z:0} m");
                    else b.Text(UiKit.Col(KitLook.HexNeeds, "No building found"));
                    b.Fact("Pieces", s.PieceCount.ToString());
                    b.Fact("Chests", s.ChestCount.ToString());
                    b.Fact("Beds", s.BedCount.ToString());
                    if (tavern) b.Fact("Dining tables", s.TableCount.ToString());
                    f.Big("Draw", () => Away(() => SettlementPanel.OpenDrawing(s)));
                    f.Small("Rescan\nFind it again", () => s.TraceAgain(Me));
                    break;
                case "people": PeopleBody(b, stone, who); break;
                case "meals":
                    b.Head(VillagerIcons.Find("CookedMeat|Tankard"), "Meals");
                    void Meals(bool only) { if (s.MenuOnly != only && !TableMeals.Set(s, only)) Say(Ward); }
                    b.Row(VillagerIcons.Find("piece:piece_table_oak|piece:piece_table"), "Table only", "", "", s.MenuOnly, () => Meals(true)).About = "Menu food";
                    b.Row(VillagerIcons.Find("piece:piece_chest_wood"), "Anywhere", "", "", !s.MenuOnly, () => Meals(false)).About = "Chests too";
                    if (s.TableCount == 0) b.Text(UiKit.Col(KitLook.HexNeeds, "No table yet: chests only"));
                    break;
                case "table":
                    b.Head(VillagerIcons.Find("piece:piece_table_oak|piece:piece_table"), "Dining table", s.TableCount > 0 ? "" : "Missing");
                    if (s.TableCount == 0) b.Text("Build a table with seats");
                    break;
                case "pickup":
                    b.Head(VillagerIcons.Find("piece:piece_chest_wood"), "Pickup chest");
                    b.Row(VillagerIcons.Find("Compass|Wishbone"), "Nearest", "", "", !Pickup.IsChosen(s), () => Pickup.Reset(s, Me));
                    b.Row(VillagerIcons.Find("piece:piece_chest_wood"), "Choose one", "", "", Pickup.IsChosen(s), () => Away(() => PlacePicker.Chest(s)));
                    if (Pickup.IsChosen(s)) f.Big("Change", () => Away(() => PlacePicker.Chest(s)));
                    break;
                case "style":
                    b.Head(VillagerIcons.Building(role), "Style");
                    b.Row(VillagerIcons.Find("TrophyEikthyr|piece:guard_stone"), "Nordic shrine", "", "", s.Style == Faith.Style.Nordic, () => s.SetStyle(Me, Faith.Style.Nordic)).About = "Godi, Offering";
                    b.Row(VillagerIcons.Find("ui:Bell|Bell|Candle|Torch"), "Church", "", "", s.Style == Faith.Style.Church, () => s.SetStyle(Me, Faith.Style.Church)).About = "Priest, Service";
                    break;
                case "gather":
                    b.Head(VillagerIcons.Find("piece:fire_pit|Torch"), Faith.Titles(s.Style).Gathering, When());
                    Faith.SiteFacts(b, s);
                    break;
                case "noguard":
                    b.Head(VillagerIcons.Find("SpearFlint"), "No guards yet", "");
                    b.Text("Make someone a Guard");
                    break;
                case "nowork": NobodyBody(b); break;
                case "kind": KindBody(b); break;
                default:
                    Villager worker = workers.Find(w => "w" + w.Zdo.m_uid == Pick);
                    if (worker != null) { WorkerBody(b, f, worker); break; }
                    Villager v = guards.Find(g => "g" + g.Zdo.m_uid == Pick);
                    if (v != null) GuardBody(b, f, v);
                    break;
            }
        }

        private static string Nth(int n) => n <= 1 ? "" : n == 2 ? "second" : n == 3 ? "third" : n + "th";

        private static string When()
        {
            if (!VillagerConfig.Gatherings.Value) return "Off";
            int d = Faith.NextGathering() - Pastimes.Today;
            return d <= 0 ? "This morning" : d == 1 ? "Tomorrow" : $"In {d} days";
        }

        private void KindBody(Parts b)
        {
            RoleSign s = m_sign;
            b.Head(VillagerIcons.Building(s.CurrentRole), "Kind", RoleSign.RoleName(s.CurrentRole));
            int tier = Tiers.At(s.transform.position);
            for (int i = 0; i < RoleSign.RoleTotal; i++)
            {
                var r = (RoleSign.Role)i;
                bool open = Tiers.RoleOpen(r, tier), on = s.CurrentRole == r;
                Row w = b.Row(VillagerIcons.Building(r), RoleSign.RoleName(r), open ? "" : "At " + Tiers.Name(Tiers.RoleTier(r)), "", on, () =>
                {
                    if (!open) Say($"{RoleSign.RoleName(r)}: {Tiers.OpensAt(Tiers.RoleTier(r))}");
                    else if (!on) s.SetRole(Me, r);
                });
                w.Across = 2;
                w.Grey = !open;
                w.About = KindSays(r);
            }
            if (RoleSign.HasList(s.CurrentRole)) { b.Space(4f); b.Text("Changing it empties the list", true); }
            b.More(KindSays(s.CurrentRole));
        }

        private static string KindSays(RoleSign.Role r)
        {
            switch (r)
            {
                case RoleSign.Role.House: return "Villagers sleep here";
                case RoleSign.Role.Guardhouse: return "Guards sleep here";
                case RoleSign.Role.Tavern: return "Meals, evenings by the fire";
                default: string w = RoleSign.WhoWorks(r); return w.Length > 0 ? w + "." : "";
            }
        }

        private void PeopleBody(Parts b, SettlementBanner stone, List<string> names)
        {
            RoleSign s = m_sign;
            b.Head(VillagerIcons.Find(VillagerIcons.Bed), "Beds", s.BedCount > 0 ? $"{names.Count}/{s.BedCount}" : "No beds");
            foreach (string n in names)
            {
                Villager v = Villager.Instances.Find(x => x && x.IsValid && x.VName == n && Houses.BedOf(x) != null && RoleSign.Owning(Houses.BedOf(x).transform.position) == s);
                b.Row(v != null ? VillagerIcons.For(v) : null, n, "", v != null && v.Shifts.NightWatch ? "Watch" : "", false, v != null && v.IsMine(Me) ? () => Away(() => SettlementPanel.OpenVillager(v)) : (Action)null);
            }
            int free = s.BedCount - names.Count;
            if (free > 0) b.Row(VillagerIcons.Find(VillagerIcons.Bed), $"{free} free", "", "", false, null).Grey = true;
        }

        private List<Villager> Guards(SettlementBanner stone)
        {
            Vector3 center = stone != null ? stone.transform.position : m_sign.transform.position;
            float range = stone != null ? stone.Range + 20f : 60f;
            return Villager.Instances.Where(v => v && v.IsValid && v.IsMine(Me) && v.Holds(Villager.JobType.Guard) && Vector3.Distance(v.transform.position, center) <= range)
                .OrderBy(v => v.VName).ToList();
        }

        private static void GuardBody(Parts b, Parts f, Villager v)
        {
            List<Patrol.Light> lights = Patrol.Points(v);
            b.Head(VillagerIcons.For(v), v.VName, lights.Count == 0 ? "Free roam" : $"{lights.Count} light{(lights.Count == 1 ? "" : "s")}");
            for (int i = 0; i < lights.Count; i++)
            {
                ZDO z = Patrol.Find(lights[i]);
                GameObject go = z != null ? ZNetScene.instance.GetPrefab(z.GetPrefab()) : null;
                Piece p = go != null ? go.GetComponent<Piece>() : null;
                Row r = b.Row(p != null ? p.m_icon : VillagerIcons.Find("Torch"), z == null ? "Gone" : p != null ? Loc.Of(p.m_name) : "A light", "", (i + 1).ToString(), false, null);
                if (z == null) r.SubColor = r.RightColor = KitLook.Needs;
                r.Grey = z == null;
            }
            f.Big("Route", () => { if (Tiers.Of(v) < Tiers.Homestead) Say("Routes open at " + Tiers.Name(Tiers.Homestead)); else Away(() => RouteWindow.Open(v)); });
            if (lights.Count > 0) f.Small("Auto\nLet them choose", () => v.RequestPatrol(""));
            f.Small($"Open\nOpen {v.VName}'s window", () => Away(() => SettlementPanel.OpenVillager(v)));
        }
    }
}
