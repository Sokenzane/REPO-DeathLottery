using System.Collections.Generic;

namespace DeathLottery
{

    internal static partial class Lang
    {
        internal static readonly string[] En = { "Resurrection", "Life Insurance", "Last Will", "Funeral Tax", "Hungry Monster", "Booby-Trapped Coffin", "Nothing", "Exquisite Corpse" };
        internal static readonly string[] Fr = { "Résurrection", "Assurance vie", "Dernière volonté", "Taxe funéraire", "Le monstre a faim", "Cercueil piégé", "Rien du tout", "Cadavre exquis" };
        internal static string Name(int kind) => (French ? Fr : En)[kind];

        internal static string Message(Outcome result, int amount, string player = "") => result switch
        {
            Outcome.Revived => T("Back with 25 HP!", "De retour avec 25 PV !"),
            Outcome.Paid => T($"The team gets ${amount}K.", $"L'équipe gagne {amount} 000 $."),
            Outcome.Loose => T($"{player} is on the loose for {amount} seconds.", $"{player} se balade pendant {amount} secondes."),
            Outcome.Claimed => T("Already paid out this level.", "Déjà versée dans ce niveau."),
            Outcome.Wipe => T("No one left to chase.", "Plus personne à poursuivre."),
            Outcome.Ghost => T("Scout and ping loot for 60 seconds.", "Repérez et signalez le butin pendant 60 s."),
            Outcome.Taxed => T($"The team loses ${amount}K.", $"L'équipe perd {amount} 000 $."),
            Outcome.Called => T("A monster heard the death rattle.", "Un monstre a entendu le dernier soupir."),
            Outcome.Trapped => T("The red item is three times as fragile.", "L'objet rouge est trois fois plus fragile."),
            Outcome.Nothing => T("Better luck next life.", "Plus de chance dans la prochaine vie."),
            Outcome.Alive => T("Already back on their feet.", "Déjà de retour en vie."),
            Outcome.Left => T("The player left.", "La personne a quitté la partie."),
            Outcome.NoHead => T("The head is missing.", "La tête est introuvable."),
            Outcome.Unsafe => T("No safe place to revive.", "Aucun endroit sûr pour revenir."),
            Outcome.Empty => T("Nothing to tax yet.", "Rien à taxer pour le moment."),
            Outcome.Broke => T("The team is broke.", "Les caisses sont vides."),
            Outcome.NoEnemy => T("No monster can come.", "Aucun monstre ne peut venir."),
            Outcome.NoLoot => T("No loose loot within 30 m.", "Aucun objet disponible à moins de 30 m."),
            _ => T("The effect could not be applied.", "Impossible d'appliquer l'effet.")
        };

        static readonly Dictionary<string, string> ConfigNamesFr = new Dictionary<string, string>
        {
            ["1. General"] = "1. Général", ["2. Wedges"] = "2. Cases",
            ["3. Display and sound"] = "3. Affichage et son", ["4. Developer"] = "4. Développement",
            ["Enabled"] = "Activé", ["Language"] = "Langue", ["LastDeathWheel"] = "Dernier tour", ["WitnessesOnly"] = "Témoins seulement",
            ["DevMenuEnabled"] = "Menu de test", ["DevMenuKey"] = "Touche du menu de test"
        };
        static readonly Dictionary<string, string> ConfigDescFr = new Dictionary<string, string>
        {
            ["1. General|Enabled"] = "Activer la roue au prochain niveau (hôte).",
            ["1. General|LastDeathWheel"] = "Autoriser un tour après la dernière mort, même en solo (hôte).",
            ["1. General|WitnessesOnly"] = "En vie, on ne voit et n'entend la roue que si on était à moins de 15 mètres du mort ou si on trouve sa tête avant le tour. Désactivé : tout le monde voit chaque roue. Les morts la voient toujours. Prochain niveau (hôte).",
            ["4. Developer|DevMenuEnabled"] = "Activer le menu de test.",
            ["4. Developer|DevMenuKey"] = "Ouvrir ou fermer le menu de test."
        };
        internal static void Translate(string group, string key, string label, string description)
        {
            ConfigNamesFr[key] = label;
            ConfigDescFr[group + "|" + key] = description;
        }
    }
}
