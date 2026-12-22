using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeathLottery
{
    internal sealed partial class Manager
    {
        readonly Dictionary<int, (Vector3 input, double time)> moves = new Dictionary<int, (Vector3, double)>();
        readonly Dictionary<int, double> lastPing = new Dictionary<int, double>();
        readonly Dictionary<int, (double start, int beat)> shownPings = new Dictionary<int, (double, int)>();
        readonly Dictionary<Renderer, ShadowCastingMode> hidden = new Dictionary<Renderer, ShadowCastingMode>();
        PlayerDeathHead hiddenHead;
        string note = "";
        float noteUntil, readyAt, nextHide;
        SpectateCamera cameraOwner;
        float energy, pause, nextMove;
        bool enough, wasHead;
        int ghostSeconds;

        static PlayerDeathHead Head(int actor)
        {
            var p = Avatar(actor);
            return p && p.deadSet && p.isDisabled && p.playerDeathHead && p.playerDeathHead.triggered &&
                p.playerDeathHead.physGrabObject ? p.playerDeathHead : null;
        }

        bool Ghost(int actor) => State.Ghosts.Any(g => g.Id == actor && Rules.Age(Clock, g.Start) < g.Seconds);

        internal bool Possessed(PlayerDeathHead head) => State.Ghosts.Count > 0 && head && head.triggered &&
            !head.overrideSpectated && head.playerAvatar && Ghost(Actor(head.playerAvatar));

        // Vanilla hides the head from its own driver but not the legs or late cosmetics, which then fill the view.
        void HideHead(PlayerDeathHead head)
        {
            if (hiddenHead != head) RestoreHead();
            else if (Time.unscaledTime < nextHide) return;
            hiddenHead = head;
            nextHide = Time.unscaledTime + .1f;
            foreach (var r in head.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                if (!hidden.ContainsKey(r)) hidden.Add(r, r.shadowCastingMode);
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        void RestoreHead()
        {
            foreach (var pair in hidden) if (pair.Key) pair.Key.shadowCastingMode = pair.Value;
            hidden.Clear();
            hiddenHead = null;
        }

        void Say(string text)
        {
            note = text;
            noteUntil = Time.unscaledTime + 1.8f;
        }

        void RestoreCamera()
        {
            RestoreHead();
            var cam = cameraOwner;
            cameraOwner = null;
            if (!cam) return;
            cam.headEnergy = energy;
            cam.headEnergyEnough = enough;
            cam.headEnergyPauseTimer = pause;
            if (!wasHead && cam.CheckState(SpectateCamera.State.Head) && !cam.headOverride)
            {
                var h = PlayerAvatar.instance ? PlayerAvatar.instance.playerDeathHead : null;
                if (h && h.triggered && !h.overrideSpectated) h.SpectatedSet(false);
                cam.UpdateState(SpectateCamera.State.Normal);
            }
        }

        void Control(PlayerDeathHead head, Mark mark)
        {
            var cam = SpectateCamera.instance;
            if (!cam || !cam.MainCamera || cam.CheckState(SpectateCamera.State.Death) || head.overrideSpectated) return;
            if (cameraOwner != cam)
            {
                if (cam.CheckState(SpectateCamera.State.Normal) && cam.stateImpulse)
                {
                    // The death view is a distant zoomed shot. Normal spectating resets it, but only with someone alive.
                    if (!Wiped()) return;
                    RenderSettings.fog = true;
                    cam.MainCamera.farClipPlane = cam.previousFarClipPlane;
                    cam.MainCamera.fieldOfView = CameraZoom.Instance.playerZoomDefault;
                    if (cam.TopCamera) cam.TopCamera.fieldOfView = cam.MainCamera.fieldOfView;
                    cam.MainCamera.transform.localPosition = Vector3.zero;
                    cam.MainCamera.transform.localRotation = Quaternion.identity;
                    AudioManager.instance.AudioListener.TargetPositionTransform = cam.MainCamera.transform;
                }
                RestoreCamera();
                cameraOwner = cam;
                energy = cam.headEnergy;
                enough = cam.headEnergyEnough;
                pause = cam.headEnergyPauseTimer;
                wasHead = cam.CheckState(SpectateCamera.State.Head);
                if (!wasHead)
                {
                    cam.headOverride = false;
                    cam.UpdateState(SpectateCamera.State.Head);
                }
            }
            cam.headEnergy = 1;
            cam.headEnergyEnough = true;
            cam.headEnergyPauseTimer = .2f;
            if (cam.CheckState(SpectateCamera.State.Head)) HideHead(head);
            else RestoreHead();
            if (!cam.CheckState(SpectateCamera.State.Head) || !InputManager.instance || !SemiFunc.NoTextInputsActive()) return;
            var eye = cam.MainCamera.transform;
            if (Time.unscaledTime >= nextMove)
            {
                nextMove = Time.unscaledTime + .07f;
                Vector2 stick = SemiFunc.InputMovement();
                var input = Quaternion.Euler(0, eye.eulerAngles.y, 0) * new Vector3(stick.x, 0, stick.y);
                if (Host) Move(Local, input);
                else Request(MoveRequest, input);
            }
            if (mark.Corpse)
            {
                void Act(int op)
                {
                    if (Host) Trick(Local, op, mark.Start);
                    else Request(op, mark.Start);
                }
                if (SemiFunc.InputDown(InputKey.Jump)) Act(HopRequest);
                if (SemiFunc.InputDown(InputKey.Grab)) Act(BiteRequest);
            }
            else if (SemiFunc.InputDown(InputKey.Grab))
            {
                if (Time.unscaledTime < readyAt)
                {
                    int wait = Mathf.CeilToInt(readyAt - Time.unscaledTime);
                    Say(Lang.T($"Wait {wait}s", $"Attends {wait} s"));
                }
                else
                {
                    var target = Aimed(head, eye.forward);
                    if (!target.Any)
                    {
                        Say(Lang.T("Nothing to mark here", "Rien à signaler ici"));
                        view?.Blip(false);
                        return;
                    }
                    if (Host) Ping(Local, eye.forward);
                    else Request(PingRequest, eye.forward);
                    readyAt = Time.unscaledTime + 3;
                    string name = Landmarks.Name(target.Spot.Kind);
                    Say(name == "" ? Lang.T("Marked for the team!", "Signalé à l'équipe !") :
                        Lang.T($"{name} marked for the team!", $"{name} signalé à l'équipe !"));
                    view?.Blip(true);
                }
            }
        }

        void Move(int actor, Vector3 input)
        {
            if (!(input.sqrMagnitude <= 2.1f) || !Ghost(actor) || !Head(actor)) return;
            input.y = 0;
            if (input.sqrMagnitude > .0025f && corpses.TryGetValue(actor, out var c)) c.LastInput = Clock;
            moves[actor] = (Vector3.ClampMagnitude(input, 1), Clock);
        }

        void FixedUpdate()
        {
            try
            {
                if (State.Ghosts.Count == 0 || !Host || !Active) return;
                foreach (var g in State.Ghosts)
                {
                    var h = Head(g.Id);
                    if (!h || h.overrideSpectated || (!g.Corpse && !h.spectated) || Rules.Age(Clock, g.Start) >= g.Seconds) continue;
                    var body = h.physGrabObject;
                    if (!body.rb || body.rb.isKinematic || (!g.Corpse && body.grabbed)) continue;
                    var velocity = body.rb.linearVelocity;
                    var input = moves.TryGetValue(g.Id, out var m) && Rules.Age(Clock, m.time) < .3 ? m.input : Vector3.zero;
                    Corpse c = null;
                    if (g.Corpse && (!corpses.TryGetValue(g.Id, out c) || !Waddle(c, ref input))) continue;
                    float speed = g.Corpse ? 4.7f : 3;
                    var acceleration = Vector3.ClampMagnitude((input * speed - Vector3.ProjectOnPlane(velocity, Vector3.up)) * 6,
                        g.Corpse ? 24 : 14);
                    if ((!g.Corpse || Rules.Age(Clock,c.Hop) > .53) &&
                        Physics.Raycast(body.centerPoint, Vector3.down, out var hit, g.Corpse ? .72f : 2,
                            LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                    {
                        float height = g.Corpse ? .4f + .065f * Mathf.Sin(Time.time * 17) : .85f + .08f * Mathf.Sin(Time.time * 3);
                        float spring = g.Corpse ? 125 : 32;
                        acceleration.y = Mathf.Clamp((height - hit.distance) * spring - velocity.y * 8 - Physics.gravity.y, -6, 22);
                    }
                    if (!g.Corpse) Face(body, h.playerAvatar.localCamera.GetOverrideTransform().forward, 0);
                    body.rb.AddForce(acceleration, ForceMode.Acceleration);
                }
            }
            catch (Exception ex) { Abort(ex); }
        }

        void GhostTick()
        {
            ghostSeconds = 0;
            drivingCorpse = false;
            ReconcileCorpses();
            if (Host)
            {
                if (State.Ghosts.RemoveAll(g => !Head(g.Id) || Rules.Age(Clock, g.Start) >= g.Seconds) > 0) dirty = true;
            }
            foreach (var g in State.Ghosts)
            {
                var h = Head(g.Id);
                float age = (float)Rules.Age(Clock, g.Start);
                if (!h || age >= g.Seconds) continue;
                if (!g.Corpse) h.LegsOverrideDisable(.2f);
                if (g.Corpse)
                {
                    if (!h.physGrabObject.rb) continue;
                    if (!corpses.ContainsKey(g.Id)) Dress(g, h, age);
                    Animate(corpses[g.Id], age);
                }
                Illuminate(h, true, age, g.Corpse);
                if (g.Id != Local) continue;
                ghostSeconds = Mathf.CeilToInt(g.Seconds - age);
                drivingCorpse = g.Corpse;
                Control(h, g);
            }
            if (ghostSeconds == 0) RestoreCamera();
            PingTick();
        }
    }
}
