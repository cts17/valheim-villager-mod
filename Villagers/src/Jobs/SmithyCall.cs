using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A Blacksmith or Tanner calling a worker to its station: for an upgrade it has worked there, or to mend gear that's
    /// broken. The smith stays at its forge or bench; the worker leaves its job, walks over and waits beside the smith
    /// until it's done (or the call runs out). When another game runs the worker (the server runs one of the two: see
    /// Net.WorksWith), the call, the fitting and its answer go by message, since only that game may move them or change
    /// what's in their pack.
    /// </summary>
    internal static class SmithyCall
    {
        private class Call
        {
            public Villager Smith;
            public string Why;
            public float Until;
        }

        private static readonly Dictionary<int, Call> s_calls = new Dictionary<int, Call>();

        private const string AskRpc = "VLG_SmithCall", DoneRpc = "VLG_SmithDone", FitRpc = "VLG_SmithFit", FittedRpc = "VLG_SmithFitted";

        /// <summary>Workers called on another game, and when to call again.</summary>
        private static readonly Dictionary<int, float> s_askAgain = new Dictionary<int, float>();
        /// <summary>What another game answered about an upgrade: worker, item and quality -> fitted or not.</summary>
        private static readonly Dictionary<string, bool> s_fitted = new Dictionary<string, bool>();

        /// <summary>How near the smith the worker has to be for the work to be done.</summary>
        public const float Near = 3f;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_calls.Clear();
            s_askAgain.Clear();
            s_fitted.Clear();
        }

        /// <summary>The messages, on every villager (the worker's side, except the answer).</summary>
        internal static void Register(Villager w)
        {
            w.m_nview.Register<ZDOID, string>(AskRpc, (s, smith, why) => { if (w.IsRunHere) Called(w, Net.Find<Villager>(smith), why); });
            w.m_nview.Register(DoneRpc, s => s_calls.Remove(w.GetInstanceID()));
            w.m_nview.Register<string, int, string>(FitRpc, (s, item, from, smith) =>
            {
                if (w.IsRunHere) w.m_nview.InvokeRPC(s, FittedRpc, item, from, Fit(w, item, from, smith));
            });
            w.m_nview.Register<string, int, bool>(FittedRpc, (s, item, from, ok) => { if (w.IsValid) s_fitted[FitKey(w, item, from)] = ok; });
        }

        /// <summary>The smith asks (again every frame it waits): the call lasts a few seconds past the last ask.</summary>
        public static void Ask(Villager worker, Villager smith, string why)
        {
            if (worker == null || smith == null || !worker.IsValid || !smith.IsValid) return;
            if (worker.IsRunHere) { Called(worker, smith, why); return; }
            int id = worker.GetInstanceID();
            if (s_askAgain.TryGetValue(id, out float at) && Time.time < at) return;
            s_askAgain[id] = Time.time + 2f;
            worker.m_nview.InvokeRPC(AskRpc, smith.Zdo.m_uid, why);
        }

        /// <summary>On the game that runs the worker.</summary>
        private static void Called(Villager worker, Villager smith, string why)
        {
            if (!smith) return;
            int id = worker.GetInstanceID();
            if (!s_calls.TryGetValue(id, out Call c)) s_calls[id] = c = new Call();
            c.Smith = smith;
            c.Why = why;
            c.Until = Time.time + 8f;
        }

        public static void Done(Villager worker)
        {
            if (worker == null) return;
            int id = worker.GetInstanceID();
            s_calls.Remove(id);
            if (s_askAgain.Remove(id) && worker.IsValid && !worker.IsRunHere) worker.m_nview.InvokeRPC(DoneRpc);
        }

        // ---------- fitting an upgrade ----------

        /// <summary>
        /// On the game that runs the worker: the item goes up one quality in their pack, mended too. False when it isn't
        /// there at that quality any more, or a player has the pack open.
        /// </summary>
        public static bool Fit(Villager w, string prefab, int from, string smith)
        {
            if (!w.IsRunHere || !w.PackReady) return false;
            ItemDrop.ItemData item = null;
            foreach (ItemDrop.ItemData it in w.Pack.GetAllItems())
                if (it.m_quality == from && from < it.m_shared.m_maxQuality && ItemUtil.PrefabName(it) == prefab && (item == null || (it.m_equipped && !item.m_equipped)))
                    item = it;
            if (item == null) return false;
            item.m_quality = from + 1;
            item.m_durability = item.GetMaxDurability();
            w.Pack.Changed();
            w.SetStatus($"{smith} upgraded my {Loc.Of(item.m_shared.m_name)}");
            return true;
        }

        private static string FitKey(Villager w, string prefab, int from) => $"{w.Zdo.m_uid}/{prefab}/{from}";

        /// <summary>Asks the game that runs the worker to fit it. The answer comes a moment later: see Fitted.</summary>
        public static void AskFit(Villager w, string prefab, int from, string smith)
        {
            s_fitted.Remove(FitKey(w, prefab, from));
            w.m_nview.InvokeRPC(FitRpc, prefab, from, smith);
        }

        /// <summary>That game's answer, once: null while there's none.</summary>
        public static bool? Fitted(Villager w, string prefab, int from)
        {
            string key = FitKey(w, prefab, from);
            if (!s_fitted.TryGetValue(key, out bool ok)) return null;
            s_fitted.Remove(key);
            return ok;
        }

        /// <summary>The worker is beside the smith.</summary>
        public static bool Here(Villager worker, Villager smith) =>
            worker && smith && Vector3.Distance(worker.transform.position, smith.transform.position) <= Near;

        /// <summary>
        /// The worker's side, run before its job: walks to the smith who called and waits there. True while answering.
        /// </summary>
        public static bool Tick(Villager w, float dt)
        {
            if (s_calls.Count == 0 || !s_calls.TryGetValue(w.GetInstanceID(), out Call c)) return false;
            if (Time.time > c.Until || !c.Smith || !c.Smith.IsValid || c.Smith == w) { s_calls.Remove(w.GetInstanceID()); return false; }
            Vector3 at = c.Smith.transform.position;
            if (Vector3.Distance(w.transform.position, at) > Near - 0.6f)
            {
                w.SetStatus($"going to {c.Smith.VName} for {c.Why}");
                w.MoveTo(at, Near - 0.8f, dt);
                return true;
            }
            w.StopMoving();
            w.m_ai.LookAt(at + Vector3.up * 1.4f);
            w.SetStatus($"with {c.Smith.VName} for {c.Why}");
            return true;
        }
    }
}
