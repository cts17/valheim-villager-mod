using UnityEngine;

namespace Villagers
{
    internal static class Names
    {
        private static readonly string[] Male =
        {
            "Arne", "Bjarke", "Brand", "Dag", "Eik", "Einar", "Finnr", "Geir", "Gunnar", "Halvard",
            "Hakon", "Ivar", "Jarl", "Kjell", "Leif", "Magne", "Njal", "Odd", "Ragnar", "Rolf",
            "Sigurd", "Skarde", "Sten", "Svein", "Torbjorn", "Trygve", "Ulf", "Vidar", "Yngve", "Orm"
        };

        private static readonly string[] Female =
        {
            "Alfhild", "Astrid", "Bodil", "Dagny", "Eir", "Frida", "Gudrun", "Gyda", "Halla", "Hilde",
            "Ingrid", "Jorunn", "Kari", "Liv", "Ragna", "Ragnhild", "Runa", "Sigrid", "Signe", "Solveig",
            "Svanhild", "Thora", "Tove", "Turid", "Ulfhild", "Unn", "Vigdis", "Yrsa", "Asa", "Embla"
        };

        public static string Random(int model)
        {
            string[] list = model == 0 ? Male : Female;
            return list[UnityEngine.Random.Range(0, list.Length)];
        }
    }
}
