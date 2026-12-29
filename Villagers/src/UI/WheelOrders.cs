using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What's on the wheel, whichever wheel draws it: the game's (GameWheel.cs) or ours. Every page has eight places,
    /// clockwise from the top, and an order keeps its place, so your hand learns it. What can't be done now stays, greyed.
    /// </summary>
    internal partial class CompanionWheel
    {
        internal class Order
        {
            public string Name, Tip = "";
            public Sprite Pic;
            public Action Run;
            public Func<OrderPage> Opens; // a page of its own instead
            public bool Dim, Now;
        }

        internal class OrderPage
        {
            public string Title;
            public Sprite Pic;
            public readonly Order[] At = new Order[Slots];
            public Func<OrderPage> Back;
        }

        private const string IcoHome = "piece:bed|piece:piece_bed02";
        private static readonly string[] s_readyIcons = { "piece:piece_workbench", "MeadPoisonResist", "MeadFrostResist", "BarleyWine|MeadFireResist" };
        private static readonly string[] s_formIcons = { "piece:stake_wall|piece:piece_sharpstakes", "SpearBronze|SpearFlint", "piece:wood_stair|piece:wood_pole", "piece:fire_pit|Torch", "piece:wood_fence|piece:stake_wall" };

        private static Sprite Emote(global::Emotes e, string or)
        {
            Sprite s = null;
            try { s = Valheim.UI.RadialData.SO?.EmoteMappings?.GetMapping(e).Sprite; } catch { }
            return s ?? VillagerIcons.Find(or);
        }

        /// <summary>"Astrid, Hakon, Runa", or the first three with how many more.</summary>
        private static string Names(List<Villager> l) =>
            l.Count == 0 ? "Nobody" : string.Join(", ", l.Take(l.Count == 4 ? 4 : 3).Select(v => v.VName)) + (l.Count > 4 ? $", {l.Count - 3} more" : "");

        private static bool InSettlement(Vector3 at) => SettlementBanner.FindCovering(at) != null;

        // ---------- everyone with you ----------

        private static OrderPage MainOrders(Character target)
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            string who = Names(group), s = group.Count == 1 ? "s" : "";
            bool none = group.Count == 0;
            var page = new OrderPage { Title = none ? "Nobody with you" : group.Count == 1 ? who : $"{group.Count} with you", Pic = Emote(global::Emotes.ComeHere, IcoFollow) };

            page.At[N] = none ? FormOrder(p) : new Order
            {
                Name = "Follow me", Tip = $"{who} follow{s}", Pic = Emote(global::Emotes.ComeHere, IcoFollow),
                Run = () => Report(p, group, v => { v.RequestMode(p, Villager.Mode.Follow, true); return true; }, "follow you")
            };
            string foe = target != null ? Localization.instance.Localize(target.m_name) : "";
            page.At[NE] = new Order
            {
                Name = "Attack this", Tip = target != null ? foe : "Look at a creature first", Pic = VillagerIcons.Find("SwordIron|" + IcoAttack), Dim = none || target == null,
                Run = () =>
                {
                    ZNetView nv = target != null ? target.GetComponent<ZNetView>() : null;
                    if (nv == null || !nv.IsValid()) { Say(p, "No target"); return; }
                    ZDOID id = nv.GetZDO().m_uid;
                    Report(p, group, v => Orders.Send(p, v, Orders.Cmd.Attack, Vector3.zero, id), $"attack the {foe}");
                }
            };
            page.At[E] = new Order { Name = "Stance", Tip = "Now: " + StanceSummary(group), Pic = VillagerIcons.Find(StanceIcon(group)), Dim = none, Opens = () => StanceOrders(group, null, () => MainOrders(target)) };
            page.At[SE] = new Order
            {
                Name = "Formation", Tip = $"Now: {Formation.Choices[none ? 0 : Orders.Form(group[0])].ToLowerInvariant()}", Pic = Emote(global::Emotes.Point, IcoFormation), Dim = none,
                Opens = () => FormationOrders(group, () => MainOrders(target))
            };
            Ship aboard = HelmShip(p);
            if (aboard != null) page.At[SE] = HelmOrder(aboard, null, () => MainOrders(target)); // nobody walks in formation on a deck
            page.At[S] = new Order
            {
                Name = "Wait here", Tip = $"{who} wait{s}", Pic = Emote(global::Emotes.Sit, IcoWait), Dim = none,
                Run = () => Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => { v.RequestMode(p, Villager.Mode.Wait, true); return true; }, "wait here")
            };
            bool here = InSettlement(p.transform.position);
            page.At[SW] = new Order
            {
                Name = "Work", Tip = here ? $"{who} work{s} here" : $"{who} go{(s.Length > 0 ? "es" : "")} home", Pic = VillagerIcons.Find("Hammer|" + IcoWork), Dim = none,
                Run = () =>
                {
                    if (!InSettlement(p.transform.position)) { SendHome.Ask(p, group); return; }
                    Report(p, group, v => { v.RequestMode(p, Villager.Mode.Work, true); return true; }, "start work here");
                }
            };
            page.At[W] = new Order
            {
                Name = "Stop fighting", Tip = $"{who} break{s} off for {VillagerConfig.BreakOffSeconds.Value:0} s", Pic = Emote(global::Emotes.NoNoNo, IcoBreakOff), Dim = none,
                Run = () => Report(p, group, v => Orders.Send(p, v, Orders.Cmd.BreakOff, Vector3.zero, ZDOID.None), "stop fighting")
            };
            page.At[NW] = new Order { Name = "Group", Tip = "", Pic = Emote(global::Emotes.Cheer, Party.Icon), Opens = () => PartyOrders(target) };
            return page;
        }

        private static Order FormOrder(Player p)
        {
            int n = Roster.List.Count(e => e.Companion && !e.Fallen);
            return new Order
            {
                Name = "Party", Pic = VillagerIcons.Find("piece:piece_banner01|" + Party.Icon), Dim = !Party.Any(p), Run = () => Party.Form(p),
                Tip = !Party.Any(p) ? "None marked" : n == 1 ? "1 comes to you" : n > 1 ? $"{n} come to you" : ""
            };
        }

        private static OrderPage PartyOrders(Character target)
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            string who = Names(group), s = group.Count == 1 ? "s" : "";
            bool none = group.Count == 0;
            var page = new OrderPage { Title = "Group", Pic = Emote(global::Emotes.Cheer, Party.Icon), Back = () => MainOrders(target) };
            page.At[N] = new Order
            {
                Name = "Gather", Tip = "Close by for 20 s", Pic = Emote(global::Emotes.Toast, IcoGather), Dim = none,
                Run = () =>
                {
                    int n = 0;
                    foreach (Villager v in group)
                    {
                        float a = n * 2.1f;
                        if (Orders.Send(p, v, Orders.Cmd.Gather, p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f, ZDOID.None)) n++;
                    }
                    Say(p, n == 0 ? "Nobody to gather" : n == 1 ? $"{group[0].VName} gathers" : $"{n} gather");
                }
            };
            page.At[NE] = FormOrder(p);
            page.At[E] = new Order
            {
                Name = "Call", Tip = "To your side. 3x drops ore", Pic = Emote(global::Emotes.Wave, IcoCallBack),
                Dim = none, Run = () => Villager.RecallAll(p)
            };
            page.At[S] = new Order { Name = "Home", Tip = "Home to work", Pic = VillagerIcons.Find(IcoHome), Dim = none, Run = () => SendHome.Ask(p, group) };
            if (VillagerConfig.MimicOrders.Value)
                page.At[W] = new Order
                {
                    Name = Mimic.On ? "Stop copying" : "Copy", Tip = Mimic.On ? "Copying stopped" : "They do as you do", Pic = VillagerIcons.Find(IcoMimic),
                    Dim = none && !Mimic.On, Now = Mimic.On, Run = () => Mimic.Toggle(p)
                };
            if (ShipVoyage.FetchOn)
            {
                ShipVoyage.AskList(p); // here by the time the page opens
                page.At[SE] = new Order { Name = "Ships", Tip = "Call a ship from your Dock", Pic = VillagerIcons.Find("piece:Karve|piece:VikingShip"), Opens = () => ShipOrders(target) };
            }
            bool here = InSettlement(p.transform.position);
            page.At[NW] = new Order
            {
                Name = "Get ready", Tip = here ? "Mend, restock" : "Not in a settlement", Pic = VillagerIcons.Find("piece:forge|piece:piece_workbench"),
                Dim = none || !here, Opens = () => ReadyOrders(group, target)
            };
            return page;
        }

        /// <summary>Your ships: one at a Dock comes to you, one that came goes home.</summary>
        private static OrderPage ShipOrders(Character target)
        {
            Player p = Player.m_localPlayer;
            Hugin.Tip(Hugin.Ships);
            Sprite pic = VillagerIcons.Find("piece:Karve|piece:VikingShip");
            var page = new OrderPage { Title = "Ships", Pic = pic, Back = () => PartyOrders(target) };
            Vector3 here = p.transform.position;
            int i = 0;
            foreach (ShipVoyage.Fleet x in ShipVoyage.Yours.OrderBy(s => s.State == ShipVoyage.Lent ? 0 : 1).ThenBy(s => Geo.FlatDist(s.At, here)).Take(Slots))
            {
                ShipVoyage.Fleet f = x;
                Vector3 d = f.At - here;
                bool home = f.State == ShipVoyage.Lent;
                page.At[i++] = new Order
                {
                    Name = f.Name, Dim = f.State == ShipVoyage.Busy, Pic = VillagerIcons.Piece(ZNetScene.instance.GetPrefab(f.Prefab)?.name ?? "") ?? pic,
                    Tip = f.State == ShipVoyage.Busy ? "Under way" : home ? "Send her back to her dock" : $"At your Dock, {CompassWords.Way(d.x, d.z)}. Bring her here",
                    Run = () => ShipVoyage.Call(p, f, home)
                };
            }
            if (i == 0) page.At[N] = new Order { Name = ShipVoyage.Asked ? "Looking" : "No ships", Tip = ShipVoyage.Asked ? "Open this again in a moment" : "Moor one at a Dock in your settlement", Pic = pic, Dim = true };
            return page;
        }

        /// <summary>Where you're headed, for the resistance meads.</summary>
        private static OrderPage ReadyOrders(List<Villager> group, Character target)
        {
            Player p = Player.m_localPlayer;
            var page = new OrderPage { Title = "Get ready for", Pic = VillagerIcons.Find("piece:forge"), Back = () => PartyOrders(target) };
            int[] at = { N, E, S, W };
            bool here = InSettlement(p.transform.position);
            for (int i = 0; i < at.Length; i++)
            {
                int biome = i;
                page.At[at[i]] = new Order
                {
                    Name = VillagerPanel.Sure(Villager.ReadyNames[i]), Tip = !here ? "Not in a settlement" : i == 0 ? "Mend, restock" : $"+ meads for {Villager.ReadyNames[i]}",
                    Pic = VillagerIcons.Find(s_readyIcons[i]), Dim = !here,
                    Run = () =>
                    {
                        if (!InSettlement(p.transform.position)) { Say(p, "Not in a settlement"); return; }
                        Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => Orders.Send(p, v, Orders.Cmd.GetReady, new Vector3(biome, 0f, 0f), ZDOID.None), "get ready");
                        Hugin.Tip(Hugin.Ready);
                    }
                };
            }
            return page;
        }

        private static OrderPage FormationOrders(List<Villager> group, Func<OrderPage> back)
        {
            Player p = Player.m_localPlayer;
            int cur = group.Count > 0 ? Orders.Form(group[0]) : 0;
            int[] at = { N, NE, SE, SW, NW };
            var page = new OrderPage { Title = "Formation", Pic = VillagerIcons.Find(IcoFormation), Back = back };
            for (int i = 0; i < Formation.Choices.Length && i < at.Length; i++)
            {
                int f = i;
                page.At[at[i]] = new Order
                {
                    Name = Formation.Choices[i], Tip = VillagerPanel.FormationSays[i], Pic = VillagerIcons.Find(s_formIcons[i]), Now = i == cur,
                    Run = () => Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => Orders.Set(p, v, Orders.K_Form, f), "keep the formation: " + Formation.Choices[f].ToLowerInvariant())
                };
            }
            return page;
        }

        private static string StanceSummary(List<Villager> group)
        {
            if (group.Count == 0) return Stances.Name(Stances.Default).ToLowerInvariant();
            Stances.Stance first = Stances.Of(group[0]);
            return group.All(v => Stances.Of(v) == first) ? Stances.Name(first).ToLowerInvariant() : "mixed";
        }

        private static string StanceIcon(List<Villager> group) => Stances.Icons[group.Count > 0 ? (int)Stances.Of(group[0]) : (int)Stances.Default];

        /// <summary>The four stances, for everyone with you or (one set) for one villager.</summary>
        private static OrderPage StanceOrders(List<Villager> group, Villager one, Func<OrderPage> back)
        {
            Player p = Player.m_localPlayer;
            List<Villager> who = one != null ? new List<Villager> { one } : group;
            int[] at = { N, E, S, W };
            var page = new OrderPage { Title = one != null ? $"{one.VName}'s stance" : "Stance", Pic = VillagerIcons.Find(StanceIcon(who)), Back = back };
            for (int i = 0; i < Stances.Count && i < at.Length; i++)
            {
                var st = (Stances.Stance)i;
                page.At[at[i]] = new Order
                {
                    Name = Stances.Names[i], Tip = VillagerPanel.StanceSays[i], Pic = VillagerIcons.Find(Stances.Icons[i]), Now = who.Count > 0 && who.All(v => Stances.Of(v) == st),
                    Run = () =>
                    {
                        if (one != null) { if (Orders.Set(p, one, Stances.K_Stance, (int)st)) Say(p, $"{one.VName}: {Stances.Name(st).ToLowerInvariant()}"); }
                        else Report(p, who, v => Orders.Set(p, v, Stances.K_Stance, (int)st), $"take the {Stances.Name(st).ToLowerInvariant()} stance");
                    }
                };
            }
            return page;
        }

        // ---------- one of them ----------

        /// <summary>The one you looked at. What means the same as on the party's page is in the same place.</summary>
        private static OrderPage OneOrders(Villager v, Character target)
        {
            Player p = Player.m_localPlayer;
            var page = new OrderPage { Title = v.VName, Pic = VillagerIcons.For(v), Back = () => MainOrders(target) };
            page.At[N] = new Order { Name = "Follow me", Tip = $"{v.VName} follows", Pic = Emote(global::Emotes.ComeHere, IcoFollow), Now = v.CurrentMode == Villager.Mode.Follow, Run = () => { v.RequestMode(p, Villager.Mode.Follow); Say(p, $"{v.VName} follows you"); } };
            if (v.IsDown) page.At[NE] = new Order { Name = "Help up", Tip = $"Down, {KnockOut.SecondsLeft(v):0} s left", Pic = Emote(global::Emotes.Kneel, IcoHelpUp), Run = () => PlayerHelpUp.Begin(p, v) };
            else page.At[NE] = new Order
            {
                Name = "Heal", Tip = "Drink a mead", Pic = VillagerIcons.Find(IcoMead),
                Run = () => { if (Orders.Send(p, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Say(p, $"{v.VName} drinks a mead"); }
            };
            page.At[E] = new Order { Name = "Stance", Tip = "Now: " + Stances.Name(Stances.Of(v)).ToLowerInvariant(), Pic = VillagerIcons.Find(Stances.Icons[(int)Stances.Of(v)]), Opens = () => StanceOrders(null, v, () => OneOrders(v, target)) };
            page.At[SE] = new Order { Name = "Party role", Tip = "Now: " + CombatRole.Label(v).ToLowerInvariant(), Pic = VillagerIcons.Find(RoleIcon(CombatRole.Chosen(v))), Opens = () => RoleOrders(v, target) };
            page.At[S] = new Order { Name = "Wait here", Tip = $"{v.VName} waits", Pic = Emote(global::Emotes.Sit, IcoWait), Now = v.CurrentMode == Villager.Mode.Wait, Run = () => { v.RequestMode(p, Villager.Mode.Wait); Say(p, $"{v.VName} waits here"); } };
            page.At[SW] = new Order
            {
                Name = "Work", Tip = InSettlement(v.transform.position) ? $"{v.VName} works here" : $"{v.VName} goes home", Pic = VillagerIcons.Find("Hammer|" + IcoWork), Now = v.CurrentMode == Villager.Mode.Work,
                Run = () => { if (InSettlement(v.transform.position)) v.RequestMode(p, Villager.Mode.Work); else SendHome.Ask(p, new[] { v }); }
            };
            Character after = Orders.AttackTarget(v);
            page.At[W] = new Order
            {
                Name = "Stop fighting", Tip = after != null ? "Drops their target" : $"{v.VName} breaks off for {VillagerConfig.BreakOffSeconds.Value:0} s", Pic = Emote(global::Emotes.NoNoNo, IcoBreakOff),
                Run = () =>
                {
                    if (Orders.AttackTarget(v) != null) Orders.Send(p, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None);
                    if (Orders.Send(p, v, Orders.Cmd.BreakOff, Vector3.zero, ZDOID.None)) Say(p, $"{v.VName} stops fighting");
                }
            };
            page.At[NW] = new Order { Name = "Open pack", Tip = "Pack, settings", Pic = VillagerIcons.Find(IcoPack), Run = () => { Close(); v.OpenPackFor(p); } };
            return page;
        }

        private static OrderPage RoleOrders(Villager v, Character target)
        {
            Player p = Player.m_localPlayer;
            CombatRole.Role cur = CombatRole.Chosen(v);
            bool auto = CombatRole.IsAuto(v);
            int[] at = { N, NE, SE, SW, NW };
            var page = new OrderPage { Title = $"{v.VName}'s role", Pic = VillagerIcons.Find(RoleIcon(cur)), Back = () => OneOrders(v, target) };
            for (int i = 0; i < CombatRole.Count && i < at.Length; i++)
            {
                var r = (CombatRole.Role)i;
                page.At[at[i]] = new Order { Name = CombatRole.Name(r), Tip = VillagerPanel.RoleSays[i], Pic = VillagerIcons.Find(RoleIcon(r)), Now = r == cur && !auto, Run = () => { v.RequestRole(p, r); Say(p, $"{v.VName}: {CombatRole.Name(r)}"); } };
            }
            if (VillagerConfig.AutoRole.Value)
            {
                CombatRole.Role pick = CombatRole.AutoPick(v);
                page.At[S] = new Order { Name = "Auto", Tip = $"By gear: {CombatRole.Name(pick).ToLowerInvariant()}", Pic = VillagerIcons.Find(RoleIcon(pick)), Now = auto, Run = () => { v.RequestAutoRole(p); Say(p, $"{v.VName}: by gear"); } };
            }
            return page;
        }

        /// <summary>The game item that stands for each role on the wheel.</summary>
        private static string RoleIcon(CombatRole.Role r)
        {
            switch (r)
            {
                case CombatRole.Role.Tank: return "ShieldBanded";
                case CombatRole.Role.Archer: return "BowFineWood";
                case CombatRole.Role.Mage: return "StaffFireball";
                case CombatRole.Role.Healer: return "MeadHealthMedium";
                default: return "SwordIron";
            }
        }
    }
}
