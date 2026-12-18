using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.71.0: evening pastimes. After work, instead of only sitting at the Tavern, each worker picks one thing to do for
    /// the evening, by their traits, and keeps it all evening:
    ///
    ///   Toast    round the settlement's fire, raising a drink now and then (to the fallen, if anyone fell lately).
    ///            Sociable, cheerful and hard-drinking villagers like it most; teetotallers never.
    ///   Spar     at a training dummy if the settlement has one (a building piece with "dummy" in its name), else
    ///            with another villager who's sparring tonight, near the fire: swings, no damage.
    ///            Strong, confident, nimble and protective villagers like it most.
    ///   Stories  round the fire: the most experienced storyteller there tells tales (of the settlement's saga too),
    ///            the others listen and laugh. Mentors, intelligent and curious villagers like it most.
    ///   Quiet    the Tavern as before (a chair, or standing). Loners and grumpy villagers like it most.
    ///
    /// The pick comes from the villager's id and the day, so every game agrees who spars with whom. Without a burning
    /// fire in the settlement toasts and stories become a quiet evening. An evening spent on a pastime cheers them
    /// (PastimeCheer). Our own code; evening gatherings are an idea from colony games and other mods' public pages.
    /// </summary>
    internal class Pastimes
    {
        public enum Kind { Quiet, Toast, Spar, Stories, Listen } // 0.119.0: listen to the Bard

        private readonly Villager V;
        private int m_day = -1;
        private Kind m_kind;
        private float m_nextAct, m_spent;
        private bool m_cheered;
        private string m_status = "";

        public Pastimes(Villager v) { V = v; }

        public static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;

        public static Kind Pick(Villager v, int day)
        {
            if (!VillagerConfig.Pastimes.Value || !v.IsValid) return Kind.Quiet;
            float toast = 3f, spar = 2f, stories = 2f, quiet = 2f;
            float listen = BardJob.Present(v.Center, v.Radius) ? 2f : 0f; // 0.119.0: only where a Bard works
            foreach (Traits.T t in Traits.Of(v))
                switch (t)
                {
                    case Traits.T.Sociable: toast += 4f; stories += 1f; if (listen > 0f) listen += 2f; break;
                    case Traits.T.Cheerful: toast += 3f; if (listen > 0f) listen += 2f; break;
                    case Traits.T.HeavyDrinker: toast += 4f; break;
                    case Traits.T.Teetotal: toast = 0f; break;
                    case Traits.T.Strong: spar += 4f; break;
                    case Traits.T.Confident: spar += 3f; break;
                    case Traits.T.Nimble: spar += 2f; break;
                    case Traits.T.Protective: spar += 2f; break;
                    case Traits.T.Weak: case Traits.T.Frail: case Traits.T.Lazy: spar = Mathf.Max(0.5f, spar - 1.5f); break;
                    case Traits.T.Mentor: stories += 4f; break;
                    case Traits.T.Intelligent: stories += 3f; break;
                    case Traits.T.Curious: stories += 3f; if (listen > 0f) listen += 2f; break;
                    case Traits.T.Loner: quiet += 5f; toast = Mathf.Max(0f, toast - 2f); break;
                    case Traits.T.Grumpy: quiet += 3f; break;
                    case Traits.T.Patient: quiet += 1f; break;
                }
            var rng = new System.Random((int)(v.Zdo.m_uid.ID * 7919u) ^ (day * 104729));
            float roll = (float)rng.NextDouble() * (toast + spar + stories + quiet + listen);
            if ((roll -= toast) < 0f) return Kind.Toast;
            if ((roll -= spar) < 0f) return Kind.Spar;
            if ((roll -= stories) < 0f) return Kind.Stories;
            if ((roll -= listen) < 0f) return Kind.Listen;
            return Kind.Quiet;
        }

        public static string Label(Kind k) =>
            k == Kind.Toast ? "toasting at the fire" : k == Kind.Spar ? "sparring" : k == Kind.Stories ? "telling stories at the fire"
            : k == Kind.Listen ? "listening to the Bard" : "a quiet evening";

        public void Reset() { m_day = -1; m_spent = 0f; m_cheered = false; m_status = ""; }

        public string Status => m_status;

        /// <summary>From the evening routine. False: a quiet evening (the Tavern), as before.</summary>
        public bool Tick(float dt)
        {
            int day = Today;
            if (day != m_day) { m_day = day; m_kind = Pick(V, day); m_spent = 0f; m_cheered = false; m_nextAct = Time.time + Random.Range(3f, 8f); }
            if (m_kind == Kind.Quiet || !V.HasHome || V.Job == Villager.JobType.Bard) return false;
            bool busy;
            switch (m_kind)
            {
                case Kind.Toast: busy = Toast(dt); break;
                case Kind.Spar: busy = Spar(dt); break;
                case Kind.Listen: busy = Listen(dt); break;
                default: busy = Stories(dt); break;
            }
            if (!busy) return false;
            m_spent += dt;
            if (!m_cheered && m_spent > 60f && VillagerConfig.PastimeCheer.Value > 0f && V.IsRunHere)
            {
                m_cheered = true;
                Mood.Add(V, Mood.Pastime, "a good evening", VillagerConfig.PastimeCheer.Value, 1f); // 0.125.0: remembered for a day
            }
            return true;
        }

        // ---------- places ----------

        private static bool IsHearth(Fireplace f)
        {
            if (f == null || f.m_nview == null || !f.m_nview.IsValid() || !f.IsBurning()) return false;
            string n = f.gameObject.name.ToLowerInvariant();
            return !(n.Contains("torch") || n.Contains("sconce") || n.Contains("lantern") || n.Contains("candle") || n.Contains("lamp"));
        }

        /// <summary>The settlement's evening fire: a burning one in the Tavern, else the one nearest the settlement stone.</summary>
        public static Fireplace Fire(Villager v)
        {
            List<Fireplace> fires = Scan.Of<Fireplace>(v.Center, v.Radius).Where(IsHearth).ToList();
            if (fires.Count == 0) return null;
            Settlement s = Settlement.For(v.Center, v.Radius);
            Fireplace tavern = fires.FirstOrDefault(f => { RoleSign b = s.BuildingAt(f.transform.position); return b != null && b.CurrentRole == RoleSign.Role.Tavern; });
            return tavern ?? fires.OrderBy(f => Vector3.Distance(f.transform.position, v.Center)).First();
        }

        private static Piece Dummy(Villager v) =>
            Settlement.For(v.Center, v.Radius).Pieces.FirstOrDefault(p => p != null && p.gameObject.name.IndexOf("dummy", System.StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>Villagers of this settlement who picked this pastime tonight and are in their evening, by id.</summary>
        private List<Villager> Fellows(Kind k)
        {
            Vector3 home = V.HomePos;
            return Villager.Instances.Where(o => o && o.IsValid && o.CurrentMode == Villager.Mode.Work && o.HasHome && Vector3.Distance(o.HomePos, home) < 1f
                    && !o.IsDown && Routine.PhaseOf(o) == Routine.Phase.Evening && Pick(o, m_day) == k)
                .OrderBy(o => o.Zdo.m_uid.ID).ToList();
        }

        /// <summary>A place in the ring round the fire, a different one for each villager.</summary>
        private Vector3 RingSpot(Fireplace fire)
        {
            float a = (V.Zdo.m_uid.ID % 12) * 30f;
            return fire.transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 2.4f;
        }

        private bool GoTo(Vector3 spot, float dt, string going)
        {
            if (Vector3.Distance(V.transform.position, spot) <= 1.2f) { V.StopMoving(); return true; }
            if (V.m_pose.Active) V.m_pose.Release(true);
            m_status = going;
            V.MoveTo(spot, 0.8f, dt);
            return false;
        }

        // ---------- toast ----------

        private static readonly string[] ToastLines =
        {
            "Skål!", "To full chests and dry boots!", "To Odin, who sees all!", "To the hands that built this place!",
            "May your axe stay sharp and your mead stay cold!", "Another round, before the night gets cold!", "To good neighbours!",
        };

        private bool Toast(float dt)
        {
            Fireplace fire = Fire(V);
            if (fire == null) return false;
            if (!GoTo(RingSpot(fire), dt, "evening: going to the fire for a drink")) return true;
            V.Face(fire.transform.position - V.transform.position);
            m_status = "evening: toasting at the fire";
            if (Time.time < m_nextAct || !V.IsRunHere) return true;
            m_nextAct = Time.time + Random.Range(18f, 35f);
            Emotes.Play(V, "toast");
            if (Random.value < 0.6f) Speech.Say(V, ToastLine());
            return true;
        }

        private string ToastLine()
        {
            SettlementBanner b = SettlementBanner.FindAtHome(V.HomePos);
            if (b != null && Random.value < 0.4f)
            {
                foreach (Saga.Entry e in Saga.Recent(b, 3).AsEnumerable().Reverse())
                {
                    int fell = e.Text.IndexOf(" fell", System.StringComparison.Ordinal);
                    if (fell > 0) return $"To {e.Text.Substring(0, fell)}, who fell. We remember!";
                    string boss = Saga.BossOf(e.Text);
                    if (boss != null) return $"To whoever brought down {boss}!";
                    if (e.Text.StartsWith("A raid")) return "To everyone who stood when the raid came!";
                }
            }
            return ToastLines[Random.Range(0, ToastLines.Length)];
        }

        // ---------- spar ----------

        private bool Spar(float dt)
        {
            Piece dummy = Dummy(V);
            if (dummy != null)
            {
                Vector3 front = dummy.transform.position + dummy.transform.forward * 1.6f;
                if (!GoTo(front, dt, "evening: off to the training dummy")) return true;
                V.Face(dummy.transform.position - V.transform.position);
                m_status = "evening: practising on the training dummy";
                Swing(1.6f, 3f);
                return true;
            }
            List<Villager> sparrers = Bonds.Pairs(Fellows(Kind.Spar)); // 0.125.0: friends together, rivals apart
            int i = sparrers.IndexOf(V);
            if (i < 0) return false;
            int partnerIdx = i % 2 == 0 ? i + 1 : i - 1;
            if (partnerIdx >= sparrers.Count) return Toast(dt); // nobody to spar with tonight
            Villager partner = sparrers[partnerIdx];
            Fireplace fire = Fire(V);
            Vector3 centre = (fire != null ? fire.transform.position : V.HomePos) + Quaternion.Euler(0f, (i / 2) * 72f + 20f, 0f) * Vector3.forward * 7f;
            Vector3 side = Quaternion.Euler(0f, (i / 2) * 72f + 110f, 0f) * Vector3.forward;
            Vector3 mine = centre + side * (i % 2 == 0 ? 1.1f : -1.1f);
            if (!GoTo(mine, dt, $"evening: going to spar with {partner.VName}")) return true;
            V.Face(partner.transform.position - V.transform.position);
            m_status = $"evening: sparring with {partner.VName}";
            if (Vector3.Distance(partner.transform.position, V.transform.position) < 3.5f)
            {
                Swing(2.2f, 4f);
                Bonds.Shared(V, partner, Bonds.Event.Spar);
            }
            return true;
        }

        private void Swing(float min, float max)
        {
            if (Time.time < m_nextAct || !V.IsRunHere) return;
            m_nextAct = Time.time + Random.Range(min, max);
            ItemDrop.ItemData w = V.m_humanoid.GetCurrentWeapon();
            string anim = w != null && w.m_shared.m_attack != null ? w.m_shared.m_attack.m_attackAnimation : "";
            if (V.m_humanoid.m_zanim != null && !string.IsNullOrEmpty(anim)) V.m_humanoid.m_zanim.SetTrigger(anim); // the swing only, no hit
            if (Random.value < 0.08f) Emotes.Play(V, Random.value < 0.5f ? "challenge" : "flex");
        }

        // ---------- stories ----------

        private static readonly string[] Tales =
        {
            "Did I ever tell you about the troll that stole my boots? Walked off with them, it did. Left me the socks.",
            "My grandmother wrestled a boar once. The boar lost. So did the fence.",
            "They say the trees in the Black Forest whisper. I say that's just the greydwarfs, gossiping.",
            "Once I sailed so far west the sea turned to mist, and the mist had teeth.",
            "There's a stone in the mountains that hums when wolves are near. Don't ask how I know.",
            "A dwarf once traded me a single copper nail for my best axe. Best nail I ever owned.",
            "In the swamp, keep your torch high and your feet dry. I did neither. Hence the cough.",
            "The ravens told me something once. I've forgotten what. It seemed important at the time.",
            "Never wake a sleeping troll. Unless you're very fast. I am not very fast.",
            "When I was young, the winters were so cold the fires froze. True story.",
            "The trick to a good mead is patience. And honey. Mostly honey.",
            "I met a fisherman who swore he'd caught a serpent. Showed me a scale as big as a shield.",
        };

        private bool Stories(float dt)
        {
            Fireplace fire = Fire(V);
            if (fire == null) return false;
            if (!GoTo(RingSpot(fire), dt, "evening: going to the fire for stories")) return true;
            List<Villager> circle = Fellows(Kind.Stories).Where(o => Vector3.Distance(o.transform.position, fire.transform.position) < 5f).ToList();
            Villager teller = circle.OrderByDescending(Leveling.Level).ThenBy(o => o.Zdo.m_uid.ID).FirstOrDefault() ?? V;
            // 0.119.0: no tales over the music: the circle waits while a Bard plays near the fire.
            if (BardMusic.PlayingNear(fire.transform.position, 20f) != null)
            {
                V.Face(fire.transform.position - V.transform.position);
                m_status = "evening: at the fire, listening to the music";
                return true;
            }
            if (teller == V)
            {
                V.Face(fire.transform.position - V.transform.position);
                m_status = circle.Count > 1 ? "evening: telling stories at the fire" : "evening: telling stories to the fire";
                if (Time.time < m_nextAct || !V.IsRunHere) return true;
                m_nextAct = Time.time + Random.Range(14f, 24f);
                Speech.Say(V, Tale());
                return true;
            }
            V.Face(teller.transform.position - V.transform.position);
            m_status = $"evening: listening to {teller.VName}'s stories";
            if (Time.time < m_nextAct || !V.IsRunHere) return true;
            m_nextAct = Time.time + Random.Range(16f, 40f);
            if (Random.value < 0.5f) Emotes.Play(V, Random.value < 0.7f ? "laugh" : "cheer");
            return true;
        }

        // ---------- 0.119.0: listen to the Bard ----------

        private bool Listen(float dt)
        {
            Villager bard = BardMusic.PlayingFor(V.HomePos);
            if (bard == null) return false; // no music tonight (yet): a quiet evening
            float a = (V.Zdo.m_uid.ID % 10) * 36f;
            Vector3 spot = bard.transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (3f + (V.Zdo.m_uid.ID % 3));
            if (!GoTo(spot, dt, $"evening: going to hear {bard.VName} play")) return true;
            V.Face(bard.transform.position - V.transform.position);
            m_status = $"evening: listening to {bard.VName} play";
            if (Time.time < m_nextAct || !V.IsRunHere) return true;
            m_nextAct = Time.time + Random.Range(20f, 45f);
            if (Random.value < 0.4f) Emotes.Play(V, Random.value < 0.7f ? "cheer" : "toast");
            return true;
        }

        private string Tale()
        {
            SettlementBanner b = SettlementBanner.FindAtHome(V.HomePos);
            if (b != null && Random.value < 0.35f)
            {
                List<Saga.Entry> past = Saga.Entries(b);
                if (past.Count > 0)
                {
                    Saga.Entry e = past[Random.Range(0, past.Count)];
                    int ago = Today - e.Day;
                    string when = ago <= 0 ? "Just today" : ago == 1 ? "Only yesterday" : $"{ago} days ago";
                    return $"{when}... {e.Text}. I was there, you know.";
                }
            }
            return Tales[Random.Range(0, Tales.Length)];
        }
    }
}
