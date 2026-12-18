using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A Blacksmith or Tanner calling a worker to its station: for an upgrade it has worked there, or to mend gear that's
    /// broken. The smith stays at its forge or bench; the worker leaves its job, walks over and waits beside the smith
    /// until it's done (or the call runs out). Both are run on the same game (the smith only calls workers it runs).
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

        /// <summary>How near the smith the worker has to be for the work to be done.</summary>
        public const float Near = 3f;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld() => s_calls.Clear();

        /// <summary>The smith asks (again every frame it waits): the call lasts a few seconds past the last ask.</summary>
        public static void Ask(Villager worker, Villager smith, string why)
        {
            if (worker == null || smith == null) return;
            int id = worker.GetInstanceID();
            if (!s_calls.TryGetValue(id, out Call c)) s_calls[id] = c = new Call();
            c.Smith = smith;
            c.Why = why;
            c.Until = Time.time + 8f;
        }

        public static void Done(Villager worker)
        {
            if (worker != null) s_calls.Remove(worker.GetInstanceID());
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
