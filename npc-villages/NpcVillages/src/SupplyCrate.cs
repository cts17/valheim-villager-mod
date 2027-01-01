using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The player's end of a supply route: a crate they build at home. The carter goes by the clock and is never seen: the crate
    /// holds what was agreed, the time the cart is back, and the goods, all on its own saved object, so they always belong
    /// together. It needs neither the village nor anyone at either end while the cart is away.
    /// </summary>
    public sealed class SupplyCrate : MonoBehaviour
    {
        public const string Prefab = "npcv_crate";
        private const string PlayerTerms = "npcv_route", PlayerFrom = "npcv_routefrom";
        private static readonly int K_Terms = "npcv_terms".GetStableHashCode();
        private static readonly int K_Back = "npcv_back".GetStableHashCode(); // world time, as text: a float is too coarse for it

        private ZNetView m_view;
        private Container m_box;
        private Piece m_piece;
        private float m_next, m_ownedSince = -1f;
        private string m_text = "";
        private RouteTerms m_terms;

        public static void Register()
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(Prefab, "piece_chest_wood");
            if (go == null) return;
            go.AddComponent<SupplyCrate>();
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, new PieceConfig
            {
                Name = "Supply crate",
                Description = "One end of a supply route. Agree on one with a village first, then build this at home.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 10, Recover = true } },
            }));
        }

        private static VillageMarker s_askedAt;
        private static StageDef s_askedFor;

        /// <summary>In the village's window. Only the server knows every crate in the world, so it says whether there's one already.</summary>
        public static void Ask(VillageMarker m, StageDef route, Player p)
        {
            s_askedAt = m;
            s_askedFor = route;
            Messages.AskRoute(m.Id, p.GetPlayerID());
        }

        /// <summary>What the server said.</summary>
        public static void Said(string village, bool has)
        {
            VillageMarker m = s_askedAt;
            Player p = Player.m_localPlayer;
            if (m == null || p == null || m.Id != village || m.Def == null) return;
            s_askedAt = null;
            if (has) p.Message(MessageHud.MessageType.Center, $"You have a supply crate for {m.Def.Name} already. Take that one down first");
            else Agree(m, s_askedFor, p);
        }

        /// <summary>On the server: does this player have a crate for this village, anywhere?</summary>
        public static bool HasOne(long player, string village)
        {
            var found = new List<ZDO>();
            int at = 0;
            while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(Prefab, found, ref at)) { }
            return RouteRules.HasOne(found.Where(z => z != null && z.IsValid()).Select(z => new KeyValuePair<long, string>(z.GetLong(ZDOVars.s_creator, 0L), z.GetString(K_Terms, ""))), player, village);
        }

        /// <summary>The next crate this player builds is the other end.</summary>
        private static void Agree(VillageMarker m, StageDef route, Player p)
        {
            var t = new RouteTerms { Village = m.Id, Name = m.Def.Name, Seconds = m.Def.RouteDays * World.Day, Pay = route.RoutePay, Get = route.RouteGet };
            p.m_customData[PlayerTerms] = t.Save();
            p.m_customData[PlayerFrom] = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0}:{1:0}:{2:0.###}:{3}", m.Centre.x, m.Centre.z, m.Def.RouteDays, ZNet.instance.GetWorldUID());
            p.Message(MessageHud.MessageType.Center, "Agreed. Now build a supply crate at home (hammer, Misc)");
        }

        /// <summary>The player carries it with them, into other worlds too: there it means nothing.</summary>
        public static bool Agreed(Player p) => p.m_customData.ContainsKey(PlayerTerms) && p.m_customData.TryGetValue(PlayerFrom, out string f) && f.EndsWith(":" + ZNet.instance.GetWorldUID().ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

        private void Awake()
        {
            m_view = GetComponent<ZNetView>();
            m_box = GetComponent<Container>();
            m_piece = GetComponent<Piece>();
            if (m_view == null || !m_view.IsValid()) return;
            WearNTear w = GetComponent<WearNTear>();
            if (w != null) w.m_onDestroyed += Broken;
        }

        private void Update()
        {
            if (m_view == null || !m_view.IsValid() || ZNet.instance == null || !m_view.IsOwner()) { m_ownedSince = -1f; return; }
            if (m_ownedSince < 0f) m_ownedSince = Time.time;
            if (Time.time < m_next) return;
            m_next = Time.time + 3f;
            // a chest reads what's in it a moment after it's there, and after another game had it: not before that
            if (Time.time - m_ownedSince >= 3f) Plugin.Step("a supply crate", Run);
        }

        private RouteTerms Terms
        {
            get
            {
                string text = m_view.GetZDO().GetString(K_Terms, "");
                if (text != m_text) { m_text = text; m_terms = RouteTerms.Read(text); }
                return m_terms;
            }
        }

        private double Back
        {
            get => double.TryParse(m_view.GetZDO().GetString(K_Back, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : 0.0;
            set => m_view.GetZDO().Set(K_Back, value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
        }

        private void Run()
        {
            if (Terms == null) { TakeUp(); return; }
            if (!ModConfig.Routes.Value || m_box == null || m_box.IsInUse()) return;
            m_box.Load(); // what's saved is what counts
            Inventory inv = m_box.GetInventory();
            double was = Back;
            double back = RouteRules.Run(was, World.Now, m_terms.Seconds,
                () =>
                {
                    if (m_terms.Pay.Any(g => Pack.Count(inv, g.Prefab) < g.Count)) return false;
                    foreach (Goods g in m_terms.Pay) Pack.Take(inv, g.Prefab, g.Count);
                    return true;
                },
                () =>
                {
                    if (!Pack.Room(inv, m_terms.Get)) return false;
                    foreach (Goods g in m_terms.Get) Pack.Put(inv, g.Prefab, g.Count);
                    return true;
                });
            if (back != was) Back = back; // the chest saves itself with each change: both in the same frame
        }

        /// <summary>Just built by a player who agreed on a route: that's the one it's for.</summary>
        private void TakeUp()
        {
            Player p = Player.m_localPlayer;
            if (p == null || m_piece == null || !Agreed(p) || m_piece.GetCreator() != p.GetPlayerID() || !p.m_customData.TryGetValue(PlayerTerms, out string text)) return;
            RouteTerms t = RouteTerms.Read(text);
            string[] from = p.m_customData.TryGetValue(PlayerFrom, out string f) ? f.Split(':') : new string[0];
            p.m_customData.Remove(PlayerTerms);
            p.m_customData.Remove(PlayerFrom);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (t == null || from.Length != 4 || !float.TryParse(from[0], System.Globalization.NumberStyles.Float, inv, out float x) || !float.TryParse(from[1], System.Globalization.NumberStyles.Float, inv, out float z) || !float.TryParse(from[2], System.Globalization.NumberStyles.Float, inv, out float days)) return;
            t.Seconds = RouteTerms.TripSeconds(Utils.DistanceXZ(transform.position, new Vector3(x, 0f, z)), days, World.Day);
            m_view.GetZDO().Set(K_Terms, t.Save());
            p.Message(MessageHud.MessageType.Center, $"The route to {t.Name} is set: put in {Say(t.Pay)} for each trip");
        }

        private static string Say(List<Goods> l) => string.Join(", ", l.Select(g => $"{g.Count} {Pack.Name(g.Prefab)}"));

        /// <summary>Under the chest's own words.</summary>
        public string Words()
        {
            if (m_view == null || !m_view.IsValid()) return "";
            RouteTerms t = Terms;
            if (t == null) return "No supply route yet: agree on one in a village, then build a crate";
            string s = $"{t.Name}: {Say(t.Pay)} for {Say(t.Get)}";
            double back = Back, now = World.Now;
            if (!ModConfig.Routes.Value) return s + "\nNo carts are going";
            if (back <= 0) return s + "\nThe cart waits for its load";
            if (now >= back) return s + "\nThe cart is back; it needs an emptier crate";
            return s + $"\nThe cart is back in about {Math.Max(1, (int)Math.Ceiling((back - now) / World.Day * 24.0))} hours of the day's 24";
        }

        /// <summary>Taken down with a cart on its way: what that trip was paid with lies there again.</summary>
        private void Broken()
        {
            if (!m_view.IsValid() || !m_view.IsOwner() || Terms == null || Back <= 0) return;
            foreach (Goods g in m_terms.Pay) Pack.Drop(g.Prefab, g.Count, transform.position + Vector3.up);
        }
    }
}
