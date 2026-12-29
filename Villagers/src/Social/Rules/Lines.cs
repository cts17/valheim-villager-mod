// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Text;

namespace Villagers
{
    /// <summary>One thing said: by whom (0 = A, 1 = B, 2 = C), the words, and the gestures that go with them.</summary>
    internal struct SpokenLine
    {
        public int Who;
        public string Text;
        public string Emote;    // the speaker's, "" for none ("wave|thumbsup": the first one the body knows)
        public string Listener; // the others', a moment later
    }

    /// <summary>
    /// Something to say: a single remark, or a talk of several lines between two or three people. Used when every fact
    /// it asks for is true and none it rules out is.
    /// </summary>
    internal sealed class Exchange
    {
        public string Id;
        public string Category;
        public string[] Needs;  // facts that must be true
        public string[] Bars;   // facts that must not be
        public SpokenLine[] Lines;
        public int People;      // 1 to 3

        /// <summary>
        /// needs: facts separated by spaces, "!fact" for one that must not hold. Lines: "A: words {emote} {>listener's emote}";
        /// a line with no "A:" is A's.
        /// </summary>
        public static Exchange Parse(string category, int index, string needs, string[] lines)
        {
            var need = new List<string>();
            var bar = new List<string>();
            foreach (string f in needs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (f[0] == '!') bar.Add(f.Substring(1)); else need.Add(f);
            var said = new SpokenLine[lines.Length];
            int people = 1;
            for (int i = 0; i < lines.Length; i++)
            {
                said[i] = ParseLine(lines[i]);
                if (said[i].Who + 1 > people) people = said[i].Who + 1;
            }
            return new Exchange { Id = category + "#" + index, Category = category, Needs = need.ToArray(), Bars = bar.ToArray(), Lines = said, People = people };
        }

        private static SpokenLine ParseLine(string s)
        {
            var l = new SpokenLine { Emote = "", Listener = "" };
            if (s.Length > 2 && s[1] == ':' && s[0] >= 'A' && s[0] <= 'C') { l.Who = s[0] - 'A'; s = s.Substring(2); }
            int open;
            while ((open = s.IndexOf('{')) >= 0)
            {
                int close = s.IndexOf('}', open);
                if (close < 0) throw new FormatException("a gesture isn't closed: " + s);
                string e = s.Substring(open + 1, close - open - 1);
                if (e.StartsWith(">", StringComparison.Ordinal)) l.Listener = e.Substring(1); else l.Emote = e;
                s = s.Remove(open, close - open + 1);
            }
            l.Text = s.Trim();
            return l;
        }

        public bool Fits(HashSet<string> facts)
        {
            foreach (string f in Needs) if (!facts.Contains(f)) return false;
            foreach (string f in Bars) if (facts.Contains(f)) return false;
            return true;
        }

        public bool Asks(string fact) => Array.IndexOf(Needs, fact) >= 0;
    }

    /// <summary>What was said lately, so the same words don't come round again soon.</summary>
    internal sealed class LineMemory
    {
        private readonly int m_keep;
        private readonly Queue<string> m_order = new Queue<string>();
        private readonly Dictionary<string, int> m_age = new Dictionary<string, int>();
        private int m_clock;

        public LineMemory(int keep) { m_keep = keep; }

        public void Said(string id)
        {
            m_age[id] = ++m_clock;
            m_order.Enqueue(id);
            while (m_order.Count > m_keep)
            {
                string old = m_order.Dequeue();
                if (!m_order.Contains(old)) m_age.Remove(old);
            }
        }

        /// <summary>0 for something not said lately, else higher the more recent.</summary>
        public int When(string id) => m_age.TryGetValue(id, out int n) ? n : 0;

        public void Clear() { m_order.Clear(); m_age.Clear(); m_clock = 0; }
    }

    /// <summary>All there is to say, by category, and how one is picked.</summary>
    internal sealed partial class LineBook
    {
        private readonly Dictionary<string, List<Exchange>> m_all = new Dictionary<string, List<Exchange>>();

        public static readonly LineBook Default = Build();

        public IEnumerable<string> Categories => m_all.Keys;
        public IReadOnlyList<Exchange> In(string category) =>
            m_all.TryGetValue(category, out List<Exchange> l) ? l : (IReadOnlyList<Exchange>)new Exchange[0];

        public void Add(string category, string needs, params string[] lines)
        {
            if (!m_all.TryGetValue(category, out List<Exchange> l)) m_all[category] = l = new List<Exchange>();
            l.Add(Exchange.Parse(category, l.Count, needs, lines));
        }

        /// <summary>Several single remarks with the same facts.</summary>
        public void Each(string category, string needs, params string[] remarks)
        {
            foreach (string r in remarks) Add(category, needs, r);
        }

