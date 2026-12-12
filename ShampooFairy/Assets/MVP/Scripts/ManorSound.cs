using System;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    internal enum Cue
    {
        Click, Switch, Blocked, StepA, StepB, Jump, Land, Spray, Clean, Pop,
        Shampoo, Rinse, Soap, Bleach, Hit, Knockout, Hurt, Down, Return, Boost,
        Pickup, Steal, Create, Channel, Tick, Open, Seal, Pause, Spawn, Infect,
        Start, Win, Lose
    }

    // One mix per real camera. The music and pump have dedicated voices so that
    // a crowd of bugs can't interrupt them. The other voices are reused.
    internal sealed class ManorSound
    {
        private const string MusicKey = "Manor.Music", EffectsKey = "Manor.Effects";
        private const string Path = "ManorSound/";
        private readonly AudioSource music, spray, nearbySpray;
        private readonly AudioSource[] voices = new AudioSource[12];
        private readonly float[] gains = new float[12];
        private readonly AudioClip[] clips;
        private readonly float[] nextAllowed;
        private float musicVolume, effectsVolume, sprayGain, nearbyGain, duck = 1f;
        private int voice;
        private bool pressing;
        internal float MusicVolume
        {
            get => musicVolume;
            set
            {
                musicVolume = Mathf.Clamp01(value);
                if (!Application.isBatchMode) PlayerPrefs.SetFloat(MusicKey, musicVolume);
                if (music) music.volume = musicVolume * .36f * duck;
            }
        }

        internal float EffectsVolume
        {
            get => effectsVolume;
            set
            {
                effectsVolume = Mathf.Clamp01(value);
                if (!Application.isBatchMode) PlayerPrefs.SetFloat(EffectsKey, effectsVolume);
                if (!spray) return;
                spray.volume = sprayGain * effectsVolume;
                nearbySpray.volume = nearbyGain * effectsVolume;
                for (int i = 0; i < voices.Length; i++) voices[i].volume = gains[i] * effectsVolume;
            }
        }

        internal ManorSound(MvpMatch match)
        {
            if (!match.ViewCamera.enabled) return;
            var camera = match.ViewCamera.gameObject;
            if (!camera.TryGetComponent<AudioListener>(out _)) camera.AddComponent<AudioListener>();
            var rig = new GameObject("Manor audio");
            rig.transform.SetParent(match.transform, false);
            AudioSource Source()
            {
                var source = rig.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                return source;
            }

            var cues = (Cue[])Enum.GetValues(typeof(Cue));
            clips = new AudioClip[cues.Length];
            nextAllowed = new float[cues.Length];
            foreach (var cue in cues)
            {
                clips[(int)cue] = Resources.Load<AudioClip>(Path + cue);
                if (!clips[(int)cue]) Debug.LogError("Missing manor sound " + cue);
            }
            for (int i = 0; i < voices.Length; i++) voices[i] = Source();
            spray = Source();
            spray.clip = clips[(int)Cue.Spray];
            spray.volume = 0;
            nearbySpray = Source();
            nearbySpray.clip = spray.clip;
            nearbySpray.volume = 0;
            music = Source();
            music.priority = 0;
            music.loop = true;
            music.clip = Resources.Load<AudioClip>(Path + "FoolsDay");
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .32f));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, .75f));
            music.volume = musicVolume * .36f;
            if (!music.clip) Debug.LogError("Missing manor background music");
            else music.Play();
        }

        internal void Click() => Play(Cue.Click, .34f);

        internal void NearbySpray(float gain, float pan)
        {
            if (!nearbySpray) return;
            nearbySpray.panStereo = pan;
            nearbySpray.volume = effectsVolume * gain;
            if (gain > 0 && nearbyGain <= 0) nearbySpray.Play();
            if (gain <= 0 && nearbyGain > 0) nearbySpray.Stop();
            nearbyGain = gain;
        }

        internal void Play(Cue cue, float gain, float pitch = 1, float pan = 0, float gap = .05f)
        {
            if (!music || gain < .01f || effectsVolume <= 0) return;
            int n = (int)cue;
            if (Time.realtimeSinceStartup < nextAllowed[n] || !clips[n]) return;
            nextAllowed[n] = Time.realtimeSinceStartup + gap;
            // Prefer an idle voice. Only a louder cue may replace a busy voice.
            int best = -1;
            float quietest = gain;
            for (int i = 0; i < voices.Length; i++)
            {
                int j = (i + voice) % voices.Length;
                if (!voices[j].isPlaying) { best = j; break; }
                if (gains[j] < quietest) { best = j; quietest = gains[j]; }
            }
            if (best < 0) return;
            voice = (best + 1) % voices.Length;
            var source = voices[best];
            source.clip = clips[n];
            source.panStereo = pan;
            source.pitch = pitch;
            gains[best] = gain;
            source.volume = effectsVolume * gain;
            source.Play();
        }

        internal void Mix(bool pumping, bool soften, float dt)
        {
            if (!music) return;
            duck = Mathf.MoveTowards(duck, soften ? .57f : pumping ? .78f : 1f, dt * 2.6f);
            music.volume = musicVolume * .36f * duck;
            if (pumping && !pressing)
            {
                sprayGain = .44f;
                spray.volume = effectsVolume * sprayGain;
                spray.Play();
            }
            pressing = pumping;
            if (!pumping && sprayGain > 0)
            {
                sprayGain = Mathf.MoveTowards(sprayGain, 0, dt * 8);
                spray.volume = effectsVolume * sprayGain;
                if (sprayGain == 0) spray.Stop();
            }
        }

        internal void StopRound()
        {
            if (!music) return;
            pressing = false;
            sprayGain = 0;
            spray.volume = 0;
            spray.Stop();
            NearbySpray(0, 0);
            foreach (var source in voices)
                if (source.clip != clips[(int)Cue.Click])
                {
                    source.Stop();
                    source.clip = null;
                }
            Array.Clear(nextAllowed, 0, nextAllowed.Length);
        }
    }
}
