using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Villagers
{
    /// <summary>
    /// Which kind of building a file is, as the building signs have them (RoleSign.Role, by number). In this order: what you
    /// chose in the window, the folder it's in, its #Category line, words in its name, what stands in it, words in its
    /// description. Nothing fits: Other.
    /// </summary>
    internal static class PlanTypes
    {
        public const int Other = 12;

        /// <summary>In the order of RoleSign.Role, Other last. Also how a choice is written in the file of choices.</summary>
        public static readonly string[] Names =
            { "House", "Tavern", "Blacksmith", "Market", "Farm", "Storehouse", "Barracks", "Smelter", "Brewery", "Dock", "ReligiousSite", "Tannery", "Other" };

        private static readonly string[] s_words =
        {
            "house|home|hut|cabin|cottage|longhouse|bedroom|manor|villa|dwelling|residence|bungalow|lodge|shack",
            "tavern|inn|pub|kitchen|cookhouse|hall|longhall|feast|dining|alehouse|canteen|banquet",
            "blacksmith|smith|smithy|forge|armory|armoury|weaponsmith|workshop",
            "market|shop|trader|stall|store front|bazaar|merchant|trading",
            "farm|farmhouse|barn|stable|stables|greenhouse|coop|sty|pigsty|silo|windmill|mill|field|garden|ranch|pen|beehive|apiary",
            "storehouse|storage|warehouse|shed|vault|depot|pantry|granary|stockroom",
            "barracks|barrack|guardhouse|garrison|tower|watchtower|keep|fort|fortress|gatehouse|castle|armsmen|outpost|bastion",
            "smelter|smeltery|kiln|foundry|furnace|refinery",
            "brewery|brewhouse|brewer|meadery|fermentery|fermenting|distillery",
            "dock|docks|keel|harbor|harbour|pier|boathouse|jetty|quay|shipyard|wharf|port|marina",
            "church|chapel|temple|shrine|stave|altar|cathedral|abbey|monastery|sanctuary|religious|nordic shrine",
            "tannery|tanner|leatherworker|leather|tanning",
        };

        /// <summary>A word with a kind of its own when it stands beside another.</summary>
        private static readonly KeyValuePair<string, int>[] s_pairs =
        {
            new KeyValuePair<string, int>("mead hall", 1), new KeyValuePair<string, int>("great hall", 1), new KeyValuePair<string, int>("long house", 0),
            new KeyValuePair<string, int>("boat house", 9), new KeyValuePair<string, int>("guard house", 6), new KeyValuePair<string, int>("farm house", 4),
            new KeyValuePair<string, int>("religious site", 10), new KeyValuePair<string, int>("guard tower", 6), new KeyValuePair<string, int>("watch tower", 6),
            new KeyValuePair<string, int>("brew house", 8), new KeyValuePair<string, int>("store house", 5), new KeyValuePair<string, int>("ware house", 5),
        };

        private static readonly Dictionary<string, int> s_word = Make();

        private static Dictionary<string, int> Make()
        {
            var d = new Dictionary<string, int>();
            for (int i = 0; i < s_words.Length; i++)
                foreach (string w in s_words[i].Split('|')) if (!d.ContainsKey(w)) d[w] = i;
            return d;
        }

        /// <summary>The kind one of these names stands for ("Tavern", "taverns", "Religious site", "Other"), or -1.</summary>
        public static int Parse(string s)
        {
            string k = new string((s ?? "").Where(char.IsLetter).ToArray()).ToLowerInvariant();
            if (k.Length == 0) return -1;
            for (int i = 0; i < Names.Length; i++)
            {
                string n = Names[i].ToLowerInvariant();
                if (k == n || k == n + "s" || (n.EndsWith("y") && k == n.Substring(0, n.Length - 1) + "ies")) return i;
            }
            return -1;
        }

        /// <summary>"The_Sleeping_LoxInn2" as "the sleeping lox inn".</summary>
        public static List<string> Words(string s)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            void Flush() { if (sb.Length > 0) list.Add(sb.ToString().ToLowerInvariant()); sb.Length = 0; }
            char before = ' ';
            foreach (char c in s ?? "")
            {
                if (!char.IsLetter(c)) Flush();
                else
                {
                    if (char.IsUpper(c) && char.IsLower(before)) Flush();
                    sb.Append(c);
                }
                before = c;
            }
            Flush();
            return list;
        }

        /// <summary>The kind words speak of: pairs first, then the last word that names one ("Smith's house" is a house). -1 for none.</summary>
        public static int FromWords(string s)
        {
            List<string> w = Words(s);
            for (int i = 0; i + 1 < w.Count; i++)
                foreach (KeyValuePair<string, int> p in s_pairs) if (p.Key == w[i] + " " + w[i + 1]) return p.Value;
            for (int i = w.Count - 1; i >= 0; i--)
            {
                if (s_word.TryGetValue(w[i], out int k)) return k;
                if (w[i].EndsWith("s") && s_word.TryGetValue(w[i].Substring(0, w[i].Length - 1), out k)) return k;
            }
            return -1;
        }

        /// <summary>A folder above the file named after a kind, the nearest first. -1 for none.</summary>
        public static int FromFolders(string path)
        {
            string[] f = (path ?? "").Replace('\\', '/').Split('/');
            for (int i = f.Length - 2; i >= 0; i--) { int k = Parse(f[i]); if (k >= 0) return k; }
            return -1;
        }

        /// <summary>What stands in it says what it's for. -1 when that's nothing in particular.</summary>
        public static int FromPieces(IDictionary<string, int> pieces)
        {
            int N(params string[] parts)
            {
                int n = 0;
                foreach (KeyValuePair<string, int> kv in pieces)
                    foreach (string p in parts) if (kv.Key.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) { n += kv.Value; break; }
                return n;
            }
            int forge = pieces.TryGetValue("forge", out int f) ? f : 0;
            forge += pieces.TryGetValue("blackforge", out f) ? f : 0;
            int smelt = pieces.Where(x => x.Key == "smelter" || x.Key == "charcoal_kiln" || x.Key == "blastfurnace" || x.Key == "eitrrefinery").Sum(x => x.Value);
            int brew = N("fermenter"), cook = N("cauldron", "cookingstation", "piece_oven"), beds = N("bed") - N("piece_bedroll");
            int arms = N("ArmorStand", "itemstand"), chests = N("piece_chest"), tables = N("piece_table", "table_");
            if (forge > 0 && smelt == 0) return 2;
            if (smelt >= 2 || (smelt > 0 && forge == 0)) return 7;
            if (forge > 0) return 2;
            if (brew >= 3) return 8;
            if (cook > 0 && tables >= 2) return 1;
            if (beds >= 4 && arms >= 4) return 6;
            if (chests >= 8 && beds == 0) return 5;
            if (beds > 0) return 0;
            return -1;
        }

        /// <summary>Everything together. chosen is what was picked in the window, -1 for nothing.</summary>
        public static int Guess(int chosen, string path, string name, string category, string description, IDictionary<string, int> pieces)
        {
            if (chosen >= 0) return chosen;
            int k = FromFolders(path);
            if (k < 0) k = Parse(category);
            if (k < 0) k = FromWords(name);
            if (k < 0) k = FromWords(System.IO.Path.GetFileNameWithoutExtension((path ?? "").Replace('\\', '/')));
            if (k < 0) k = FromPieces(pieces);
            if (k < 0) k = FromWords(First(description));
            return k < 0 ? Other : k;
        }

        /// <summary>A description's first sentence: further on it speaks of anything.</summary>
        private static string First(string s)
        {
            int dot = (s ?? "").IndexOf('.');
            return dot > 0 ? s.Substring(0, dot) : s ?? "";
        }

        /// <summary>The name without what sets its versions apart: "The_Three_Keels_furnished" and "The_Three_Keels" are one building.</summary>
        public static string Base(string name)
        {
            var w = Words(name);
            while (w.Count > 1 && (w[w.Count - 1] == "furnished" || w[w.Count - 1] == "unfurnished" || w[w.Count - 1] == "shell" || w[w.Count - 1] == "empty" || w[w.Count - 1] == "v"))
                w.RemoveAt(w.Count - 1);
            return string.Join(" ", w);
        }

        // ---------- the file of choices ----------

        public static Dictionary<string, int> ReadChoices(string text)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.LastIndexOf('=');
                int k = eq > 0 ? Parse(line.Substring(eq + 1)) : -1;
                if (k >= 0) d[line.Substring(0, eq).Trim()] = k;
            }
            return d;
        }

        public static string WriteChoices(IDictionary<string, int> d)
        {
            var sb = new StringBuilder("# Which kind of building a blueprint is, as chosen in the game. One a line: file name = kind\n# Kinds: " + string.Join(", ", Names) + "\n");
            foreach (KeyValuePair<string, int> kv in d.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)) sb.Append(kv.Key).Append(" = ").Append(Names[kv.Value]).Append('\n');
            return sb.ToString();
        }
    }
}
