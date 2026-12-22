using System;
using System.Linq;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace DeathLottery
{
    internal sealed partial class Manager
    {
        const byte Code = 168;
        const string Tag = "DeathLottery/2";
        const int Sync = 0, Hello = 1, SpinRequest = 2, PingRequest = 3, MoveRequest = 4, Destination = 5,
            HopRequest = 6, BiteRequest = 7, ChompEvent = 8;
        int nonce;
        float syncAt, received;
        internal static int Local => SemiFunc.IsMultiplayer() ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        static int Actor(PlayerAvatar p) => !SemiFunc.IsMultiplayer() ? p.isLocal ? 1 : p.photonView ? p.photonView.ViewID : 0 : p.photonView ? p.photonView.Owner?.ActorNumber ?? 0 : 0;
        static PlayerAvatar Avatar(int id)
        {
            if (!GameDirector.instance) return null;
            foreach (var p in GameDirector.instance.PlayerList)
                if (p && Actor(p) == id && (!SemiFunc.IsMultiplayer() || p.photonView.Owner?.IsInactive == false)) return p;
            return null;
        }

        void ResetNetwork()
        {
            nonce = 0;
            syncAt = received = 0;
            destinations.Clear();
        }

        static void Send(ReceiverGroup group, bool reliable, params object[] data)
        {
            if (SemiFunc.IsMultiplayer() && PhotonNetwork.InRoom)
                PhotonNetwork.RaiseEvent(Code, data, new RaiseEventOptions { Receivers = group },
                    reliable ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }

        void Request(int op, object value) =>
            Send(ReceiverGroup.MasterClient, op != MoveRequest, Tag, State.Level, op, value);

        void Publish(int reply = 0)
        {
            dirty = false;
            syncAt = Time.unscaledTime + 1;
            if (!SemiFunc.IsMultiplayer()) return;
            State.Revision++;
            Send(ReceiverGroup.Others, true, Tag, State.Level, Sync, reply, JsonUtility.ToJson(State));
        }

        void NetworkTick()
        {
            if (Host)
            {
                if (Time.unscaledTime >= syncAt || dirty) Publish();
                return;
            }
            if (State.Level != 0 && Time.unscaledTime - received > 5)
            {
                // A disconnected master cannot leave inputs blocked or a ghost possessed.
                Clear();
                return;
            }
            if (State.Level == 0 && Time.unscaledTime >= syncAt)
            {
                Request(Hello, nonce);
                syncAt = Time.unscaledTime + 1;
            }
        }

        public void OnEvent(EventData ev)
        {
            if (ev.Code != Code || !(ev.CustomData is object[] d) || d.Length < 4 ||
                !(d[0] is string tag) || tag != Tag || !(d[1] is int level) || !(d[2] is int op)) return;
            try
            {
                if (!session || session != RoundDirector.instance || !InLevel || !PhotonNetwork.InRoom || (faulted && !Host)) return;
                if (Host)
                {
                    if (d.Length != 4 || ev.Sender <= 0) return;
                    if (op == Hello && d[3] is int token && token > 0) { Publish(token); return; }
                    if (level != State.Level || !State.Enabled) return;
                    if (op == SpinRequest && d[3] is int serial) Roll(ev.Sender, serial);
                    if (op == MoveRequest && d[3] is Vector3 move) Move(ev.Sender, move);
                    if ((op == HopRequest || op == BiteRequest) && d[3] is double start) Trick(ev.Sender, op, start);
                    if (op == PingRequest && d[3] is Vector3 aim) Ping(ev.Sender, aim);
                    return;
                }
                if (ev.Sender != PhotonNetwork.MasterClient?.ActorNumber || d.Length != 5 || level == 0) return;
                if (op == ChompEvent && level == State.Level && d[3] is int biter && d[4] is int victim)
                    Chomp(biter, victim);
                if (op == Destination && level == State.Level && d[3] is int actor && d[4] is Vector3 pos)
                    destinations[actor] = (pos, Clock);
                if (op != Sync || !(d[3] is int reply) || !(d[4] is string json)) return;
                // The first snapshot must answer this scene's challenge, even on a replay of the same level.
                if (State.Level == 0 ? reply != nonce : State.Level != level) return;
                var s = JsonUtility.FromJson<Snapshot>(json);
                if (s == null || s.Level != level || s.Revision <= State.Revision || s.Weights == null || s.Tune < 0 || s.Tune >= Tunes.Count ||
                    s.Weights.Length != Rules.Defaults.Length || s.Weights.Any(x => x < 0 || x > 100) ||
                    !(s.Stop >= 0 && s.Stop < 360) || (s.Phase != Phase.Idle && s.Layout.At(s.Stop) != s.Index) ||
                    s.Index < 0 || s.Index >= s.Layout.Length || s.Traps == null || s.Ghosts == null || s.Pings == null) return;
                received = Time.unscaledTime;
                State = s;
                if (!s.Enabled) CleanUp();
            }
            catch (Exception ex) { Plugin.Log.LogWarning(ex.Message); }
        }
    }
}
