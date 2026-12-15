using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.100.3: a newcomer asks to join instead of moving straight in. They wait by the settlement stone, still a stranger,
    /// for up to two days. The settlement's owner (or anyone the ward there lets in) presses E to let them stay, and they
    /// join as before (free, in a free bed, with the job the settlement has fewest of); Shift+E sends them away, and they're
    /// an ordinary wandering stranger after that. Nobody else can hire them while they ask.
    /// </summary>
    internal static class Petition
    {
        private static readonly int K_Home = "vlg_pet_home".GetStableHashCode();
        private static readonly int K_Owner = "vlg_pet_owner".GetStableHashCode();
        private static readonly int K_OwnerName = "vlg_pet_ownername".GetStableHashCode();
        private static readonly int K_Job = "vlg_pet_job".GetStableHashCode();
        private static readonly int K_Day = "vlg_pet_day".GetStableHashCode();
        public const string Rpc = "VLG_Petition";
        public const int WaitDays = 2;

        public static bool Asking(Villager v) => v != null && v.IsValid && v.CurrentMode == Villager.Mode.Wild && v.Zdo.GetLong(K_Owner, 0L) != 0L;
        public static Vector3 Home(Villager v) => v.Zdo.GetVec3(K_Home, Vector3.zero);
        public static string OwnerName(Villager v) => v.Zdo.GetString(K_OwnerName, "someone");
        public static Villager.JobType Job(Villager v) => (Villager.JobType)v.Zdo.GetInt(K_Job, 0);

        /// <summary>Where they wait: a few metres from the stone.</summary>
        public static Vector3 WaitSpot(Villager v)
        {
            Vector3 h = Home(v);
            Vector3 d = v.transform.position - h; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
            return h + d.normalized * 4f;
        }

        /// <summary>On the newcomer's own game, once they're set up.</summary>
        public static void Start(Villager v, long owner, string ownerName, Vector3 home, Villager.JobType job)
        {
            ZDO z = v.Zdo;
            z.Set(K_Home, home);
            z.Set(K_Owner, owner);
            z.Set(K_OwnerName, ownerName ?? "");
            z.Set(K_Job, (int)job);
            z.Set(K_Day, EnvMan.instance != null ? EnvMan.instance.GetDay() : 0);
            v.ApplyModeToAI();
        }

        private static void Clear(Villager v)
        {
            ZDO z = v.Zdo;
            z.Set(K_Owner, 0L);
            z.Set(K_Home, Vector3.zero);
            v.ApplyModeToAI();
        }

        public static bool MayAnswer(Villager v, Player p) =>
            p != null && (p.GetPlayerID() == v.Zdo.GetLong(K_Owner, 0L) || PrivateArea.CheckAccess(Home(v), 0f, false, false));

        /// <summary>From E (yes) or Shift+E (no) on them.</summary>
        public static void Answer(Villager v, Player p, bool yes)
        {
            if (!MayAnswer(v, p))
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} is asking {OwnerName(v)} to join their settlement");
                return;
            }
            v.m_nview.InvokeRPC(Rpc, yes ? 1 : 0);
            p.Message(MessageHud.MessageType.Center, yes ? $"{v.VName} moves into the settlement" : $"You send {v.VName} on their way");
        }

        public static void RPC_Answer(Villager v, int yes)
        {
            if (!v.IsRunHere || !Asking(v)) return;
            Vector3 home = Home(v);
            if (yes == 0)
            {
                Speech.Say(v, "Fair enough. I'll try my luck elsewhere.");
                Clear(v);
                return;
            }
            long owner = v.Zdo.GetLong(K_Owner, 0L);
            string ownerName = OwnerName(v);
            Villager.JobType job = Job(v);
            Clear(v);
            v.JoinAsNewcomer(owner, ownerName, home, job);
            Newcomers.Arrived++;
            Speech.Say(v, "Thank you. I won't let you down.");
            Plugin.Log.LogInfo($"Villagers: {v.VName} was let into the settlement at {home:F0} as a {Villager.JobName(job)}");
            Saga.Note(home, $"{v.VName} moved in, a stranger looking for a home"); // 0.70.0
        }

        /// <summary>Once a minute on each game, for the newcomers it runs: two days without an answer and they move on.</summary>
        public static void Expire()
        {
            if (EnvMan.instance == null) return;
            int day = EnvMan.instance.GetDay();
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsRunHere || !Asking(v)) continue;
                if (day - v.Zdo.GetInt(K_Day, day) < WaitDays) continue;
                Speech.Say(v, "No answer, then. I'll move on.");
                Clear(v);
            }
        }

        /// <summary>Someone is already asking to join this settlement.</summary>
        public static bool Pending(Vector3 home)
        {
            foreach (Villager v in Villager.Instances)
                if (v && Asking(v) && (Home(v) - home).sqrMagnitude < 1f) return true;
            return false;
        }

        public static string Hover(Villager v)
        {
            string s = $"\n<color=#ffd27f>Asking to join {OwnerName(v)}'s settlement as a {Villager.JobName(Job(v)).ToLowerInvariant()}</color>";
            if (MayAnswer(v, Player.m_localPlayer))
                s += "\n[<color=yellow><b>$KEY_Use</b></color>] Let them stay (free)"
                   + "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Send them away";
            return s;
        }
    }
}
