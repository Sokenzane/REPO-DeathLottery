using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace DeathLottery
{
    [HarmonyPatch]
    internal static class Patches
    {
        [HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.PlayerDeathDone)), HarmonyPrefix]
        static void BeforeDeath(PlayerAvatar __instance, out bool __state) => __state = !__instance.isDisabled;

        [HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.PlayerDeathDone)), HarmonyPostfix]
        static void Death(PlayerAvatar __instance, bool __state)
        {
            if (!__state || !Manager.Instance) return;
            try { Manager.Instance.Death(__instance); }
            catch (Exception e) { Manager.Instance.Abort(e); }
        }

        [HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.ReviveRPC)), HarmonyPostfix]
        static void Returned(PlayerAvatar __instance)
        {
            if (!Manager.Instance) return;
            try { Manager.Instance.Returned(__instance); }
            catch (Exception e) { Manager.Instance.Abort(e); }
        }

        [HarmonyPatch(typeof(PunManager), nameof(PunManager.SetRunStatRPC)), HarmonyPostfix]
        static void Refresh(string statName)
        {
            try
            {
                if (statName == "currency" && Manager.Instance && Manager.Instance.Active && CurrencyUI.instance)
                    CurrencyUI.instance.FetchCurrency();
            }
            catch (Exception e) { Plugin.Log.LogWarning(e.Message); }
        }

        // Decorate individual reads, never write the game's hold flag, head position or shared preset.
        static IEnumerable<CodeInstruction> Read<T>(IEnumerable<CodeInstruction> code, string field, string method, bool instance)
        {
            var target = AccessTools.Field(typeof(T), field);
            foreach (var instruction in code)
            {
                yield return instruction;
                if (!instruction.LoadsField(target)) continue;
                if (instance) yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return CodeInstruction.Call(typeof(Patches), method);
            }
        }

        [HarmonyPatch(typeof(RunManager), nameof(RunManager.Update)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Hold(IEnumerable<CodeInstruction> instructions) =>
            Read<RunManager>(instructions, nameof(RunManager.allPlayersDeadCheckDisabled), nameof(Held), false);

        static bool Held(bool vanilla)
        {
            try { return vanilla || Manager.Instance && Manager.Instance.HoldCheck; }
            catch { return vanilla; }
        }

        [HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.ReviveRPC)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Position(IEnumerable<CodeInstruction> instructions) =>
            Read<PhysGrabObject>(instructions, nameof(PhysGrabObject.centerPoint), nameof(Revival), true);

        static Vector3 Revival(Vector3 center, PlayerAvatar avatar)
        {
            try { return Manager.Instance ? Manager.Instance.ReviveCenter(avatar, center) : center; }
            catch { return center; }
        }

        [HarmonyPatch(typeof(PhysGrabObjectImpactDetector), nameof(PhysGrabObjectImpactDetector.FixedUpdate)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Trap(IEnumerable<CodeInstruction> instructions) =>
            Read<PhysGrabObjectImpactDetector>(instructions, nameof(PhysGrabObjectImpactDetector.fragilityMultiplier), nameof(Fragility), true);

        static float Fragility(float value, PhysGrabObjectImpactDetector item) =>
            Manager.Instance && Manager.Instance.Trapped.Contains(item) ? value * 3 : value;

        [HarmonyPatch(typeof(SpectateCamera), nameof(SpectateCamera.StateNormal)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Spectate(IEnumerable<CodeInstruction> instructions) =>
            Input(instructions, nameof(SemiFunc.InputDown), nameof(Down));

        [HarmonyPatch(typeof(PlayerDeathHead), nameof(PlayerDeathHead.Update)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Head(IEnumerable<CodeInstruction> instructions)
        {
            // Only the local flag feeding legsActive. Leave possession, eyes and voice alone.
            var code = new List<CodeInstruction>(Input(instructions, nameof(SemiFunc.InputHold), nameof(Pressed)));
            var spectated = AccessTools.Field(typeof(PlayerDeathHead), nameof(PlayerDeathHead.spectated));
            var timer = AccessTools.Field(typeof(PlayerDeathHead), "legsOverrideDisableTimer");
            for (int i = 0; i < code.Count; i++)
            {
                yield return code[i];
                if (i+3 >= code.Count || !code[i].LoadsField(spectated) || !code[i+3].LoadsField(timer)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return CodeInstruction.Call(typeof(Patches), nameof(ShowLegs));
            }
        }

        static bool ShowLegs(bool vanilla, PlayerDeathHead head) => vanilla || Manager.Instance && Manager.Instance.IsCorpse(head);

        // This read only gates the noise stimulus. The normal voice mixer stays active.
        [HarmonyPatch(typeof(PlayerVoiceChat), nameof(PlayerVoiceChat.Update)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Voice(IEnumerable<CodeInstruction> instructions) =>
            Read<PlayerDeathHead>(instructions, nameof(PlayerDeathHead.spectated), nameof(Audible), true);

        static bool Audible(bool spectated, PlayerVoiceChat voice) =>
            spectated && !(Manager.Instance && voice.playerAvatar && Manager.Instance.IsCorpse(voice.playerAvatar.playerDeathHead));

        // The native FixedUpdate only steers the spectated head and applies its charged jump.
        [HarmonyPatch(typeof(PlayerDeathHead), nameof(PlayerDeathHead.FixedUpdate)), HarmonyPrefix]
        static bool Steer(PlayerDeathHead __instance) => !Manager.Instance || !Manager.Instance.Possessed(__instance);

        // Cancel a pre-existing charge before vanilla can convert its release into a second jump.
        [HarmonyPatch(typeof(PlayerDeathHead), nameof(PlayerDeathHead.Update)), HarmonyPrefix]
        static void CancelCharge(PlayerDeathHead __instance)
        {
            if (!Manager.Instance || !Manager.Instance.Possessed(__instance)) return;
            __instance.spectatedJumpChargeAmount = 0;
            __instance.spectatedJumpCharging = false;
            __instance.spectatedJumpLocalPlayerInput = false;
            __instance.spectatedJumpForce = 0;
        }

        [HarmonyPatch(typeof(PhysGrabObjectImpactDetector), nameof(PhysGrabObjectImpactDetector.OnCollisionStay)), HarmonyPrefix]
        static bool QuietContact(PhysGrabObjectImpactDetector __instance, Collision collision) =>
            !Manager.Instance || !(Manager.Instance.Quiet(__instance.rb) || Manager.Instance.Quiet(collision.rigidbody));

        [HarmonyPatch(typeof(PhysGrabObjectImpactDetector), nameof(PhysGrabObjectImpactDetector.EnemyInvestigate),
            new Type[] { typeof(float), typeof(Vector3) }), HarmonyPrefix]
        static bool QuietHead(PhysGrabObjectImpactDetector __instance) =>
            !Manager.Instance || !Manager.Instance.Quiet(__instance.rb);

        [HarmonyPatch(typeof(EnemyHeadGrabber), nameof(EnemyHeadGrabber.GetClosestDeathHead)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Targets(IEnumerable<CodeInstruction> instructions) => Filter(instructions);

        [HarmonyPatch(typeof(EnemyBirthdayBoy), nameof(EnemyBirthdayBoy.CheckIfPlayersNearbyPop)), HarmonyTranspiler]
        static IEnumerable<CodeInstruction> Nearby(IEnumerable<CodeInstruction> instructions) => Filter(instructions);

        static IEnumerable<CodeInstruction> Filter(IEnumerable<CodeInstruction> instructions)
        {
            var list = AccessTools.Method(typeof(SemiFunc), nameof(SemiFunc.PlayerGetList));
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.Calls(list)) yield return CodeInstruction.Call(typeof(Patches), nameof(Visible));
            }
        }

        static List<PlayerAvatar> Visible(List<PlayerAvatar> players)
        {
            var m = Manager.Instance;
            if (!m || !players.Exists(p => p && m.IsCorpse(p.playerDeathHead))) return players;
            return players.FindAll(p => !p || !m.IsCorpse(p.playerDeathHead));
        }

        [HarmonyPatch(typeof(EnemyHeadGrabber), nameof(EnemyHeadGrabber.Update)), HarmonyPrefix]
        static void LetGo(EnemyHeadGrabber __instance)
        {
            if (!Manager.Instance || !Manager.Instance.IsCorpse(__instance.headTarget) || !Manager.Host) return;
            if (__instance.headTargetActive) __instance.headTargetRelease = true;
            switch (__instance.currentState)
            {
                case EnemyHeadGrabber.State.GotoHead:
                case EnemyHeadGrabber.State.GotoHeadOver:
                case EnemyHeadGrabber.State.GrabHead:
                    __instance.UpdateState(EnemyHeadGrabber.State.Idle);
                    break;
            }
        }

        static IEnumerable<CodeInstruction> Input(IEnumerable<CodeInstruction> code, string original, string replacement)
        {
            var target = AccessTools.Method(typeof(SemiFunc), original);
            foreach (var instruction in code)
            {
                if (instruction.Calls(target)) instruction.operand = AccessTools.Method(typeof(Patches), replacement);
                yield return instruction;
            }
        }

        static bool Swallow(InputKey key)
        {
            try { return key == InputKey.Jump && Manager.Instance && Manager.Instance.BlockJump; }
            catch { return false; }
        }
        static bool Down(InputKey key) => !Swallow(key) && SemiFunc.InputDown(key);
        static bool Pressed(InputKey key) => !Swallow(key) && SemiFunc.InputHold(key);
    }
}
