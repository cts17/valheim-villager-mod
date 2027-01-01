using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The messages between games. What a player asks of a village goes to the game that runs it (its marker's owner); the answer
    /// goes back to who asked. News of a death or a new companion comes from the game where it happened: that one tells everyone,
    /// and the game that runs the village acts on it.
    /// </summary>
    internal static class Messages
    {
        private const string AnswerRpc = "NPCV_Answer", EventRpc = "NPCV_Event", NewsRpc = "NPCV_News", FeastRpc = "NPCV_Feast", RouteRpc = "NPCV_Route", RouteSaidRpc = "NPCV_RouteSaid";
        private static ZRoutedRpc s_on;

        public static void Tick()
        {
            if (ZRoutedRpc.instance == null || ZRoutedRpc.instance == s_on) return;
            s_on = ZRoutedRpc.instance; // a new one for each world
            s_on.Register<ZPackage>(AnswerRpc, OnAnswer);
            s_on.Register<string, string, string, int, int>(EventRpc, OnEvent);
            s_on.Register<Vector3, string>(NewsRpc, OnNews);
            s_on.Register<Vector3, float>(FeastRpc, OnFeast);
            s_on.Register<string, long>(RouteRpc, OnRoute);
            s_on.Register<string, bool>(RouteSaidRpc, (sender, village, has) => SupplyCrate.Said(village, has));
        }

        /// <summary>To the server: has this player a supply crate for this village already?</summary>
        public static void AskRoute(string village, long player)
        {
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), RouteRpc, village, player);
        }

        private static void OnRoute(long sender, string village, long player)
        {
            if (World.IsServer && ZDOMan.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(sender, RouteSaidRpc, village, SupplyCrate.HasOne(player, village));
        }

        /// <summary>Every player inside this village's feast: as rested as after a good evening at home.</summary>
        public static void Feast(Vector3 at, float radius)
        {
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, FeastRpc, at, radius);
        }

        private static void OnFeast(long sender, Vector3 at, float radius)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || Utils.DistanceXZ(p.transform.position, at) > radius || ObjectDB.instance == null) return;
            StatusEffect rest = p.GetSEMan().GetStatusEffect(SEMan.s_statusEffectRested);
            if (rest == null)
            {
                p.GetSEMan().AddStatusEffect(ObjectDB.instance.GetStatusEffect(SEMan.s_statusEffectRested), true);
                rest = p.GetSEMan().GetStatusEffect(SEMan.s_statusEffectRested);
            }
            if (rest == null || rest.GetRemaningTime() >= 1200f) return;
            rest.m_ttl = 1200f;
            rest.ResetTime();
        }

        /// <summary>what: "fell" or "joined" (who: the slot), "foe" (a: the stage, b: its number).</summary>
        public static void Event(string village, string what, string who, int a, int b)
        {
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, EventRpc, village, what, who, a, b);
        }

        private static void OnEvent(long sender, string village, string what, string who, int a, int b)
        {
            VillageMarker m = VillageMarker.Find(village);
            if (m != null) m.Heard(what, who, a, b);
        }

        /// <summary>said: something for that player to read.</summary>
        public static void Answer(long to, string id, IEnumerable<Goods> goods, string said = "")
        {
            List<Goods> list = goods.ToList();
            var pkg = new ZPackage();
            pkg.Write(id);
            pkg.Write(said ?? "");
            pkg.Write(list.Count);
            foreach (Goods g in list) { pkg.Write(g.Prefab); pkg.Write(g.Count); }
            ZRoutedRpc.instance.InvokeRoutedRPC(to, AnswerRpc, pkg);
        }

        private static void OnAnswer(long sender, ZPackage pkg)
        {
            string id = pkg.ReadString(), said = pkg.ReadString();
            var list = new List<Goods>();
            for (int i = pkg.ReadInt(); i > 0; i--) { string p = pkg.ReadString(); list.Add(new Goods(p, pkg.ReadInt())); }
            Deliveries.Answered(id, list, said);
        }

        /// <summary>Something everyone near should see.</summary>
        public static void News(Vector3 at, string text)
        {
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, NewsRpc, at, text);
        }

        private static void OnNews(long sender, Vector3 at, string text)
        {
            Player p = Player.m_localPlayer;
            if (p != null && text.Length > 0 && Utils.DistanceXZ(p.transform.position, at) < 120f) p.Message(MessageHud.MessageType.Center, text);
        }
    }
}
