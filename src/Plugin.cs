using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace DeathLottery
{
    [BepInPlugin(Guid, "Death Lottery", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "Sokenzane.DeathLottery", Version = "1.0.7";
        internal static ManualLogSource Log;

        void Awake()
        {
            Log = Logger;
            Tunes.Prepare();
            Lang.Bind(Config, "1. General");
            ModConfig.Bind(Config);
            Lang.LocalizeConfig(Config);
            new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
            var go = new GameObject("DeathLottery.Runtime") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Manager>();
            go.AddComponent<DevMenu>();
        }
    }

    internal static class ModConfig
    {
        internal static ConfigEntry<bool> Enabled, LastDeath, WitnessesOnly, DevMenuEnabled;
        internal static ConfigEntry<string> DevMenuKey;
        internal static ConfigEntry<int> Limit, Each, Cap, Tax, CorpseTime, Size, Volume;
        internal static readonly ConfigEntry<int>[] Weights = new ConfigEntry<int>[Rules.Defaults.Length];

        internal static void Bind(ConfigFile f)
        {
            const string general = "1. General", wedges = "2. Wedges", local = "3. Display and sound", dev = "4. Developer";
            ConfigEntry<int> Option(string group, string key, int value, int lo, int hi, string en, string fr, string label)
            {
                Lang.Translate(group, key, label, fr);
                return f.Bind(group, key, value, new ConfigDescription(en, new AcceptableValueRange<int>(lo, hi)));
            }
            bool firstRates = File.Exists(f.ConfigFilePath) && Rules.HasFirstRates(File.ReadAllText(f.ConfigFilePath));
            Enabled = f.Bind(general, "Enabled", true, "Enable wheels from the next level (host).");
            LastDeath = f.Bind(general, "LastDeathWheel", true, "Allow the final death to spin, including solo (host).");
            WitnessesOnly = f.Bind(general, "WitnessesOnly", true, "Living players only see and hear the wheel if they were within 15 metres of the death or find the head before the spin. Off: everyone sees every wheel. Dead players always see it. Next level (host).");
            Limit = Option(general, "SpinsPerLevel", 3, 1, 10, "Team spins per level.", "Tours par niveau pour toute l'équipe.", "Tours par niveau");
            Each = Option(general, "SpinsPerPlayer", 1, 1, 10, "Spins per player and per level, within the team limit.", "Tours par joueur et par niveau, dans la limite de l'équipe.", "Tours par joueur");
            Cap = Option(general, "InsuranceCapK", 12, 3, 100, "Maximum payout in thousands.", "Gain maximal en milliers de dollars.", "Plafond de l'assurance");
            Tax = Option(general, "TaxPercent", 5, 1, 100, "Percent of this level's banked loot.", "Pourcentage du butin encaissé dans ce niveau.", "Taxe (%)");
            CorpseTime = Option(general, "ExquisiteCorpseSeconds", 30, 10, 120, "How long the Exquisite Corpse lasts.", "Durée du Cadavre exquis.", "Cadavre exquis (s)");
            // Bind and immediately retire only the seven original count keys. Binding consumes
            // BepInEx's orphan entries, so the next normal save cannot write them back.
            bool save = f.SaveOnConfigSet;
            f.SaveOnConfigSet = false;
            try
            {
                for (int i = 0; i <= (int)Prize.Nothing; i++)
                    f.Remove(f.Bind(wedges, ((Prize)i).ToString(), 0, "Legacy count").Definition);
            }
            finally { f.SaveOnConfigSet = save; }
            for (int i = 0; i < Weights.Length; i++)
                Weights[i] = Option(wedges, (Prize)i + "Chance", Rules.Defaults[i], 0, 100,
                    "Relative weight next level. Zero disables this prize.", "Poids relatif au prochain niveau. Zéro désactive ce lot.", Lang.Fr[i]);
            if (firstRates)
                for (int i = 0; i < Weights.Length; i++) Weights[i].Value = Rules.Defaults[i];
            Size = Option(local, "LivingSize", 40, 25, 60, "Wheel size while alive (% of full size).", "Taille de la roue de votre vivant (%).", "Taille en vie (%)");
            Volume = Option(local, "Volume", 65, 0, 100, "Music and effects volume (%).", "Volume de la musique et des effets (%).", "Volume");
            DevMenuEnabled = f.Bind(dev, "DevMenuEnabled", false, "Enable the developer menu.");
            DevMenuKey = f.Bind(dev, "DevMenuKey", "PageDown", KeyChoices.Describe("Toggle the developer menu."));
        }
    }
}
