using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a villager shows, for looks only. Armour, set bonuses and weight always come
    /// from what they really have equipped.
    ///
    /// Each job has a look (villagers.looks.yaml: helmet, chest, legs and cape, each an item and maybe a colour). Guards
    /// and villagers out with you show their real gear; so does anyone fighting, until a few seconds after. A piece you
    /// picked for a villager (vlg_show_*) comes before the job's.
    ///
    /// Whoever runs the villager works out what shows and saves it on them (vlg_look_* the item, vlg_tint_* the colour);
    /// every PC draws from those, so everyone sees the same. A colour is laid on by recolouring the piece's main colour
    /// (Tints): trim, metal and stitching of other colours stay as they are.
    /// </summary>
    internal class Looks
    {
        public const string FileName = "villagers.looks.yaml";
        /// <summary>"none" in a slot: nothing shows there (looks only).</summary>
        internal const int NoneHash = -2;
        public static readonly string[] Slots = { "helmet", "chest", "legs", "cape" };
        internal static readonly int[] K_Look =
        {
            "vlg_look_helmet".GetStableHashCode(), "vlg_look_chest".GetStableHashCode(),
            "vlg_look_legs".GetStableHashCode(), "vlg_look_cape".GetStableHashCode(),
        };
        internal static readonly int[] K_Tint =
        {
            "vlg_tint_helmet".GetStableHashCode(), "vlg_tint_chest".GetStableHashCode(),
            "vlg_tint_legs".GetStableHashCode(), "vlg_tint_cape".GetStableHashCode(),
        };

        public class Piece { public string Item = ""; public int Rgb; } // Rgb: 0 none, else 0x1000000 | rrggbb
        public class Look { public readonly List<Piece>[] Options = { new List<Piece>(), new List<Piece>(), new List<Piece>(), new List<Piece>() }; }

        public bool JobLooks = true, RealGearInFight = true, GuardsReal = true, FollowersReal = true;
        public float FightHold = 8f;
        public readonly Dictionary<Villager.JobType, Look> Jobs = new Dictionary<Villager.JobType, Look>();
        public string Text = "";

        private static readonly ServerFile<Looks> s_file = new ServerFile<Looks>(FileName, "looks", "VLG_LooksAsk", "VLG_LooksText",
            () => DefaultText, Parse, c => c.Text, c => $"{c.Jobs.Count} job looks");

        public static Looks Current => s_file.Current ?? new Looks();
        public static void Register() => s_file.Register();
        public static void ServerTick() => s_file.ServerTick();
        public static void Tick() => s_file.Tick();
        internal static void ResetWorld() { s_file.ResetWorld(); s_fightUntil.Clear(); }

        // ---------- colours ----------

        internal static readonly Dictionary<string, Color> Named = new Dictionary<string, Color>
        {
            ["red"] = new Color(0.62f, 0.12f, 0.10f), ["darkred"] = new Color(0.38f, 0.07f, 0.06f), ["orange"] = new Color(0.85f, 0.42f, 0.10f),
            ["amber"] = new Color(0.78f, 0.52f, 0.14f), ["yellow"] = new Color(0.88f, 0.74f, 0.20f), ["gold"] = new Color(0.80f, 0.62f, 0.18f),
            ["green"] = new Color(0.22f, 0.45f, 0.16f), ["palegreen"] = new Color(0.62f, 0.78f, 0.55f), ["teal"] = new Color(0.12f, 0.48f, 0.48f),
            ["blue"] = new Color(0.14f, 0.26f, 0.62f), ["darkblue"] = new Color(0.08f, 0.12f, 0.36f), ["purple"] = new Color(0.40f, 0.16f, 0.52f),
            ["brown"] = new Color(0.40f, 0.25f, 0.13f), ["black"] = new Color(0.10f, 0.10f, 0.10f), ["grey"] = new Color(0.50f, 0.50f, 0.50f),
            ["white"] = new Color(0.92f, 0.90f, 0.86f),
        };

        // ---------- the dye palette: 12 dyes in 5 shades, the Looks window's swatches ----------

        /// <summary>The dyes, left to right: name, hue (degrees) and saturation (%).</summary>
        internal static readonly string[] DyeNames = { "madder", "rust", "weld", "olive", "moss", "sea", "woad", "indigo", "heather", "berry", "walnut", "undyed" };
        internal static readonly string[] DyeColours = { "Red", "Rust", "Gold", "Olive", "Green", "Teal", "Blue", "Indigo", "Purple", "Rose", "Brown", "Grey" };
        private static readonly float[] DyeHue = { 356f, 18f, 42f, 68f, 125f, 172f, 208f, 234f, 278f, 332f, 28f, 40f };
        private static readonly float[] DyeSat = { 52f, 55f, 58f, 38f, 32f, 38f, 45f, 38f, 30f, 40f, 32f, 6f };
        /// <summary>The shades, top to bottom: name and lightness (%).</summary>
        // pale (too near light in game) is gone; rich is mid's lightness a little darker with stronger colour
        internal static readonly string[] ShadeNames = { "light", "mid", "rich", "deep", "dark" };
        private static readonly float[] ShadeLight = { 66f, 52f, 45f, 36f, 24f };
        private static readonly float[] ShadeSatBoost = { 1f, 1f, 1.7f, 1.1f, 1f };

        public static int DyeCount => DyeNames.Length;
        public static int ShadeCount => ShadeNames.Length;

        public static Color Palette(int dye, int shade) =>
            Hsl(DyeHue[dye], Mathf.Clamp01(DyeSat[dye] * ShadeSatBoost[shade] / 100f), ShadeLight[shade] / 100f);

        private static Color Hsl(float h, float s, float l)
        {
            float a = s * Mathf.Min(l, 1f - l);
            float F(float n) { float k = (n + h / 30f) % 12f; return l - a * Mathf.Max(-1f, Mathf.Min(k - 3f, Mathf.Min(9f - k, 1f))); }
            return new Color(F(0f), F(8f), F(4f));
        }

        static Looks()
        {
            for (int d = 0; d < DyeNames.Length; d++)
                for (int sh = 0; sh < ShadeNames.Length; sh++)
                    Named[(ShadeNames[sh] + DyeNames[d]).ToLowerInvariant()] = Palette(d, sh);
        }

        public static bool TryColour(string s, out Color c)
        {
            s = (s ?? "").Trim().ToLowerInvariant().Replace(" ", "");
            if (Named.TryGetValue(s, out c)) return true;
            return ColorUtility.TryParseHtmlString(s.StartsWith("#") ? s : "#" + s, out c);
        }

        public static int Pack(Color c) => 0x1000000 | (Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f) << 16) | (Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f) << 8) | Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f);
        public static Color Unpack(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        // ---------- the file ----------

        public static Looks Parse(string text, string where)
        {
            var c = new Looks { Text = text ?? "" };
            string section = "", job = "";
            YamlLines.Read(c.Text, where, "looks", " (use 'chest: Item colour')", (indent, key, value, line) =>
            {
                string k = key.Trim();
                if (value.Length == 0)
                {
                    if (indent == 0) { section = k.ToLowerInvariant(); job = ""; }
                    else job = k;
                    return;
                }
                if (section == "settings")
                {
                    switch (k.ToLowerInvariant())
                    {
                        case "joblooks": c.JobLooks = YamlLines.Bool(value, true); break;
                        case "realgearinfight": c.RealGearInFight = YamlLines.Bool(value, true); break;
                        case "fighthold": c.FightHold = float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 8f; break;
                        case "guardsshowrealgear": c.GuardsReal = YamlLines.Bool(value, true); break;
                        case "followersshowrealgear": c.FollowersReal = YamlLines.Bool(value, true); break;
                        default: VLog.Once("looks-key-" + k, $"{where}, line {line}: no setting called {k}"); break;
                    }
                    return;
                }
                if (section != "jobs" || job.Length == 0) return;
                if (!Enum.TryParse(job, true, out Villager.JobType jt)) { VLog.Once("looks-job-" + job, $"{where}, line {line}: no job called {job}"); return; }
                int slot = Array.IndexOf(Slots, k.ToLowerInvariant());
                if (slot < 0) { VLog.Once("looks-slot-" + k, $"{where}, line {line}: {k} isn't helmet, chest, legs or cape"); return; }
                if (!c.Jobs.TryGetValue(jt, out Look look)) c.Jobs[jt] = look = new Look();
                look.Options[slot].Clear();
                foreach (string opt in value.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0))
                {
                    string[] f = opt.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    if (f[0] == "-" || f[0].Equals("real", StringComparison.OrdinalIgnoreCase)) continue;
                    if (f[0].Equals("none", StringComparison.OrdinalIgnoreCase)) { look.Options[slot].Add(new Piece { Item = "none" }); continue; }
                    var p = new Piece { Item = f[0] };
                    if (f.Length > 1)
                    {
                        if (TryColour(f[1], out Color col)) p.Rgb = Pack(col);
                        else VLog.Once("looks-colour-" + f[1], $"{where}, line {line}: no colour called {f[1]}");
                    }
                    look.Options[slot].Add(p);
                }
            });
            return c;
        }

        private const string DefaultText =
