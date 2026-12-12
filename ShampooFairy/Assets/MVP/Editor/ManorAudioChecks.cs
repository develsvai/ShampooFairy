using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        static void CheckSound()
        {
            var m = match;
            m.BeginRound(4,1,3,5,0);
            m.BotsEnabled = false;
            var tracks = m.GetComponentsInChildren<AudioSource>();
            var song = tracks.Single(s => s.loop);
            Require(m.ViewCamera.TryGetComponent<AudioListener>(out _) &&
                song.clip.name == "FoolsDay" && song.clip.length > 92 && song.clip.length < 93 &&
                song.clip.channels == 2 && song.clip.loadType == AudioClipLoadType.Streaming,
                "one stereo streaming music loop on the real camera, full track");
            var cues = (Cue[])Enum.GetValues(typeof(Cue));
            foreach (var cue in cues)
            {
                var clip = Resources.Load<AudioClip>("ManorSound/" + cue);
                if (!clip || clip.samples < 500 || clip.length > 2 || clip.channels != 1)
                    throw new InvalidOperationException($"Invalid cue {cue}");
            }
            Require(cues.Length == 33, "33 mono effects imported and resolvable by game cue");
            var sound = m.Sound;
            sound.MusicVolume = .32f;
            sound.EffectsVolume = .75f;
            void Frame(Key key = Key.None)
            {
                Input(key);
                m.UpdateSound(.05f);
            }
            int Count(Cue cue) => tracks.Count(s => s.clip && s.clip.name == cue.ToString() && s.volume > 0);
            Frame();
            Require(Count(Cue.Start) == 1, "one round start cue " +
                string.Join(", ", tracks.Where(s => s.clip).Select(s => $"{s.clip.name}={s.volume:F2}")));
            Frame(Key.Enter);
            Frame(Key.Enter);
            Require(Count(Cue.Spray) == 1 && m.Spraying, "held Enter uses a single water voice");
            Frame();
            Frame();
            Require(Count(Cue.Spray) == 0 && !m.Spraying, "pump release fades the spray to silence");
            Frame(Key.Space);
            Require(Count(Cue.Jump) == 1, "jump cue");
            for (int i=0; i<20; i++) { Sim(1); Frame(); }
            Require(Count(Cue.Land) == 1, "one landing cue");
            for (int i=0; i<4; i++)
            {
                m.Select(m.Actors[i]);
                Frame();
                Frame(Key.Q);
                Frame(Key.Q);
                var cue = new[] { Cue.Shampoo, Cue.Rinse, Cue.Soap, Cue.Bleach }[i];
                Require(Count(cue) == 1, cue + " plays once per cast");
            }
            sound.MusicVolume = 0;
            sound.Click();
            Require(song.volume == 0 && Count(Cue.Click) == 1, "music mute leaves button effects audible");
            sound.EffectsVolume = 0;
            sound.MusicVolume = .32f;
            Require(song.volume > 0 && tracks.All(s => s == song || s.volume == 0), "effects mute leaves music audible");
            sound.EffectsVolume = .75f;
            m.BeginRound(4,1,3,5,0);
            Require(m.GetComponentsInChildren<AudioSource>().Length == tracks.Length && song.loop,
                "rematch reuses the same mix");
        }
    }
}
