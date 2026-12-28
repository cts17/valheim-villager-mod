using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // The lines on the Orders tab that open another window on what this villager works with.
    internal partial class VillagerPanel
    {
        /// <summary>One such line: its name and picture, then what the right half says when it's picked.</summary>
        private class Link
        {
            public string Id, Name, Right = "", About;
            public Sprite Icon;
            public Action<Parts, Parts> Show; // body, foot
        }

        private SettlementBanner Home => m_v.HasHome ? SettlementBanner.FindAtHome(m_v.HomePos) : null;

        private bool Has(params Villager.JobType[] jobs) => jobs.Any(m_v.Holds);

        /// <summary>The settlement's window stays open only near it. Says so when you're too far off.</summary>
        private static bool Near(SettlementBanner s) => s != null && Me != null && Vector3.Distance(Me.transform.position, s.transform.position) <= s.Range + 25f;

        private static void SayFar(Parts b, SettlementBanner s)
        {
            if (!Near(s)) b.Text(UiKit.Col(KitLook.HexNeeds, "Not near their settlement"));
        }

        // ---------- their job ----------

        private List<Link> JobLinks()
        {
            var l = new List<Link>();
            if (Has(Villager.JobType.Farmer)) l.Add(Area(AreaMarker.Kind.Field, "Fields", "Cultivator", "field", "Set each field's crop"));
            if (Has(Villager.JobType.Woodcutter)) l.Add(Area(AreaMarker.Kind.Forest, "Forests", "AxeBronze|AxeStone", "forest", "Set each forest's trees, size"));
            if (Has(Villager.JobType.Fisher)) l.Add(Area(AreaMarker.Kind.Fishing, "Fishing spots", "FishingRod|Fish1", "fishing spot", "Set each spot's size, place"));
            if (Has(Villager.JobType.Keeper)) l.Add(Area(AreaMarker.Kind.Pen, "Pens", "TrophyBoar", "pen", "Set how many to keep"));
            if (Has(Villager.JobType.Priest)) l.Add(Shrine());
            if (Has(Villager.JobType.Gatherer)) l.Add(Goods("gather", StockKind.Pickable, "Goods", "Raspberry|Mushroom"));
            if (Has(Villager.JobType.Miner)) l.Add(Goods("mine", StockKind.Metal, "Goods", "CopperOre"));
            if (Has(Villager.JobType.Hunter)) l.Add(Goods("hunt", StockKind.Animal, "Goods", "DeerHide|RawMeat"));
            if (Has(Villager.JobType.Blacksmith, Villager.JobType.Stoker)) l.Add(Goods("smelt", StockKind.Metal, "Goods", "Copper|Coal"));
            if (Has(Villager.JobType.Guard)) l.Add(Watch());
            return l;
        }

        private Link Area(AreaMarker.Kind kind, string name, string icon, string thing, string about) => new Link
        {
            Id = "area" + kind, Name = name, About = about, Icon = VillagerIcons.Find(icon),
            Show = (b, f) =>
            {
                SettlementBanner s = Home;
                int n = s != null ? SettlementPanel.AreasOf(s, kind) : 0;
                b.Head(VillagerIcons.Find(icon), name, s == null ? "No settlement" : n == 0 ? $"No {thing} yet" : n == 1 ? $"1 {thing}" : $"{n} {thing}s");
                SayFar(b, s);
                f.Big(n == 0 ? "Make" : "Open", () => Away(() => SettlementPanel.OpenAreas(s, kind)), Near(s));
            }
        };

        private Link Goods(string id, StockKind kind, string name, string icon) => new Link
        {
            Id = "goods" + id, Name = name, About = "Limits count for everyone here", Icon = VillagerIcons.Find(icon),
            Show = (b, f) =>
            {
                SettlementBanner s = Home;
                b.Head(VillagerIcons.Find(icon), name, "Stock tab");
                SayFar(b, s);
                f.Big("Stock", () => Away(() => SettlementPanel.OpenStock(s, "k" + (int)kind)), Near(s));
            }
        };

        private Link Shrine() => new Link
        {
            Id = "shrine", Name = "Style", About = "Style, next gathering", Icon = VillagerIcons.Building(RoleSign.Role.ReligiousSite),
            Show = (b, f) =>
            {
                RoleSign sign = SignOf(RoleSign.Role.ReligiousSite);
                b.Head(VillagerIcons.Building(RoleSign.Role.ReligiousSite), "Style", sign == null ? "No site yet" : sign.Style == Faith.Style.Church ? "Church" : "Shrine");
                if (sign == null) { b.Text("Hang a sign: Religious site"); return; }
                f.Big("Open\nReligious site", () => Away(() => OpenSign(sign, "style")));
            }
        };

        private Link Watch()
        {
            SettlementBanner s = Home;
            bool on = s != null && s.ManualAlarm;
            return new Link
            {
                Id = "watch", Name = "Watch", Icon = VillagerIcons.Find(VillagerIcons.Alarm), Right = on ? "Alarm on" : "",
                About = "Guards while others sleep\nRaid alarm: workers hide, guards fight",
                Show = (b, f) =>
                {
                    b.Head(VillagerIcons.Find(VillagerIcons.Alarm), "Watch, alarm", on ? "Raid alarm" : m_v.Shifts.NightWatch ? "On watch" : "Off watch");
                    SayFar(b, s);
                    f.Big("Open\nWatch", () => Away(() => SettlementPanel.OpenNight(s)), Near(s));
                    f.Small(on ? "Stop\nAlarm off" : "Alarm", () => s.SetAlarm(!s.ManualAlarm), s != null);
                }
            };
        }

        // ---------- your companions ----------

        private List<Link> PartyLinks()
        {
            var l = new List<Link>();
            Villager v = m_v;
            bool follows = v.CurrentMode == Villager.Mode.Follow, here = Me != null && SettlementBanner.FindCovering(Me.transform.position) != null;
            if (v.CurrentMode != Villager.Mode.Work)
            {
                Sprite axe = VillagerIcons.Find("ui:mapicon_pin|SpearFlint"), kit = VillagerIcons.Find("piece:piece_workbench|piece:forge");
                l.Add(new Link
                {
                    Id = "send", Name = "Send", Icon = axe, About = "To something near",
                    Show = (b, f) =>
                    {
                        b.Head(axe, "Send");
                        f.Big("Choose", () => Away(() => CompanionsWindow.OpenSend(v)), !v.IsDown);
                    }
                });
                l.Add(new Link
                {
                    Id = "ready", Name = "Get ready", Icon = kit, About = "Mends, restocks for a trip", Right = v.ReadyState == "busy" ? "Busy" : v.ReadyState == "ok" ? "Ready" : "",
                    Show = (b, f) =>
                    {
                        b.Head(kit, "Get ready");
                        string why = !follows ? "Must follow you" : !here ? "Not in a settlement" : "";
                        for (int i = 0; i < CompanionsWindow.ReadyIcons.Length; i++)
                        {
                            int k = i;
                            Row r = b.Row(VillagerIcons.Find(CompanionsWindow.ReadyIcons[i]), i == 0 ? "Anywhere" : Villager.ReadyNames[i], "", "", false, () =>
                            {
                                if (why.Length > 0) { Me?.Message(MessageHud.MessageType.Center, why); return; }
                                if (Orders.Send(Me, v, Orders.Cmd.GetReady, new Vector3(k, 0f, 0f), ZDOID.None)) Me?.Message(MessageHud.MessageType.Center, $"{v.VName} is getting ready");
                                Hugin.Tip(Hugin.Ready);
                            });
                            r.Grey = why.Length > 0;
                            r.About = CompanionsWindow.ReadySays[i];
                        }
                        if (why.Length > 0) b.Text(UiKit.Col(KitLook.HexNeeds, why + "."));
                    }
                });
            }
            Sprite wolf = VillagerIcons.Find("TrophyWolf"), stone = VillagerIcons.Find("piece:" + SettlementBanner.PrefabName + "|piece:piece_banner01");
            l.Add(new Link
            {
                Id = "party", Name = "Companions", Icon = wolf, About = "Orders for everyone",
                Show = (b, f) =>
                {
                    b.Head(wolf, "Companions");
                    f.Big("Open", () => Away(CompanionsWindow.OpenWithMe));
                }
            });
            if (v.HasHome)
                l.Add(new Link
                {
                    Id = "home", Name = "Settlement", Icon = stone, About = "Opens the Villagers tab",
                    Show = (b, f) =>
                    {
                        SettlementBanner s = Home;
                        b.Head(stone, s != null ? s.NameOr("Settlement") : "Settlement");
                        SayFar(b, s);
                        f.Big("Open", () => Away(() => SettlementPanel.OpenOn(s, v)), Near(s));
                    }
                });
            return l;
        }

        // ---------- buildings ----------

        /// <summary>Their settlement's building of this kind, or null.</summary>
        private RoleSign SignOf(RoleSign.Role role)
        {
            SettlementBanner s = Home;
            return s != null ? Settlement.For(s.transform.position, s.Range).SignOf(role) : null;
        }

        private static void OpenSign(RoleSign s, string pick = null)
        {
            if (s == null || !PrivateArea.CheckAccess(s.transform.position) || !BuildingWindow.Open(s, null, pick)) Me?.Message(MessageHud.MessageType.Center, "Warded");
        }
    }
}