@"# Villagers: what each job wears, for looks only. Armour always comes from what a villager really has equipped.
# Each piece: an item name and, if you like, a colour (red, darkred, orange, amber, yellow, gold, green, palegreen,
# teal, blue, darkblue, purple, brown, black, grey, white, a dye from the Looks window's palette written as one word,
# such as deepwoad or richmadder (light, mid, rich, deep, dark + madder, rust, weld, olive, moss, sea, woad, indigo,
# heather, berry, walnut, undyed), or #rrggbb). A colour recolours the piece's main colour only.
# 'none' shows nothing there. Several choices with | between them: each villager keeps one (dress or tunic). '-' shows their real gear.
# Edits are read while you play. In multiplayer the server's file counts.

settings:
  jobLooks: true
  realGearInFight: true       # while fighting, show what they really wear
  fightHold: 8                # seconds after a fight before the look comes back
  guardsShowRealGear: true
  followersShowRealGear: true # villagers out with you

jobs:
  Woodcutter:
    helmet: HelmetAshlandsMediumHood
    chest: ArmorAshlandsMediumChest
    legs: ArmorAshlandsMediumlegs
    cape: none
  Hunter:
    helmet: HelmetFenring
    chest: ArmorTrollLeatherChest green
    legs: ArmorTrollLeatherLegs green
    cape: none
  Tanner:
    helmet: HelmetHat3            # fur cap, brown
    chest: ArmorTrollLeatherChest
    legs: ArmorTrollLeatherLegs
    cape: none
  Miner:
    helmet: HelmetDverger
    chest: ArmorLeatherChest grey
    legs: ArmorBronzeLegs
    cape: none
  Blacksmith:
    helmet: HelmetBronze
    chest: ArmorTrollLeatherChest black
    legs: ArmorIronLegs
    cape: none
  Farmer:
    helmet: HelmetStrawHat
    chest: ArmorHarvester1 | ArmorHarvester2   # harvest tunic or dress
    legs: ArmorLeatherLegs brown
    cape: none
  Keeper:
    helmet: HelmetHat2            # twisted headscarf, green
    chest: ArmorTunic10           # simple tunic, natural
    legs: ArmorWolfLegs
    cape: none
  Gatherer:
    helmet: HelmetMidsummerCrown
    chest: ArmorDress7 | ArmorTunic7   # simple dress or tunic, yellow
    legs: ArmorLeatherLegs green
    cape: none
  Fisher:
    helmet: HelmetTrollLeather yellow
    chest: ArmorTunic1            # simple tunic, blue
    legs: ArmorLeatherLegs black
    cape: none
  Cook:
    helmet: HelmetHat5 white      # simple cap
    chest: ArmorTunic10 white | ArmorDress10 white
    legs: ArmorLeatherLegs white
    cape: none
  Brewer:
    helmet: HelmetHat7            # twisted headscarf, red
    chest: ArmorRootChest
    legs: ArmorLeatherLegs
    cape: none
  Bard:
    helmet: HelmetHat5            # simple cap, red
    chest: ArmorTunic5            # cape tunic, red
    legs: ArmorLeatherLegs yellow
    cape: CapeFeather
  Healer:
    helmet: HelmetHat1 white      # tied headscarf
    chest: ArmorDress2 palegreen | ArmorTunic1 palegreen
    legs: ArmorLeatherLegs white
    cape: none
  Priest:
    helmet: HelmetMage
    chest: ArmorMageChest
    legs: ArmorMageLegs
    cape: CapeLinen gold
  Steward:
    helmet: HelmetHat4 purple     # extravagant cap
    chest: ArmorPaddedCuirass
    legs: ArmorPaddedGreaves
    cape: CapeLinen purple
  Trader:
    helmet: HelmetHat9            # extravagant cap, orange
    chest: ArmorMageChest_Ashlands
    legs: ArmorLeatherLegs
    cape: none