        /// <summary>
        /// Something from the category that fits the facts, for at most this many people. One not said lately if there is
        /// one, else the one said longest ago. The more facts it asks for the likelier it is, so remarks about what is
        /// going on win over small talk without shutting it out. must: only ones that ask for this fact.
        /// </summary>
        public Exchange Pick(string category, HashSet<string> facts, LineMemory memory, Random rng, int people = 1, string must = null)
        {
            if (!m_all.TryGetValue(category, out List<Exchange> l)) return null;
            int total = 0, oldest = int.MaxValue;
            Exchange stale = null;
            var fresh = new List<Exchange>();
            foreach (Exchange x in l)
            {
                if (x.People > people || (must != null && !x.Asks(must)) || !x.Fits(facts)) continue;
                int when = memory != null ? memory.When(x.Id) : 0;
                if (when > 0) { if (when < oldest) { oldest = when; stale = x; } continue; }
                fresh.Add(x);
                total += Weight(x);
            }
            Exchange got = stale;
            if (fresh.Count > 0)
            {
                int roll = rng.Next(total);
                foreach (Exchange x in fresh) if ((roll -= Weight(x)) < 0) { got = x; break; }
            }
            if (got != null) memory?.Said(got.Id);
            return got;
        }

        private static int Weight(Exchange x) => 1 + 2 * x.Needs.Length;

        /// <summary>The words with the names put in ("&lt;b&gt;"); null when a name is missing, so nobody ever says a placeholder.</summary>
        public static string Fill(string text, IDictionary<string, string> names)
        {
            int open = text.IndexOf('<');
            if (open < 0) return text;
            var sb = new StringBuilder();
            int at = 0;
            while (open >= 0)
            {
                int close = text.IndexOf('>', open);
                if (close < 0) return null;
                if (names == null || !names.TryGetValue(text.Substring(open + 1, close - open - 1), out string name) || string.IsNullOrEmpty(name)) return null;
                sb.Append(text, at, open - at).Append(name);
                at = close + 1;
                open = text.IndexOf('<', at);
            }
            return sb.Append(text, at, text.Length - at).ToString();
        }

        /// <summary>How long a line stays over their head: long enough to read it.</summary>
        public static float Seconds(string text) => Math.Max(3f, Math.Min(8f, 1.8f + 0.06f * (text ?? "").Length));

        /// <summary>
        /// What a line of the saga is about, as a fact for picking a talk ("news:raid"), with its names. a and b are the
        /// full names of the two talking: about B it becomes "news:fell:b" and so on; about A, nothing.
        /// </summary>
        public static string News(string entry, string a, string b, IDictionary<string, string> names, string boss = null)
        {
            if (boss != null) { names["boss"] = boss; return "news:boss"; }
            if (entry.StartsWith("A raid", StringComparison.Ordinal)) return "news:raid";
            if (entry.Contains("finished a quest")) return "news:quest";
            int i;
            if ((i = entry.IndexOf(" became friends", StringComparison.Ordinal)) > 0) return Two(entry.Substring(0, i), a, b, names, "news:friends");
            if ((i = entry.IndexOf(" fell out", StringComparison.Ordinal)) > 0) return Two(entry.Substring(0, i), a, b, names, "news:rivals");
            if ((i = entry.IndexOf(" are courting", StringComparison.Ordinal)) > 0) return Two(entry.Substring(0, i), a, b, names, "news:courting");
            if ((i = entry.IndexOf(" are married", StringComparison.Ordinal)) > 0 || (i = entry.IndexOf(" married quietly", StringComparison.Ordinal)) > 0)
                return Two(entry.Substring(0, i), a, b, names, "news:married");
            if ((i = entry.IndexOf(" are blessed with a child, ", StringComparison.Ordinal)) > 0)
            {
                names["what"] = entry.Substring(i + 27);
                return Two(entry.Substring(0, i), a, b, names, "news:child");
            }
            if ((i = entry.IndexOf(" fell", StringComparison.Ordinal)) > 0)
            {
                string kind = About(entry.Substring(0, i), a, b, names, "news:fell");
                if (kind == "news:fell" && entry.Substring(i).StartsWith(" fell to ", StringComparison.Ordinal))
                {
                    names["what"] = entry.Substring(i + 9);
                    return "news:fellto";
                }
                return kind;
            }
            if ((i = entry.IndexOf(" moved in", StringComparison.Ordinal)) > 0) return About(entry.Substring(0, i), a, b, names, "news:newcomer");
            if ((i = entry.IndexOf(" became known as ", StringComparison.Ordinal)) > 0)
            {
                string full = entry.Substring(i + 17);
                int comma = full.IndexOf(',');
                names["full"] = comma > 0 ? full.Substring(0, comma) : full;
                return About(entry.Substring(0, i), a, b, names, "news:byname");
            }
            if ((i = entry.IndexOf(" reached level ", StringComparison.Ordinal)) > 0) return About(entry.Substring(0, i), a, b, names, "news:level");
            return null;
        }

        /// <summary>"Halvard the Woodsman" is Halvard: a saga line may have been written before or after the byname.</summary>
        private static bool Same(string who, string full) =>
            who == full || (full != null && (full.StartsWith(who + " ", StringComparison.Ordinal) || who.StartsWith(full + " ", StringComparison.Ordinal)));

        private static string About(string who, string a, string b, IDictionary<string, string> names, string kind)
        {
            if (Same(who, a)) return null;
            names["who"] = who;
            return Same(who, b) ? kind + ":b" : kind;
        }

        private static string Two(string pair, string a, string b, IDictionary<string, string> names, string kind)
        {
            int and = pair.IndexOf(" and ", StringComparison.Ordinal);
            if (and <= 0) return null;
            string x = pair.Substring(0, and), y = pair.Substring(and + 5);
            if (Same(x, a) || Same(y, a) || Same(x, b) || Same(y, b)) return null;
            names["who"] = x;
            names["other"] = y;
            return kind;
        }
    }
}
