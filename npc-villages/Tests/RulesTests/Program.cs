using System;
using System.Collections.Generic;
using System.IO;

namespace NpcVillages.Tests
{
    /// <summary>A failed check.</summary>
    internal sealed class Fail : Exception { public Fail(string m) : base(m) { } }

    /// <summary>The checks the tests use.</summary>
    internal static class T
    {
        public static void Eq<X>(X want, X got, string what)
        {
            if (!EqualityComparer<X>.Default.Equals(want, got)) throw new Fail($"{what}: wanted {want}, got {got}");
        }
        public static void Near(float want, float got, string what) { if (!(Math.Abs(want - got) < 0.01f)) throw new Fail($"{what}: wanted {want}, got {got}"); }
        public static void True(bool b, string what) { if (!b) throw new Fail(what + ": wanted true"); }
        public static void False(bool b, string what) { if (b) throw new Fail(what + ": wanted false"); }

        /// <summary>A folder of this project, wherever the tests are started from.</summary>
        public static string Folder(string name)
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, name))) return Path.Combine(d.FullName, name);
            throw new Fail("no folder " + name);
        }
    }

    internal static class Program
    {
        /// <summary>Without arguments: every test. Else only those whose name has one of the words in it, so groups can run side by side.</summary>
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "houses") return HouseLab.Export(args[1]);
            var tests = new List<KeyValuePair<string, Action>>();
            BlueprintTests.Register(tests);
            VillageDefTests.Register(tests);
            VillageRulesTests.Register(tests);
            HandoverTests.Register(tests);
            LifeTests.Register(tests);
            WorkTests.Register(tests);
            GrowTests.Register(tests);
            RaiseTests.Register(tests);
            StarterTests.Register(tests);
            HouseTests.Register(tests);
            if (args.Length > 0) tests = tests.FindAll(t => Array.Exists(args, a => t.Key.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0));
            int failed = 0;
            foreach (KeyValuePair<string, Action> t in tests)
            {
                try { t.Value(); }
                catch (Exception e) { failed++; Console.WriteLine($"FAILED {t.Key}: {(e is Fail ? e.Message : e.ToString())}"); }
            }
            Console.WriteLine($"{tests.Count - failed} of {tests.Count} passed.");
            return failed == 0 ? 0 : 1;
        }
    }
}
