using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // part of Families: gifts, and vlg_family, for testing without waiting.
    internal static partial class Families
    {
        // ---------- gifts ----------

        private static string s_giftText;
        private static readonly List<KeyValuePair<string, float>> s_gifts = new List<KeyValuePair<string, float>>();

        private static List<KeyValuePair<string, float>> Gifts()
        {
            string t = VillagerConfig.CourtGifts.Value ?? "";
            if (t == s_giftText) return s_gifts;
            s_giftText = t;
            s_gifts.Clear();
            foreach (string part in VillagerConfig.Split(t))
            {
                int colon = part.LastIndexOf(':');
                float worth = 1f;
                if (colon > 0 && !float.TryParse(part.Substring(colon + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out worth)) worth = 1f;
                s_gifts.Add(new KeyValuePair<string, float>((colon > 0 ? part.Substring(0, colon) : part).Trim(), Mathf.Clamp(worth, 0.1f, 10f)));
            }
            return s_gifts;
        }

        internal static List<string> GiftNames() => Gifts().Select(g => g.Key).ToList();
        private static float GiftWorth(string prefab) => Gifts().Where(g => g.Key == prefab).Select(g => g.Value).DefaultIfEmpty(1f).First();

        /// <summary>Your game: takes it from your pack and sends it. It comes back when it doesn't count (RPC_Back).</summary>
        internal static void GiveGift(Player p, long to, string prefab)
        {
            if (p == null || !Ready || string.IsNullOrEmpty(prefab) || Book.Between(to, p.GetPlayerID())?.Gift == Today) return;
            ItemDrop.ItemData it = p.GetInventory().GetAllItems().Find(x => ItemUtil.PrefabName(x) == prefab && !x.m_equipped);
            if (it == null) return;
            p.GetInventory().RemoveItem(it, 1);
            Ask(Do.Gift, to, prefab);
        }

        /// <summary>A quest somebody asked for is done, on the player's game.</summary>
        internal static void ErrandDone(Player p, Villager asker)
        {
            if (!Ready || p == null || asker == null) return;
            FamilyCouple c = CoupleOf(asker);
            if (c != null && c.B == p.GetPlayerID()) Ask(Do.Errand, c.A);
        }

        // ---------- vlg_family, on the server ----------

        private static string Test(long id, string text, long player, FamilyNews news)
        {
            string[] a = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string what = a.Length > 0 ? a[0].ToLowerInvariant() : "";
            FamilySettings s = Settings();
            if (what == "days")
            {
                int n = a.Length > 1 && int.TryParse(a[1], out int x) ? Mathf.Clamp(x, 1, 200) : 1;
                for (int i = 0; i < n; i++) { Book.Ahead++; NextDay(true); }
                s_changed = true;
                return $"{FamilyRules.Days(n)} of family life went by";
            }
            FamilyWorld w = Look(true);
            FamilyFact v = w.Find(id);
            if (what == "court" || what == "wed")
            {
                long other = a.Length > 1 && long.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long o) ? o : 0L;
                FamilyFact y = w.Find(other);
                FamilyCouple had = Book.CoupleOf(id);
                if (had == null || (y != null && !had.Has(other)))
                {
                    if (v == null || y == null || v.Home.Length == 0 || v.Home != y.Home) return "Two villagers at work in one settlement are needed";
                    if (had != null || Book.CoupleOf(other) != null) return "One of them has somebody";
                    if (!FamilyRules.MayPair(v.Male, y.Male, s.AnyPair) || Book.Kin(id, other)) return "Those two can't marry";
                    had = FamilyLife.Court(Book, v, y, Today, s, news);
                }
                if (what == "wed" && Going(had)) return "One of them is on a trip, or about to leave on one";
                if (what == "wed" && had.Stage != FamilyCouple.Step.Married)
                {
                    had.Stage = FamilyCouple.Step.Betrothed; // at once, whatever the hour (HourFor)
                    had.Since = had.Next = Today;
                    had.Fails = -1;
                }
                float up = s.CourtBond + 15 - (v != null && y != null ? Mathf.Min(v.Bond(y.Id), y.Bond(v.Id)) : 0f);
                if (up > 0f && Book.Find(had.B)?.Player != true) news.Move(had.A, had.B, up);
                news.Changed = true;
                return $"{Book.NameOf(had.A)} and {Book.NameOf(had.B)}: {(what == "wed" ? "the wedding is about to begin" : "courting")}";
            }
            FamilyCouple c = Book.CoupleOf(id);
            FamilyPerson p = Book.Find(id);
            switch (what)
            {
                case "married":
                    if (c == null) return "They have nobody. Use wed first";
                    if (c.Stage != FamilyCouple.Step.Married) FamilyLife.Wed(Book, c, Today, s, news, true);
                    return $"{Book.NameOf(c.A)} and {Book.NameOf(c.B)} are married";
                case "child":
                    if (!Wed(c)) return "They aren't married";
                    FamilyPerson child = FamilyLife.Birth(Book, c, w.Find(c.A), w.Find(c.B), w, s, s_rng, news);
                    return child != null ? $"{child.Name} is born" : "Those two have no children";
                case "points":
                    if (c == null || Book.Find(c.B)?.Player != true) return "No player courts them";
                    c.Points = s.CourtNeeds;
                    c.Since = Today - s.CourtDays;
                    news.Changed = true;
                    return $"{Book.NameOf(c.A)} is fond of {Book.NameOf(c.B)}";
                case "grow":
                    if (p == null || p.State != FamilyPerson.Life.Child) return "Look at a child, or name one";
                    int days = a.Length > 1 && int.TryParse(a[1], out int g) ? Mathf.Clamp(g, 1, 1000) : 10;
                    p.Age = Mathf.Min(ChildDays, p.Age + days);
                    if (p.Age >= ChildDays) { p.State = FamilyPerson.Life.Grown; p.Since = Today; s_grownAt = 0f; }
                    news.Changed = true;
                    return $"{p.Name}: {ChildLook.AgeWords(p)}";
                case "quarrel":
                    if (!Wed(c)) return "They aren't married";
                    FamilyLife.Quarrel(Book, c, Today, s, news);
                    return $"{Book.NameOf(c.A)} and {Book.NameOf(c.B)} quarrel";
                case "unhappy":
                    if (!Wed(c)) return "They aren't married";
                    news.Move(c.A, c.B, -100f);
                    return $"{Book.NameOf(c.A)} and {Book.NameOf(c.B)} can't stand each other. Days will do the rest";
                default: return "vlg_family list, court, wed, married, child, grow, days, points, quarrel, unhappy";
            }
        }

        /// <summary>The families of the settlement you're in, from the book your game has.</summary>
        internal static string Report(string home)
        {
            if (!On) return "Families are off (Families, in the settings).";
            if (!Ready) return "The server hasn't sent the family book. It may have an older version of Villagers.";
            var l = new List<string> { $"Family day {Today + 1}, lived through to day {Book.Day + 1}. {Book.People.Count} people in the book, {Book.Couples.Count(c => c.Living)} couples, {Book.People.Values.Count(p => p.UnderAge)} children." };
            foreach (FamilyCouple c in Book.Couples.Where(c => c.Living && (home.Length == 0 || Book.Find(c.A)?.Home == home)))
                l.Add($"  {Book.NameOf(c.A)} and {Book.NameOf(c.B)}: {FamilyParts.StageWord(c).ToLowerInvariant()} since day {c.Since + 1}{(c.Quarrel >= 0 ? ", quarrelled" : "")}{(c.Low > 0 ? $", unhappy {c.Low} days" : "")}{(FamilyLife.OneIsOut(Book, c) ? ", one of them on a trip" : "")}{(c.Why.Length > 0 && c.Why != "none" ? $", no child: {c.Why.ToLowerInvariant()}" : "")}");
            foreach (FamilyPerson p in Book.People.Values.Where(p => p.Young && (home.Length == 0 || p.Home == home)))
                l.Add($"  {p.Name}, child of {Book.NameOf(p.Mother)} and {Book.NameOf(p.Father)}: {ChildLook.AgeWords(p).ToLowerInvariant()}{(p.Hungry > 0 ? $", hungry {p.Hungry} days" : "")}");
            return string.Join("\n", l.ToArray());
        }
    }

    /// <summary>Shows the settlement's families, or moves them along (admin).</summary>
    internal class FamilyCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "vlg_family";
        public override string Help => "Shows the families of the settlement you stand in. As an admin, moves them along, for the villager you look at or name: court <name>, wed <name> (a wedding now), married (without one), child, grow [days], days [number], points, quarrel, unhappy. " +
            "Usage: vlg_family [list | wed Leif Liv | child Leif | grow Orm 10 | days 5]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            void Print(string s) { foreach (string line in s.Split('\n')) global::Console.instance.Print(line); }
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            string what = args.Length > 0 ? args[0].ToLowerInvariant() : "list";
            if (what == "list" || !Families.Ready) { Print(Families.Report(b != null ? Families.HomeKey(b.transform.position) : "")); return; }
            if (!(ZNet.instance.IsServer() || Jotunn.Managers.SynchronizationManager.Instance.PlayerIsAdmin)) { Print("Only admins can do that."); return; }
            var rest = args.Skip(1).ToList();
            string number = "";
            if (rest.Count > 0 && int.TryParse(rest[rest.Count - 1], out _)) { number = rest[rest.Count - 1]; rest.RemoveAt(rest.Count - 1); }
            if (what == "days") { Families.Ask(Families.Do.Test, 0L, "days " + (number.Length > 0 ? number : "1")); return; }

            // whoever is named, else the one you look at
            Villager looked = Villager.FromHover(p);
            long Named(string name)
            {
                Villager v = Villager.Instances.Where(x => x && x.IsValid && x.CurrentMode != Villager.Mode.Wild && string.Equals(x.VName, name, StringComparison.CurrentCultureIgnoreCase))
                    .OrderBy(x => Vector3.Distance(x.transform.position, p.transform.position)).FirstOrDefault();
                if (v != null) return Bonds.Id(v);
                FamilyPerson child = Families.Book.People.Values.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase));
                return child != null ? child.Id : 0L;
            }
            var ids = rest.Select(Named).ToList();
            if (ids.Contains(0L)) { Print($"Nobody here is called {rest[ids.IndexOf(0L)]}."); return; }
            bool two = what == "court" || what == "wed";
            if (looked != null && ids.Count < (two ? 2 : 1)) ids.Insert(0, Bonds.Id(looked));
            if (ids.Count == 0) { Print("Look at a villager, or name one."); return; }
            Families.Ask(Families.Do.Test, ids[0], what + (two && ids.Count > 1 ? " " + ids[1].ToString(CultureInfo.InvariantCulture) : number.Length > 0 ? " " + number : ""));
        }
    }
}
