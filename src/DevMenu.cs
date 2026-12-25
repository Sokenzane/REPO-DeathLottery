using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static DeathLottery.Lang;

namespace DeathLottery
{
    internal sealed partial class Manager
    {
        internal string Dev(int action, int forced)
        {
            if (!Host || !Active || !PlayerAvatar.instance) return T("Unavailable", "Indisponible");
            var p = PlayerAvatar.instance;
            if (action == 1)
            {
                if (p.isDisabled || p.deadSet || !p.playerHealth) return T("Already dead", "Déjà mort");
                p.playerHealth.Hurt(100000, false);
                return T("Lethal hit", "Coup fatal");
            }
            if (action == 2)
            {
                if (!p.isDisabled || !p.playerDeathHead) return T("Already alive", "Déjà en vie");
                return Message(Revive(p, p.transform.position), 0);
            }
            if (action == 3)
            {
                queue.ResetCount();
                State.Left = limit;
                insured = false;
                Configured = fullWheel;
                if (State.Phase == Phase.Idle) State.Use(Configured);
                dirty = true;
                return T("Spins and insurance reset", "Tours et assurance remis à zéro");
            }
            if (State.Phase != Phase.Idle) return T("Wheel in progress", "Tour en cours");
            int needed = action == 0 ? forced : action - 4;
            if (!p.isDisabled && (needed == (int)Prize.Resurrection || needed == (int)Prize.LastWill || needed == (int)Prize.ExquisiteCorpse))
            {
                // These prizes only make sense dead: die for real, the wheel then lands on the chosen prize.
                if (p.deadSet || !p.playerHealth) return T("Already dead", "Déjà mort");
                devPrize = needed;
                devUntil = Time.unscaledTime + 10;
                p.playerHealth.Hurt(100000, false);
                if (p.deadSet) return T("You die first, then the wheel lands on it", "Tu meurs d'abord, puis la roue tombe dessus");
                devPrize = -1;
                return T("Could not kill you (god mode?)", "Impossible de te tuer (god mode ?)");
            }
            var ticket = TicketFor(p);
            if (p.isDisabled && p.playerDeathHead) ticket.Position = p.playerDeathHead.transform.position;
            if (action == 0)
            {
                Begin(ticket, forced, true);
                return T("Test spin", "Tour de test");
            }
            State.Amount = 0;
            var result = Apply((Prize)(action - 4), ticket, true);
            dirty = true;
            return Message(result, State.Amount, ticket.Name);
        }
    }

    internal sealed partial class DevMenu : MonoBehaviour
    {
        internal static DevMenu Instance;
        internal bool IsOpen;
        const int Count = 12;
        int choice, forced = -1;
        string status = "";
        internal static readonly Color Accent = new Color(.74f, 1, .24f); // the plinth of the icon
        void Awake() => Instance = this;

        string Pick => forced < 0 ? T("Random", "Au hasard") : Name(forced);
        static string Action(int index) => index switch
        {
            0 => T("Spin now", "Lancer la roue"),
            1 => T("Kill me for real (counts)", "Me tuer pour de bon (compte)"),
            2 => T("Revive me", "Me ressusciter"),
            3 => T("Reset spins and insurance", "Remettre tours et assurance à zéro"),
            _ => T("Apply ", "Appliquer ") + Name(index - 4)
        };

        void Update()
        {
            if (!ModConfig.DevMenuEnabled.Value || !Manager.InLevel || !PlayerAvatar.instance) { IsOpen = false; return; }
            var kb = Keyboard.current;
            if (kb == null || !SemiFunc.NoTextInputsActive()) return;
            if (kb[KeyChoices.Parse(ModConfig.DevMenuKey.Value, Key.PageDown)].wasPressedThisFrame) IsOpen = !IsOpen;
            if (!IsOpen) return;
            if (kb.downArrowKey.wasPressedThisFrame) choice = (choice + 1) % Count;
            if (kb.upArrowKey.wasPressedThisFrame) choice = (choice + Count - 1) % Count;
            if (choice == 0 && kb.rightArrowKey.wasPressedThisFrame) forced = (forced + 2) % 9 - 1;
            if (choice == 0 && kb.leftArrowKey.wasPressedThisFrame) forced = (forced + 9) % 9 - 1;
            if (!Manager.Host || !(kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return;
            string command = Action(choice) + (choice == 0 ? " / " + Pick : "");
            DevPanel.Remember("Death Lottery", command);
            try { status = Manager.Instance.Dev(choice, forced); }
            catch (Exception ex) { Manager.Instance.Abort(ex); status = ex.Message; }
            Plugin.Log.LogInfo("[Dev] " + command + " / " + status);
        }

        void OnGUI()
        {
            if (!IsOpen || !Manager.InLevel || !Manager.Instance || Event.current.type != EventType.Repaint) return;
            var s = Manager.Instance.State;
            var rows = new DevPanel.Row[Count];
            rows[0] = DevPanel.Row.Choice(Action(0), Pick);
            for (int i = 1; i < Count; i++) rows[i] = Action(i);
            DevPanel.Draw("Death Lottery", Accent, null, rows, choice, !s.Enabled ? T("Disabled", "Désactivé") :
                Manager.Host ? null : T("Host only", "Hôte seulement"), status, Info(),
                T("Up/Down choose   Left/Right prize   Enter run   ", "Haut/Bas choisir   Gauche/Droite lot   Entrée lancer   ") + ModConfig.DevMenuKey.Value);
        }

        internal IEnumerable<string> Info()
        {
            if (!Manager.InLevel || !Manager.Instance) return null;
            var s = Manager.Instance.State;
            string phase = s.Phase switch
            {
                Phase.Waiting => "attente", Phase.Spinning => "rotation", Phase.Result => "résultat", _ => "repos"
            };
            string Odds(int first)
            {
                var layout = s.Layout;
                string Rate(int k) => $"{Name(k)} {100d*layout.Weights[k]/layout.Total:0.##}%";
                return Rate(first) + "   " + Rate(first+1) + "   " + Rate(first+2) + "   " + Rate(first+3);
            }
            return new List<string>
            {
                T($"Phase {s.Phase}   Spins left {s.Left}   Hold {s.Held}   Banked ${s.Extracted}K",
                  $"Phase {phase}   Tours restants {s.Left}   Sursis {(s.Held ? "oui" : "non")}   Butin {s.Extracted} k$"),
                Odds(0), Odds(4),
                T($"Monster {s.Monster}   Valuable {s.Valuable}", $"Monstre {s.Monster}   Objet {s.Valuable}"),
                T("Resurrection, Last Will and Exquisite Corpse kill you first.", "Résurrection, Dernière volonté et Cadavre exquis te tuent d'abord."),
                T("Test spins and direct effects never count for Jackpot.", "Tours de test et effets directs exclus du Jackpot.")
            };
        }
    }
}