";

        // ---------- what shows ----------

        private static readonly Dictionary<ZDOID, float> s_fightUntil = new Dictionary<ZDOID, float>();

        /// <summary>The item and colour this villager should show in a slot now: (0, 0) for their real gear.</summary>
        private static void Want(Villager v, int slot, out int hash, out int rgb)
        {
            hash = 0; rgb = 0;
            Looks c = Current;
            // a fight: real gear, held a little after
            if (c.RealGearInFight)
            {
                if (v.InCombat) s_fightUntil[v.Zdo.m_uid] = Time.time + Mathf.Max(0f, c.FightHold);
                if (s_fightUntil.TryGetValue(v.Zdo.m_uid, out float until) && Time.time < until) return;
            }
            // your own picks first (the Looks window): a piece (-1: their real one) and a colour (-1: none)
            int picked = v.Zdo.GetInt(ShownGear.K_Show[slot], 0);
            int tint = v.Zdo.GetInt(K_PTint[slot], 0);
            rgb = tint > 0 ? tint : 0;
            if (picked == -1) return;
            if (picked != 0) { hash = picked; return; }
            if (!c.JobLooks) return;
            if (v.CurrentMode == Villager.Mode.Follow ? c.FollowersReal : v.CurrentMode != Villager.Mode.Work) return;
            Villager.JobType job = v.DutyJob; // the job of their shift, or their trade when they're off
            if (c.GuardsReal && job == Villager.JobType.Guard) return;
            if (!c.Jobs.TryGetValue(job, out Look look)) return;
            List<Piece> opts = look.Options[slot];
            if (opts.Count == 0) return;
            long uid = v.Zdo.GetLong(TombReclaim.K_Uid, 0L);
            Piece p = opts[(int)((ulong)(uid ^ ((long)job * 7919L)) % (ulong)opts.Count)];
            if (p.Item == "none") { hash = NoneHash; rgb = 0; return; } // nothing shows there
            if (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab(p.Item) == null)
            {
                VLog.Once("looks-item-" + p.Item, $"Villagers: {FileName}: no item called {p.Item} ({job}, {Slots[slot]})");
                return;
            }
            hash = p.Item.GetStableHashCode();
            rgb = tint > 0 ? tint : tint < 0 ? 0 : p.Rgb;
        }

        /// <summary>Every second on whoever runs the villager (with the pack ready): saves what shows, and draws it again if it changed.</summary>
        public static void OwnerTick(Villager v, Humanoid h, VisEquipment vis)
        {
            if (v == null || !v.IsRunHere || vis == null) return;
            bool redraw = false;
            // the cape's style, for a cape shown over the real one
            int capeVar = v.Zdo.GetInt(K_Look[3], 0) != 0 || v.Zdo.GetInt(ShownGear.K_Show[3], 0) > 0 ? Mathf.Max(0, v.Zdo.GetInt(K_PVarCape, 0) - 1) : 0;
            if (v.Zdo.GetInt(K_CapeVar, 0) != capeVar)
            {
                v.Zdo.Set(K_CapeVar, capeVar);
                vis.SetShoulderItem(-1, 0, 0);
                redraw = true;
            }
            for (int i = 0; i < 4; i++)
            {
                Want(v, i, out int hash, out int rgb);
                if (v.Zdo.GetInt(K_Tint[i], 0) != rgb) v.Zdo.Set(K_Tint[i], rgb);
                int had = v.Zdo.GetInt(K_Look[i], 0);
                if (had == hash) continue;
                v.Zdo.Set(K_Look[i], hash);
                redraw = true;
                if (hash == 0) // back to the real piece: the game writes a name again only when it changes
                    switch (i)
                    {
                        case 0: vis.SetHelmetItem(-1); break;
                        case 1: vis.SetChestItem(-1); break;
                        case 2: vis.SetLegItem(-1); break;
                        default: vis.SetShoulderItem(-1, 0, 0); break;
                    }
            }
            // hands free at work for jobs with no weapon or tool
            bool free = WantsHandsFree(v);
            if (v.Zdo.GetBool(K_HandsFree, false) != free) { v.Zdo.Set(K_HandsFree, free); redraw = true; }
            if (redraw) GearLooks.Force(h, vis);
        }

        /// <summary>A fight starting can't wait for the next second: show the weapon again at once.</summary>
        internal static void FightStarts(Villager v)
        {
            if (v == null || !v.IsRunHere || !v.Zdo.GetBool(K_HandsFree, false)) return;
            v.Zdo.Set(K_HandsFree, false);
            VisEquipment vis = v.GetComponent<VisEquipment>();
            if (vis != null) GearLooks.Force(v.m_humanoid, vis);
        }

        // ---------- your picks (the Looks window) ----------

        internal static readonly int[] K_PTint =
        {
            "vlg_ptint_helmet".GetStableHashCode(), "vlg_ptint_chest".GetStableHashCode(),
            "vlg_ptint_legs".GetStableHashCode(), "vlg_ptint_cape".GetStableHashCode(),
        };
        internal static readonly int K_PVarCape = "vlg_pvar_cape".GetStableHashCode(); // the cape's style + 1 (0: the first)
        internal static readonly int K_CapeVar = "vlg_look_capevar".GetStableHashCode();
        /// <summary>The names kept through death (Carry).</summary>
        internal static readonly string[] CarriedKeys =
        {
            "vlg_show_helmet", "vlg_show_chest", "vlg_show_legs", "vlg_show_cape",
            "vlg_ptint_helmet", "vlg_ptint_chest", "vlg_ptint_legs", "vlg_ptint_cape", "vlg_pvar_cape",
        };
        public const string PickRpc = "VLG_LookPick";

        /// <summary>Cloth and leather pieces of one main colour, which take a colour well (the plan's "yes" and "maybe" lists).</summary>
        private static readonly HashSet<string> Tintable = new HashSet<string>(new[]
        {
            "HelmetLeather", "ArmorLeatherChest", "ArmorLeatherLegs", "HelmetTrollLeather", "ArmorTrollLeatherChest", "ArmorTrollLeatherLegs",
            "CapeTrollHide", "CapeLinen", "ArmorHarvester1", "ArmorHarvester2", "HelmetMage", "ArmorMageChest", "ArmorMageLegs",
            "HelmetHat1", "HelmetHat2", "HelmetHat4", "HelmetHat5", "HelmetHat6", "HelmetHat7", "HelmetHat9", "HelmetHat10",
            "CapeDeerHide", "CapeFeather", "HelmetAshlandsMediumHood", "ArmorAshlandsMediumChest", "ArmorAshlandsMediumlegs", "CapeAsksvin",
            "HelmetMage_Ashlands", "ArmorMageChest_Ashlands", "ArmorMageLegs_Ashlands", "HelmetPadded", "ArmorPaddedCuirass", "ArmorPaddedGreaves",
        }.Concat(Enumerable.Range(1, 10).Select(i => "ArmorDress" + i)).Concat(Enumerable.Range(1, 10).Select(i => "ArmorTunic" + i)));

        public static bool CanTint(string prefab) => !string.IsNullOrEmpty(prefab) && Tintable.Contains(prefab);

        /// <summary>
        /// On whoever runs the villager, from the Looks window. what: a slot (value "" the job's look, "real", or an item),
        /// "tint:slot" ("" the job's colour, "none", or a colour), "capestyle" (a number, "" the first), "hair", "beard"
        /// (an item, "" none), "haircolor" / "skin" ("r,g,b"), "name", "shield" (the held shield's style).
        /// </summary>
        internal static void RPC_Pick(Villager v, string what, string value)
        {
            if (v == null || !v.IsRunHere) return;
            value = value ?? "";
            ZDO z = v.Zdo;
            int slot = Array.IndexOf(Slots, what);
            if (slot >= 0)
            {
                int hash = value.Length == 0 ? 0 : value == "real" ? -1 : value.GetStableHashCode();
                if (hash > 0 && (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab(value) == null)) return;
                if (hash == 0 && value.Length > 0) hash = 1; // a name hashing to 0: never
                z.Set(ShownGear.K_Show[slot], hash);
            }
            else if (what.StartsWith("tint:"))
            {
                int s = Array.IndexOf(Slots, what.Substring(5));
                if (s < 0) return;
                z.Set(K_PTint[s], value.Length == 0 ? 0 : value == "none" ? -1 : TryColour(value, out Color col) ? Pack(col) : 0);
            }
            else if (what == "capestyle") z.Set(K_PVarCape, int.TryParse(value, out int n) ? n + 1 : 0);
            else if (what == "hair" || what == "beard" || what == "haircolor" || what == "skin" || what == "name")
            {
                v.SetLook(what, value);
                return;
            }
            else if (what == "shield")
            {
                ItemDrop.ItemData sh = v.m_humanoid.m_leftItem;
                if (sh == null || sh.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Shield || !int.TryParse(value, out int sv)) return;
                sh.m_variant = Mathf.Clamp(sv, 0, Mathf.Max(0, sh.m_shared.m_variants - 1));
                v.GetComponent<VisEquipment>()?.SetLeftItem(-1, 0, 0);
                GearLooks.Force(v.m_humanoid, v.GetComponent<VisEquipment>());
                return;
            }
            else return;
            OwnerTick(v, v.m_humanoid, v.GetComponent<VisEquipment>());
        }

        /// <summary>For the shown-gear patches: the item to show in this slot, or 0 for the real one.</summary>
        internal static int Shown(VisEquipment vis, int slot)
        {
            if (vis == null) return 0;
            Villager v = vis.GetComponent<Villager>();
            if (v == null || !v.IsValid) return 0;
            return v.Zdo.GetInt(K_Look[slot], 0);
        }

        // ---------- hands free ----------

        internal static readonly int K_HandsFree = "vlg_handsfree".GetStableHashCode();

        /// <summary>Jobs that use no weapon or tool at work: at home, out of a fight, their hands show nothing.</summary>
        private static bool HandsFreeJob(Villager.JobType j)
        {
            switch (j)
            {
                case Villager.JobType.Woodcutter: case Villager.JobType.Miner: case Villager.JobType.Fisher:
                case Villager.JobType.Hunter: case Villager.JobType.Guard: case Villager.JobType.Keeper:
                case Villager.JobType.Gatherer:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>On whoever runs them: at work in a job with no weapon or tool, not fighting, not down.</summary>
        private static bool WantsHandsFree(Villager v) =>
            v.CurrentMode == Villager.Mode.Work && HandsFreeJob(v.DutyJob) && !v.InCombat && !v.IsDown;

        /// <summary>True when this villager's hands show nothing (read from the villager, so every game draws the same).</summary>
        internal static bool HandsFree(VisEquipment vis)
        {
            Villager v = vis != null ? vis.GetComponent<Villager>() : null;
            return v != null && v.IsValid && v.Zdo.GetBool(K_HandsFree, false);
        }

        internal static int CapeVariant(VisEquipment vis)
        {
            Villager v = vis != null ? vis.GetComponent<Villager>() : null;
            return v != null && v.IsValid ? v.Zdo.GetInt(K_CapeVar, 0) : 0;
        }
    }

    /// <summary>
    /// Lays each villager's saved colours on what they show, on every PC. The chest and legs are textures laid on the
    /// body, so each gets a recoloured copy (made once per texture and colour); helmet and cape meshes get the same on their
    /// own texture. A colour that changes or goes: the game draws that piece again from its own textures first.
    /// </summary>
    internal static class Tints
    {
        private static readonly string[] HashFields = { "m_currentHelmetItemHash", "m_currentChestItemHash", "m_currentLegItemHash", "m_currentShoulderItemHash" };
        private static System.Reflection.FieldInfo[] s_hash;

        internal class State : MonoBehaviour
        {
            public readonly int[] Had = new int[4];
            public readonly Slot[] Slots = { new Slot(), new Slot(), new Slot(), new Slot() };
            public float Next;
        }

        /// <summary>One slot's meshes, as last looked through.</summary>
        internal class Slot
        {
            public bool Done;                 // every texture on them has its colour
            public long Drawn;                // what the game had drawn then (see DrawnNow)
            public float LookAgain;
            public readonly List<DyedTexture> Uses = new List<DyedTexture>();
            public void Forget() { Done = false; Uses.Clear(); }
        }

        /// <summary>A recoloured copy of a texture. The pixels are worked out on another thread; Tex is null until then.</summary>
        internal class DyedTexture
        {
            public Texture2D Copy, Tex;
            public Color32[] Px;
            public volatile bool Worked, Failed;
            public float UsedAt;
            public bool Gone; // dropped: whoever shows it is drawn again
        }

        [HarmonyPatch(typeof(VisEquipment), "CustomUpdate")]
        private static class Update
        {
            private static void Postfix(VisEquipment __instance)
            {
                if (__instance.m_nview == null || (ZNet.instance != null && ZNet.instance.IsDedicated())) return; // nobody looks at a dedicated server
                ZDO z = __instance.m_nview.GetZDO();
                if (z == null || (__instance.GetComponent<Villager>() == null && (Raider.All.Count == 0 || __instance.GetComponent<Raider>() == null))) return;
                State s = __instance.GetComponent<State>();
                if (s == null) s = __instance.gameObject.AddComponent<State>();
                if (Time.time < s.Next) return;
                s.Next = Time.time + 0.5f;
                try
                {
                    if (!Apply(__instance, z, s)) s.Next = Time.time + 0.1f; // a colour is still being worked out
                    Sweep();
                }
                catch (Exception e) { VLog.Once("tints", "Villagers: couldn't colour a villager's clothes: " + e.Message); }
            }
        }

        private static void Redraw(VisEquipment vis, int slot)
        {
            if (s_hash == null) s_hash = HashFields.Select(f => AccessTools.Field(typeof(VisEquipment), f)).ToArray();
            s_hash[slot]?.SetValue(vis, -1);
        }

        /// <summary>
        /// Lays the colours on. The meshes are looked through only when a colour or what's drawn changes (and every 15 s, in
        /// case something else changed them). False while a colour is still being worked out.
        /// </summary>
        private static bool Apply(VisEquipment vis, ZDO z, State s)
        {
            bool all = true;
            for (int i = 0; i < 4; i++)
            {
                int rgb = z.GetInt(Looks.K_Tint[i], 0);
                Slot slot = s.Slots[i];
                if (rgb != s.Had[i])
                {
                    slot.Forget();
                    if (s.Had[i] != 0) { Redraw(vis, i); s.Had[i] = rgb; continue; } // drawn plain first, coloured next time
                    s.Had[i] = rgb;
                }
                if (rgb == 0) continue;
                bool gone = false;
                foreach (DyedTexture t in slot.Uses) { t.UsedAt = Time.time; gone |= t.Gone; }
                if (gone) { slot.Forget(); Redraw(vis, i); continue; } // from its own textures again first
                if (slot.Done && slot.Drawn == DrawnNow(vis, i) && Time.time < slot.LookAgain) continue;
                slot.Forget();
                slot.Done = DyeSlot(vis, i, Looks.Unpack(rgb), slot);
                slot.Drawn = DrawnNow(vis, i);
                slot.LookAgain = Time.time + 15f;
                all &= slot.Done;
            }
            return all;
        }

        /// <summary>Changes when the game draws a slot again: the item, the first thing it made for it, and the body's texture.</summary>
        private static long DrawnNow(VisEquipment vis, int i)
        {
            GameObject first = i == 0 ? vis.m_helmetItemInstance : null;
            ICollection<GameObject> made = i == 1 ? (ICollection<GameObject>)vis.m_chestItemInstances : i == 2 ? vis.m_legItemInstances : i == 3 ? vis.m_shoulderItemInstances : null;
            if (made != null) foreach (GameObject go in made) { first = go; break; }
            long sign = first != null ? first.GetInstanceID() : 0;
            if (made != null) sign = sign * 31 + made.Count;
            if ((i == 1 || i == 2) && vis.m_bodyModel != null)
            {
                Material m = vis.m_bodyModel.sharedMaterial;
                string prop = BodyTexture(i);
                Texture tex = m != null && m.HasProperty(prop) ? m.GetTexture(prop) : null;
                // our own copy counts as nothing new: it's there because we put it there
                if (tex != null && !s_ours.ContainsKey(tex.GetInstanceID())) sign = sign * 31 + tex.GetInstanceID();
            }
            return sign;
        }

        private static string BodyTexture(int slot) => slot == 1 ? "_ChestTex" : "_LegsTex";

        /// <summary>Every texture shown in a slot gets its colour. False while one is still being worked out.</summary>
        private static bool DyeSlot(VisEquipment vis, int i, Color col, Slot slot)
        {
            bool all = true;
            if ((i == 1 || i == 2) && vis.m_bodyModel != null)
            {
                Material m = vis.m_bodyModel.material;
                if (m.HasProperty(BodyTexture(i))) all &= Dye(m, BodyTexture(i), col, slot);
            }
            var meshes = new List<GameObject>();
            if (i == 0 && vis.m_helmetItemInstance != null) meshes.Add(vis.m_helmetItemInstance);
            if (i == 1 && vis.m_chestItemInstances != null) meshes.AddRange(vis.m_chestItemInstances);
            if (i == 2 && vis.m_legItemInstances != null) meshes.AddRange(vis.m_legItemInstances);
            if (i == 3 && vis.m_shoulderItemInstances != null) meshes.AddRange(vis.m_shoulderItemInstances);
            foreach (GameObject go in meshes)
            {
                if (go == null) continue;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    foreach (Material m in r.materials)
                        if (m != null && m.HasProperty("_MainTex")) all &= Dye(m, "_MainTex", col, slot);
                }
            }
            return all;
        }

        // ---------- the recoloured copies: kept while someone shows them ----------

        private const float KeepUnused = 120f; // seconds
        private static readonly Dictionary<string, DyedTexture> s_cache = new Dictionary<string, DyedTexture>();
        private static readonly Dictionary<int, DyedTexture> s_ours = new Dictionary<int, DyedTexture>(); // by their texture's id
        private static float s_sweepAt;
        private static int s_workFrame = -1;

        /// <summary>One texture on one material. False while its copy is still being worked out.</summary>
        private static bool Dye(Material m, string prop, Color col, Slot slot)
        {
            Texture tex = m.GetTexture(prop);
            if (tex == null) return true;
            if (!s_ours.TryGetValue(tex.GetInstanceID(), out DyedTexture dyed))
            {
                dyed = Dyed(tex, col);
                if (dyed == null) return false;
                if (dyed.Failed) return true;
                if (dyed.Tex == null) return false;
                m.SetTexture(prop, dyed.Tex);
            }
            dyed.UsedAt = Time.time;
            if (!slot.Uses.Contains(dyed)) slot.Uses.Add(dyed);
            return true;
        }

        /// <summary>
        /// A recoloured copy of a texture, its main colour only; reused. Reading a texture back and handing the copy to the
        /// graphics card is done for one texture a frame, the pixels (4 million in a big one) on another thread: it all came
        /// in one frame, a hitch the first time each colour was seen. Null: not started yet.
        /// </summary>
        private static DyedTexture Dyed(Texture src, Color col)
        {
            string key = src.GetInstanceID() + ":" + ColorUtility.ToHtmlStringRGB(col);
            if (s_cache.TryGetValue(key, out DyedTexture had))
            {
                had.UsedAt = Time.time;
                if (had.Tex == null && had.Worked && !had.Failed && s_workFrame != Time.frameCount)
                {
                    s_workFrame = Time.frameCount;
                    had.Copy.SetPixels32(had.Px);
                    had.Copy.Apply(true, true); // and out of main memory: only the graphics card needs it now
                    had.Px = null;
                    had.Tex = had.Copy;
                    s_ours[had.Tex.GetInstanceID()] = had;
                }
                return had;
            }
            if (s_workFrame == Time.frameCount) return null;
            s_workFrame = Time.frameCount;
            int w = src.width, h = src.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = src.name + " (vlg tint)", wrapMode = src.wrapMode, filterMode = src.filterMode, anisoLevel = src.anisoLevel };
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var made = new DyedTexture { Copy = copy, Px = copy.GetPixels32(), UsedAt = Time.time };
            s_cache[key] = made;
            Color32[] px = made.Px;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try { Recolour(px, col); }
                catch (Exception) { made.Failed = true; } // it keeps its own colour
                made.Worked = true;
            });
            return made;
        }

        /// <summary>Every 10 s: copies nobody has shown for two minutes are let go of.</summary>
        private static void Sweep()
        {
            if (Time.time < s_sweepAt) return;
            s_sweepAt = Time.time + 10f;
            List<string> old = null;
            foreach (KeyValuePair<string, DyedTexture> kv in s_cache)
                if (kv.Value.Worked && Time.time - kv.Value.UsedAt > KeepUnused) (old = old ?? new List<string>()).Add(kv.Key);
            if (old == null) return;
            foreach (string key in old) { Drop(s_cache[key]); s_cache.Remove(key); }
        }

        private static void Drop(DyedTexture t)
        {
            t.Gone = true;
            if (t.Tex != null) s_ours.Remove(t.Tex.GetInstanceID());
            if (t.Copy != null) UnityEngine.Object.Destroy(t.Copy);
            t.Copy = t.Tex = null;
        }

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            foreach (DyedTexture t in s_cache.Values) Drop(t);
            s_cache.Clear();
            s_ours.Clear();
            s_sweepAt = 0f;
        }

        /// <summary>On another thread: plain numbers only, nothing of the game's.</summary>
        private static void Recolour(Color32[] px, Color col)
        {
            // the piece's main colour: the hue most of its coloured, visible pixels have
            var bins = new float[36];
            double vSum = 0, sSum = 0, n = 0;
            for (int i = 0; i < px.Length; i += 3)
            {
                Color32 c = px[i];
                if (c.a < 25) continue;
                Color.RGBToHSV(c, out float hh, out float ss, out float vv);
                if (vv < 0.06f) continue;
                if (ss > 0.1f) bins[Mathf.Clamp((int)(hh * 36f), 0, 35)] += ss;
                vSum += vv; sSum += ss; n++;
            }
            int main = 0;
            for (int i = 1; i < 36; i++) if (bins[i] > bins[main]) main = i;
            float mainHue = (main + 0.5f) / 36f;
            float avgV = n > 0 ? (float)(vSum / n) : 0.5f, avgS = n > 0 ? (float)(sSum / n) : 0.3f;
            Color.RGBToHSV(col, out float th, out float ts, out float tv);
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                if (c.a < 8) continue;
                Color.RGBToHSV(c, out float hh, out float ss, out float vv);
                float d = Mathf.Abs(hh - mainHue);
                d = Mathf.Min(d, 1f - d) * 360f;
                float weight = Mathf.InverseLerp(45f, 20f, d) * Mathf.InverseLerp(0.06f, 0.18f, ss);
                if (weight <= 0.01f) continue;
                float nv = Mathf.Clamp01(vv * (0.35f + tv) / Mathf.Max(0.15f, avgV + 0.35f));
                float ns = Mathf.Clamp01(ts * Mathf.Clamp(ss / Mathf.Max(0.05f, avgS), 0.6f, 1.4f));
                Color dyed = Color.HSVToRGB(th, ns, nv);
                Color o = c;
                Color r = Color.Lerp(o, dyed, weight);
                r.a = o.a;
                px[i] = r;
            }
        }
    }
}
