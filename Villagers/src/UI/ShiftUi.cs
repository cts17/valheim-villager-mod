using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// A villager's day, evening and night as three slots, the same on every panel: the job's picture with a sun, a setting
    /// sun or a moon in the corner. A click on the first two picks a job; the moon puts a villager on the night watch or
    /// back to bed. The slot of the shift they're in now is lit.
    /// </summary>
    internal static class ShiftUi
    {
        public static readonly Villager.Slot[] Three = { Villager.Slot.Day, Villager.Slot.Evening, Villager.Slot.Night };

        public static string Name(Villager.Slot s) => s == Villager.Slot.Day ? "Day" : s == Villager.Slot.Evening ? "Evening" : s == Villager.Slot.Night ? "Night" : "Helps with";

        // ---------- what a slot holds, and what it may ----------

        /// <summary>The job in a slot, or -1 (in bed, the evening off, nobody to help).</summary>
        public static int JobIn(Villager v, Villager.Slot s) => JobIn(v.Shifts, s);

        public static int JobIn(ShiftRules.Slots t, Villager.Slot s)
        {
            return s == Villager.Slot.Day ? t.Day : s == Villager.Slot.Evening ? t.Evening : s == Villager.Slot.Night ? t.Night : t.Help;
        }

        /// <summary>What can be picked for a slot, -1 (free, or nobody) first where there is one.</summary>
        public static List<int> Choices(Villager.Slot s)
        {
            var l = new List<int>();
            if (s == Villager.Slot.Day) { for (int j = 0; j < Villager.JobCount; j++) if (Villager.Offered(j)) l.Add(j); return l; }
            l.Add(ShiftRules.None);
            l.AddRange(s == Villager.Slot.Evening ? ShiftRules.EveningJobs : s == Villager.Slot.Night ? new[] { ShiftRules.Guard } : ShiftRules.Makers);
            return l;
        }

        /// <summary>What picking it is called: a job's name, "Free" or "Nobody".</summary>
        public static string ChoiceName(Villager.Slot s, int job) =>
            job >= 0 ? Villager.JobName((Villager.JobType)job) : s == Villager.Slot.Evening ? "Free" : s == Villager.Slot.Night ? "Bed" : "Nobody";

        /// <summary>Why this can't be picked ("Opens at Homestead", "Nervous: won't stand guard"), or "".</summary>
        public static string Why(Villager v, Villager.Slot s, int job)
        {
            if (job < 0) return "";
            string closed = v.JobClosed((Villager.JobType)job); // no settlement has opened it for them
            if (closed.Length > 0) return closed;
            if (s == Villager.Slot.Evening) return v.RefusesEvening(job);
            if (s == Villager.Slot.Night) return v.RefusesNight();
            if (s == Villager.Slot.Help && job == v.Shifts.Day) return "their own job";
            return "";
        }

        /// <summary>A choice's hover: its name, why not, or that they'd like it.</summary>
        public static string ChoiceTip(Villager v, Villager.Slot s, int job)
        {
            string name = ChoiceName(s, job), why = Why(v, s, job);
            if (why.Length > 0) return $"{name}\n{why}";
            if (s == Villager.Slot.Evening && job >= 0 && Needs.On && !(job == ShiftRules.Bard && v.Shifts.Day == ShiftRules.Bard))
                return v.WillEvening(job, out Traits.T? t) == ShiftRules.Will.Keen && t.HasValue ? $"{name}\n{Traits.Name(t.Value)}: keen on it"
                    : $"{name}\nThey'd miss their evening off ({-VillagerConfig.EveningJobPenalty.Value:0} happiness)";
            return name;
        }

        /// <summary>The slot's picture: the job's, or a bed; null for a free evening (the slot then says "Free").</summary>
        public static Sprite Picture(ShiftRules.Slots t, Villager.Slot s)
        {
            int j = JobIn(t, s);
            return j >= 0 ? VillagerIcons.Job((Villager.JobType)j)
                : s == Villager.Slot.Day || s == Villager.Slot.Night ? VillagerIcons.Find(VillagerIcons.Bed) : null;
        }

        /// <summary>The hover on a slot.</summary>
        public static void Tip(Villager v, Villager.Slot s, HoverHint h)
        {
            string what = v.SlotText(s), more;
            switch (s)
            {
                case Villager.Slot.Day:
                    more = v.Shifts.Day < 0 ? "Asleep by day, for the night watch\nPick a day job to take them off it" : "Click to pick their day job";
                    break;
                case Villager.Slot.Evening:
                    more = v.Shifts.Evening < 0 ? "The evening off, at the Tavern\nClick to give them an evening job"
                        : (v.EveningsOff ? $"Too unhappy to work evenings now: they take it up again at 60 happiness\n" : "") + "Click to pick another, or give them the evening off";
                    break;
                case Villager.Slot.Night:
                    string no = v.RefusesNight();
                    more = v.Shifts.NightWatch ? "On the night watch, and in bed by day\nClick to give them their nights back"
                        : no.Length > 0 ? no : v.JobClosed(Villager.JobType.Guard).Length > 0 ? "The night watch: " + v.JobClosed(Villager.JobType.Guard)
                        : "Click to put them on the night watch: they'd sleep by day";
                    break;
                default:
                    more = "What they do by day when their own job has nothing for them\nClick to pick another";
                    break;
            }
            h.Set($"{Name(s)}: {what}", more);
        }

        /// <summary>
        /// One slot as a button that keeps itself right: call what's returned with the page's refreshers. The click on the
        /// day, evening and help slots is the panel's own (each has its own picker); the moon's is done here.
        /// </summary>
        public static UiKit.IconButton Make(Transform parent, System.Func<Villager> who, Villager.Slot s, float x, float y, float size, System.Action<UiKit.IconButton> pick, System.Action after,
            out System.Action refresh)
        {
            UiKit.IconButton b = null;
            b = new UiKit.IconButton(parent, null, "", x, y, size, size, () =>
            {
                if (s == Villager.Slot.Night) { who()?.RequestNightToggle(Player.m_localPlayer); after?.Invoke(); }
                else pick(b);
            }, "", UiKit.SizeSmall);
            Image mark = s == Villager.Slot.Help ? null : UiKit.Icon(parent, Mark(s), x + 3f, y + 3f, Mathf.Round(size * 0.3f));
            if (mark != null) mark.raycastTarget = false;
            refresh = () =>
            {
                Villager v = who();
                if (!v || !v.IsValid) return;
                int j = JobIn(v, s);
                b.Set(Picture(v.Shifts, s), v.SlotText(s));
                // off now, though it's set: too unhappy, or not open yet at this tier
                bool off = j >= 0 && s != Villager.Slot.Help && (s == Villager.Slot.Evening && v.EveningsOff || v.JobClosed((Villager.JobType)j).Length > 0);
                b.Dim(off || (j < 0 && s != Villager.Slot.Evening && s != Villager.Slot.Help));
                Tip(v, s, b.Hint);
                UiKit.SetTabSelected(b.B, s != Villager.Slot.Help && Routine.Enabled && v.CurrentMode == Villager.Mode.Work && (int)v.Part == (int)s - 1);
            };
            return b;
        }

        // ---------- the settlement's shifts ----------

        /// <summary>How many of these work by day, in the evening and at night.</summary>
        public static int Count(IEnumerable<Villager> people, Villager.Slot s) =>
            people.Count(v => v.CurrentMode == Villager.Mode.Work && JobIn(v, s) >= 0 && !(s == Villager.Slot.Evening && v.EveningsOff));

        /// <summary>Who does what on a shift: "Cook: Astrid", a line each.</summary>
        public static string Who(IEnumerable<Villager> people, Villager.Slot s)
        {
            var lines = people.Where(v => v.CurrentMode == Villager.Mode.Work && JobIn(v, s) >= 0 && !(s == Villager.Slot.Evening && v.EveningsOff))
                .GroupBy(v => JobIn(v, s)).OrderBy(g => g.Key).Select(g => $"{Villager.JobName((Villager.JobType)g.Key)}: {string.Join(", ", g.Select(v => v.VName).ToArray())}").ToArray();
            return lines.Length > 0 ? string.Join("\n", lines) : "Nobody";
        }

        // ---------- the sun, the setting sun and the moon ----------

        private static readonly Dictionary<Villager.Slot, Sprite> s_marks = new Dictionary<Villager.Slot, Sprite>();

        /// <summary>The mark of a shift, drawn once (the game has no small picture of the sun).</summary>
        public static Sprite Mark(Villager.Slot s)
        {
            if (s_marks.TryGetValue(s, out Sprite had) && had != null) return had;
            const int n = 48, fine = 3; // drawn finer and averaged, for smooth edges
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "vlg_shift_" + s, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            Color ink = s == Villager.Slot.Day ? new Color(1f, 0.82f, 0.35f) : s == Villager.Slot.Evening ? new Color(1f, 0.58f, 0.25f) : new Color(0.78f, 0.86f, 1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float on = 0f, edge = 0f;
                    for (int j = 0; j < fine; j++)
                        for (int i = 0; i < fine; i++)
                        {
                            float u = (x + (i + 0.5f) / fine) / n * 2f - 1f, w = (y + (j + 0.5f) / fine) / n * 2f - 1f;
                            if (Inside(s, u, w)) on++;
                            if (Near(s, u, w)) edge++;
                        }
                    on /= fine * fine; edge /= fine * fine;
                    // a dark rim, so it reads on a light picture as well as on a dark slot
                    float a = Mathf.Max(on, edge * 0.8f);
                    Color c = Color.Lerp(new Color(0.08f, 0.06f, 0.04f), ink, on);
                    c.a = a;
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            Sprite made = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            s_marks[s] = made;
            return made;
        }

        private const float Rim = 0.13f;

        private static bool Near(Villager.Slot s, float u, float w)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                if (Inside(s, u + Mathf.Cos(a) * Rim, w + Mathf.Sin(a) * Rim)) return true;
            }
            return false;
        }

        /// <summary>The shape, on a square from -1 to 1 with up as positive.</summary>
        private static bool Inside(Villager.Slot s, float u, float w)
        {
            if (s == Villager.Slot.Night) // a crescent
                return Dist(u + 0.08f, w) < 0.76f && Dist(u - 0.32f, w - 0.16f) > 0.62f;
            float cy = s == Villager.Slot.Evening ? -0.28f : 0f; // the evening's sun is half gone, over the edge of the sea
            if (s == Villager.Slot.Evening)
            {
                if (w > -0.62f && w < -0.44f) return Mathf.Abs(u) < 0.84f;
                if (w < -0.28f) return false;
            }
            float d = Dist(u, w - cy);
            if (d < 0.40f) return true;
            if (d < 0.54f || d > 0.86f) return false;
            float turn = Mathf.Atan2(w - cy, u) / (Mathf.PI / 4f);
            return Mathf.Abs(turn - Mathf.Round(turn)) * (Mathf.PI / 4f) * d < 0.085f; // eight rays
        }

        private static float Dist(float x, float y) => Mathf.Sqrt(x * x + y * y);
    }
}
