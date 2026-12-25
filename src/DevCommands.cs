using System;
using System.Collections.Generic;
using static DeathLottery.DevCommand;
using static DeathLottery.Lang;

namespace DeathLottery
{
    // The same commands, for the Dev Menu's F9 window. The eight "Apply" lines are one line there.
    internal sealed partial class DevMenu
    {
        int applied;

        internal IEnumerable<Dictionary<string, object>> Commands()
        {
            string Blocked() => !Manager.InLevel || !Manager.Instance || !PlayerAvatar.instance ? T("Only inside a level.", "Seulement dans un niveau.")
                : !Manager.Host ? T("Host only.", "Hôte seulement.") : !Manager.Instance.State.Enabled ? T("The lottery is turned off.", "La loterie est désactivée.") : null;
            string Do(int action)
            {
                try { status = Manager.Instance.Dev(action, forced); }
                catch (Exception ex) { Manager.Instance.Abort(ex); status = ex.Message; }
                Plugin.Log.LogInfo("[Dev] " + Action(action) + " / " + status);
                return status;
            }

            yield return Make("kill", Players, () => Action(1), () => Do(1), blocked: Blocked);
            yield return Make("revive", Players, () => Action(2), () => Do(2), blocked: Blocked);
            yield return Make("spin", Actions, () => T("Spin the wheel", "Lancer la roue"), () => Do(0), () => Pick, step => forced = (forced + 1 + step + 9) % 9 - 1, null, Blocked);
            yield return Make("apply", Actions, () => T("Apply a prize without the wheel", "Appliquer un lot sans la roue"), () => Do(4 + applied), () => Name(applied),
                step => applied = (applied + step + 8) % 8, null, Blocked);
            yield return Make("reset", Settings, () => Action(3), () => Do(3), blocked: Blocked);
        }
    }
}
