using System;
using UnityEngine;
using static System.Math;

namespace DeathLottery
{
    internal sealed class Music : IDisposable
    {
        const int Hz = 22050;
        const double Tau = 2 * PI;
        readonly AudioSource organ, fx;
        readonly AudioLowPassFilter muffle;
        readonly AudioClip[] loops = new AudioClip[Tunes.Count];
        int playing = -1;
        double nextSync;
        readonly AudioClip mark, tick, win, lose, trombone;

        internal Music(GameObject root)
        {
            // Its own object, so the filter never touches the ticks and stings.
            var stage = new GameObject("Tune");
            stage.transform.SetParent(root.transform, false);
            organ = stage.AddComponent<AudioSource>();
            muffle = stage.AddComponent<AudioLowPassFilter>();
            fx = root.AddComponent<AudioSource>();
            organ.playOnAwake = fx.playOnAwake = false;
            organ.spatialBlend = fx.spatialBlend = 0;
            organ.loop = true;
            // The game's sliders apply on top of the mod's volume: music for the tune, effects for the rest.
            var audio = AudioManager.instance;
            if (audio && audio.MusicMasterGroup) organ.outputAudioMixerGroup = audio.MusicMasterGroup;
            if (audio && audio.SoundMasterGroup) fx.outputAudioMixerGroup = audio.SoundMasterGroup;
            for (int i = 0; i < loops.Length; i++)
            {
                var samples = Tunes.Get(i);
                loops[i] = AudioClip.Create("Last Spin " + (i+1), samples.Length, 1, Tunes.Hz, false);
                loops[i].SetData(Loud(samples, 1.51f), 0); // the rest of the boost is the full volume in Play
            }
            tick = Clip("Peg", 1160, (t, noise) => Exp(-90*t)*(.48*Sin(10300*t)+.22*Sin(17600*t)+.3*noise));
            mark = Sting(new[] {84,91}, .08, false);
            win = Sting(new[] {72,76,79,83,88}, .105, false);
            lose = Sting(new[] {61,55,49,43}, .17, false);
            trombone = Sting(new[] {53,52,51,50}, .29, true);
        }

        static double Freq(int note) => Tau * 440 * Pow(2, (note - 69) / 12d);

        // The game's sliders start at 75%, which takes 3 dB off twice (effects, then master). This gives them back.
        const float Boost = 1.99f;

        /// <summary>Louder samples. Peaks above 0.7 are rounded off instead of clipped.</summary>
        static float[] Loud(float[] samples, float boost)
        {
            var louder = new float[samples.Length];
            for (int i = 0; i < louder.Length; i++)
            {
                float x = samples[i] * boost, size = Abs(x);
                louder[i] = size <= .7f ? x : Sign(x) * (.7f + .3f * (float)Tanh((size - .7f) / .3f));
            }
            return louder;
        }

        internal static AudioClip Clip(string name, int count, Func<double,double,double> wave)
        {
            var samples = new float[count];
            var rng = new System.Random(168);
            for (int i = 0; i < count; i++)
                samples[i] = (float)(wave((double)i / Hz, rng.NextDouble()*2-1) * Min(1, (count-i)/300d));
            var clip = AudioClip.Create(name, count, 1, Hz, false);
            clip.SetData(Loud(samples, Boost), 0);
            return clip;
        }

        static AudioClip Sting(int[] notes, double step, bool sad) =>
            Clip(sad ? "Next Life" : "Verdict", (int)(Hz*(step*notes.Length+.5)), (time, _) =>
            {
                int i = Min(notes.Length-1,(int)(time/step));
                double t = time - i*step;
                bool last = i == notes.Length-1;
                double a = Freq(notes[i]) * t * (sad ? 1 - .085*t : 1) + (sad ? .28*Sin(35*t) : 0);
                double env = Min(1, t*90) * (last ? Exp(-4*t) : Min(1,(step-t)*60));
                return env * (sad ? .38*Sin(a + .8*Sin(a) + .22*Sin(a*3)) : .3*Sin(a)+.11*Sin(1.5*a)+.1*Sin(2*a));
            });

        internal void Blip(bool good)
        {
            fx.volume = ModConfig.Volume.Value / 100f;
            fx.PlayOneShot(good ? mark : tick);
        }

        internal void Play(int tune, double waited, Phase phase, double age, int ticks, bool sting, int kind)
        {
            float volume = ModConfig.Volume.Value / 100f;
            float swell = (float)Rules.Swell(phase, waited, age);
            organ.volume = volume * swell;
            muffle.cutoffFrequency = 450 * Mathf.Pow(48, swell);
            fx.volume = volume;
            if (phase == Phase.Waiting || phase == Phase.Spinning && age < Rules.Roll)
            {
                organ.pitch = phase == Phase.Waiting ? 1 : 1 + .38f * Mathf.Clamp01((float)age / 2);
                Follow(tune, Rules.TunePosition(phase, waited, age));
                for (int i = 0; i < ticks; i++) fx.PlayOneShot(tick, .48f / Mathf.Sqrt(ticks));
            }
            else if (playing >= 0)
            {
                organ.Stop();
                playing = -1;
            }
            if (sting) fx.PlayOneShot(kind == 6 ? trombone : kind < 3 || kind == (int)Prize.ExquisiteCorpse ? win : lose);
        }

        // Every player derives the position from the shared clock, so late or slow clients land on the same beat.
        void Follow(int tune, double position)
        {
            bool start = playing != tune;
            if (start)
            {
                playing = tune;
                organ.clip = loops[tune];
                organ.Play();
            }
            else if (Time.unscaledTimeAsDouble < nextSync) return;
            nextSync = Time.unscaledTimeAsDouble + .5;
            double length = organ.clip.length, target = (position % length + length) % length;
            double drift = Abs(organ.time - target);
            if (start || Min(drift, length - drift) > .09) organ.time = Mathf.Clamp((float)target, 0, organ.clip.length - .01f);
        }

        public void Dispose()
        {
            foreach (var clip in loops) if (clip) UnityEngine.Object.Destroy(clip);
            foreach (var clip in new[] { mark, tick, win, lose, trombone }) if (clip) UnityEngine.Object.Destroy(clip);
        }
    }
}
