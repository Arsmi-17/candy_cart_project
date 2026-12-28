using System;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// Every sound in the game as synth data: the brief allows no audio files (WebGL size), so
    /// <see cref="Systems.Synth"/> renders these into AudioClips at startup.
    ///
    /// Sound effects are small stacks of sfxr-style voices (pitch slide, coin-style pitch jump,
    /// arpeggio, vibrato). Music is a tiny tracker: one text pattern per channel, one token per
    /// 16th step. Tokens: a note ("C5", "F#4", "Bb3"), "-" holds the previous note, "." is a rest,
    /// "|" is ignored (bar lines, for reading). Drum channels use k (kick), s (snare), h (hat),
    /// o (open hat).
    ///
    /// The SFX numbers start from game-balance.json → audio (move, correct, wrong, zone) and add
    /// layers on top so the sounds are fuller than single beeps.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Sound Design", fileName = "SoundDesign")]
    public sealed class SoundDesign : ScriptableObject
    {
        public enum Wave { Sine, Triangle, Pulse, Saw, Noise }

        [Serializable]
        public class Tone
        {
            public Wave wave = Wave.Pulse;
            [Range(0.05f, 0.95f)] public float duty = 0.5f;
            [Tooltip("Start pitch, Hz.")] public float hz = 440f;
            [Tooltip("Pitch at the end of the tone, Hz (exponential slide). 0 = no slide.")] public float endHz;
            [Tooltip("Seconds into the sound this voice starts.")] public float delay;
            public float attack = 0.005f;
            [Tooltip("Seconds at full level after the attack.")] public float hold = 0.08f;
            public float release = 0.08f;
            [Range(0f, 1f)] public float volume = 0.2f;
            [Tooltip("Vibrato rate (Hz) and depth (semitones).")] public float vibratoHz, vibratoDepth;
            [Tooltip("Coin-style pitch jump: at this time (s) the pitch is multiplied by jumpRatio.")]
            public float jumpAt;
            public float jumpRatio = 1f;
            [Tooltip("Arpeggio: semitone offsets stepped through every arpStep seconds.")]
            public float[] arp = new float[0];
            public float arpStep = 0.05f;

            public Tone Clone() => (Tone)MemberwiseClone();
        }

        [Serializable]
        public class Sfx
        {
            public string name;
            public Tone[] tones;
        }

        [Serializable]
        public class Instrument
        {
            public string name;
            public Wave wave = Wave.Pulse;
            [Range(0.05f, 0.95f)] public float duty = 0.5f;
            public float attack = 0.005f, decay = 0.08f;
            [Range(0f, 1f)] public float sustain = 0.6f;
            public float release = 0.06f;
            [Range(0f, 1f)] public float volume = 0.15f;
            public float vibratoHz, vibratoDepth, vibratoDelay = 0.12f;
            [Tooltip("Bell: ignores sustain and decays exponentially at this rate (1/s). 0 = off.")]
            public float bellDecay;
            [Tooltip("Adds a quieter voice an octave up (sparkle).")] [Range(0f, 1f)] public float octaveUp;
        }

        [Serializable]
        public class Channel
        {
            [Tooltip("Instrument name, or 'drums'.")] public string instrument;
            [TextArea(2, 8)] public string pattern;
        }

        [Serializable]
        public class Track
        {
            public string name;
            public float bpm = 120f;
            public int bars = 8;
            [Range(0f, 1f)] public float volume = 1f;
            public Channel[] channels;
        }

        [Header("Render")]
        public int sampleRate = 44100;
        [Tooltip("Drive into the soft clipper on the mix bus. Higher = louder, more glued.")]
        public float mixDrive = 1.4f;

        [Header("Drums (shared by every track)")]
        [Range(0f, 1f)] public float kickVolume = 0.55f;
        [Range(0f, 1f)] public float snareVolume = 0.32f;
        [Range(0f, 1f)] public float hatVolume = 0.12f;

        public Sfx[] sfx = DefaultSfx();
        public Instrument[] instruments = DefaultInstruments();
        public Track[] tracks = DefaultTracks();

        /// <summary>The shipped defaults; sounds added after an asset was saved still play from these.</summary>
        public static Sfx[] Defaults() => DefaultSfx();

        public Sfx FindSfx(string id) => Array.Find(sfx, s => s != null && s.name == id);
        public Track FindTrack(string id) => Array.Find(tracks, t => t != null && t.name == id);
        public Instrument FindInstrument(string id) => Array.Find(instruments, i => i != null && i.name == id);

        // =========================================================================================
        // Defaults: the shipped sound design. Edit in the asset; these only seed a new one.
        // =========================================================================================

        private static Tone T(Wave w, float hz, float hold, float vol, float endHz = 0f, float delay = 0f,
            float attack = 0.004f, float release = 0.06f, float duty = 0.5f)
            => new Tone { wave = w, hz = hz, endHz = endHz, hold = hold, volume = vol, delay = delay,
                          attack = attack, release = release, duty = duty };

        private static Sfx[] DefaultSfx()
        {
            // move: square 330 Hz, 50 ms (game-balance). A pulse blip that dips, plus an air whoosh.
            var move = new Sfx { name = "move", tones = new[]
            {
                T(Wave.Pulse, 330f * 1.3f, 0.03f, 0.10f, endHz: 330f * 0.85f, duty: 0.25f, release: 0.04f),
                T(Wave.Noise, 5200f, 0.04f, 0.05f, endHz: 1800f, attack: 0.01f, release: 0.06f),
            }};

            // correct: triangle 520 then 780 (+90 ms). Pitch climbs with score in AudioManager.
            var correct = new Sfx { name = "correct", tones = new[]
            {
                T(Wave.Triangle, 520f, 0.08f, 0.30f, release: 0.06f),
                T(Wave.Pulse, 520f, 0.05f, 0.06f, duty: 0.125f, release: 0.05f),
                T(Wave.Triangle, 780f, 0.10f, 0.28f, delay: 0.09f, release: 0.12f),
                T(Wave.Pulse, 780f, 0.07f, 0.06f, delay: 0.09f, duty: 0.125f, release: 0.10f),
                T(Wave.Sine, 3120f, 0.02f, 0.05f, delay: 0.09f, release: 0.12f),
            }};

            // wrong: sawtooth 220 → 50 Hz over 0.5 s, plus a crunch and a cartoon boing.
            var boing = T(Wave.Sine, 260f, 0.20f, 0.22f, endHz: 150f, delay: 0.04f, release: 0.18f);
            boing.vibratoHz = 16f; boing.vibratoDepth = 2.5f;
            var wrong = new Sfx { name = "wrong", tones = new[]
            {
                T(Wave.Saw, 220f, 0.38f, 0.16f, endHz: 50f, release: 0.12f),
                T(Wave.Noise, 2400f, 0.06f, 0.26f, endHz: 300f, release: 0.16f),
                boing,
            }};

            // zone: triangle 523-659-784-1047, 90 ms steps, then a held, wobbling top note.
            var zoneTop = T(Wave.Pulse, 1047f, 0.28f, 0.10f, delay: 0.36f, duty: 0.25f, release: 0.25f);
            zoneTop.vibratoHz = 6f; zoneTop.vibratoDepth = 0.35f;
            var zone = new Sfx { name = "zone", tones = new[]
            {
                T(Wave.Triangle, 523f, 0.07f, 0.28f, release: 0.08f),
                T(Wave.Triangle, 659f, 0.07f, 0.28f, delay: 0.09f, release: 0.08f),
                T(Wave.Triangle, 784f, 0.07f, 0.28f, delay: 0.18f, release: 0.08f),
                T(Wave.Triangle, 1047f, 0.30f, 0.30f, delay: 0.27f, release: 0.25f),
                T(Wave.Pulse, 523f, 0.32f, 0.07f, duty: 0.25f, release: 0.05f, endHz: 523f),
                zoneTop,
                T(Wave.Sine, 2093f, 0.04f, 0.06f, delay: 0.36f, release: 0.3f),
            }};
            zone.tones[4].arp = new[] { 0f, 4f, 7f, 12f }; zone.tones[4].arpStep = 0.09f;

            // streak: power-up arpeggio climbing two octaves.
            var power = T(Wave.Pulse, 659f, 0.30f, 0.12f, duty: 0.25f, release: 0.08f);
            power.arp = new[] { 0f, 4f, 7f, 12f, 16f, 19f, 24f }; power.arpStep = 0.042f;
            var powerLow = T(Wave.Triangle, 330f, 0.30f, 0.22f, release: 0.08f);
            powerLow.arp = new[] { 0f, 4f, 7f, 12f, 16f, 19f, 24f }; powerLow.arpStep = 0.042f;
            var streak = new Sfx { name = "streak", tones = new[] { power, powerLow } };

            // coin: the classic two-step ding (B5 → E6).
            var coinT = T(Wave.Pulse, 988f, 0.16f, 0.22f, duty: 0.5f, release: 0.16f);
            coinT.jumpAt = 0.06f; coinT.jumpRatio = 1.335f;
            var coin = new Sfx { name = "coin", tones = new[] { coinT } };

            var press = new Sfx { name = "press", tones = new[]
            {
                T(Wave.Sine, 520f, 0.025f, 0.35f, endHz: 1150f, release: 0.04f),
                T(Wave.Noise, 8000f, 0.004f, 0.06f, release: 0.01f),
            }};
            var back = new Sfx { name = "back", tones = new[]
            {
                T(Wave.Sine, 820f, 0.03f, 0.32f, endHz: 380f, release: 0.05f),
            }};

            var tick = new Sfx { name = "tick", tones = new[]
            {
                T(Wave.Triangle, 660f, 0.09f, 0.32f, release: 0.06f),
                T(Wave.Pulse, 660f, 0.06f, 0.06f, duty: 0.125f, release: 0.05f),
            }};
            var goHi = T(Wave.Pulse, 1319f, 0.30f, 0.10f, duty: 0.25f, release: 0.2f);
            goHi.vibratoHz = 7f; goHi.vibratoDepth = 0.3f;
            var go = new Sfx { name = "go", tones = new[]
            {
                T(Wave.Triangle, 1319f, 0.30f, 0.30f, release: 0.2f),
                T(Wave.Triangle, 988f, 0.30f, 0.20f, release: 0.2f),
                goHi,
            }};

            // game over: "wah wah wah waaah", each note sagging, the last one wobbling.
            Tone Wah(float hz, float delay, float hold)
            {
                var t = T(Wave.Pulse, hz, hold, 0.12f, endHz: hz * 0.94f, delay: delay, duty: 0.5f, attack: 0.02f, release: 0.08f);
                return t;
            }
            var lastWah = Wah(330f, 0.84f, 0.62f);
            lastWah.vibratoHz = 5f; lastWah.vibratoDepth = 0.6f; lastWah.endHz = 300f;
            var over = new Sfx { name = "gameover", tones = new[]
            {
                Wah(392f, 0f, 0.2f), Wah(370f, 0.28f, 0.2f), Wah(349f, 0.56f, 0.2f), lastWah,
                T(Wave.Triangle, 98f, 1.3f, 0.30f, endHz: 82f, release: 0.25f),
            }};

            // new best: fanfare up to a held major chord with sparkles.
            var bestRun = T(Wave.Pulse, 523f, 0.40f, 0.11f, duty: 0.25f, release: 0.04f);
            bestRun.arp = new[] { 0f, 4f, 7f, 12f }; bestRun.arpStep = 0.1f;
            Tone Chord(float hz, float vol)
            {
                var t = T(Wave.Triangle, hz, 0.55f, vol, delay: 0.42f, release: 0.4f);
                t.vibratoHz = 5.5f; t.vibratoDepth = 0.15f;
                return t;
            }
            var best = new Sfx { name = "newbest", tones = new[]
            {
                bestRun, Chord(1319f, 0.20f), Chord(1568f, 0.18f), Chord(2093f, 0.14f),
                T(Wave.Sine, 3136f, 0.05f, 0.06f, delay: 0.42f, release: 0.4f),
                T(Wave.Sine, 4186f, 0.05f, 0.05f, delay: 0.55f, release: 0.35f),
            }};

            // boost: the SPEED UP! surge as a zone begins - rising air plus an engine sweep.
            var boost = new Sfx { name = "boost", tones = new[]
            {
                T(Wave.Noise, 700f, 0.42f, 0.20f, endHz: 6500f, attack: 0.12f, release: 0.30f),
                T(Wave.Saw, 98f, 0.48f, 0.07f, endHz: 392f, attack: 0.08f, release: 0.22f),
                T(Wave.Pulse, 196f, 0.40f, 0.05f, endHz: 784f, attack: 0.06f, release: 0.2f, duty: 0.25f),
            }};

            // gumdrop: a short soft bloop; AudioManager climbs it a semitone per gumdrop in a trail.
            var gumdrop = new Sfx { name = "gumdrop", tones = new[]
            {
                T(Wave.Sine, 880f, 0.03f, 0.26f, endHz: 1320f, release: 0.06f),
                T(Wave.Triangle, 1760f, 0.02f, 0.08f, delay: 0.02f, release: 0.05f),
            }};

            // pickup: a power-up grabbed - quick rising sparkle arpeggio over a warm blip.
            var sparkle = T(Wave.Pulse, 784f, 0.22f, 0.10f, duty: 0.125f, release: 0.10f);
            sparkle.arp = new[] { 0f, 7f, 12f, 19f, 24f }; sparkle.arpStep = 0.035f;
            var pickup = new Sfx { name = "pickup", tones = new[]
            {
                T(Wave.Triangle, 392f, 0.10f, 0.26f, endHz: 784f, release: 0.10f),
                sparkle,
                T(Wave.Sine, 3136f, 0.04f, 0.05f, delay: 0.16f, release: 0.2f),
            }};

            // shield: the wrong gate bounces off - a glassy ping with a soft thud under it.
            var ping = T(Wave.Sine, 1568f, 0.05f, 0.24f, release: 0.35f);
            ping.vibratoHz = 9f; ping.vibratoDepth = 0.4f;
            var shield = new Sfx { name = "shield", tones = new[]
            {
                ping,
                T(Wave.Sine, 2349f, 0.04f, 0.10f, delay: 0.03f, release: 0.3f),
                T(Wave.Triangle, 196f, 0.06f, 0.24f, endHz: 98f, release: 0.10f),
                T(Wave.Noise, 6000f, 0.03f, 0.06f, endHz: 2000f, release: 0.08f),
            }};

            return new[] { move, correct, wrong, zone, streak, coin, press, back, tick, go, over, best, boost,
                           gumdrop, pickup, shield };
        }

        private static Instrument[] DefaultInstruments() => new[]
        {
            new Instrument { name = "lead", wave = Wave.Pulse, duty = 0.25f, attack = 0.005f, decay = 0.10f, sustain = 0.65f,
                             release = 0.07f, volume = 0.13f, vibratoHz = 5.5f, vibratoDepth = 0.22f, vibratoDelay = 0.14f },
            new Instrument { name = "counter", wave = Wave.Pulse, duty = 0.5f, attack = 0.004f, decay = 0.08f, sustain = 0.4f,
                             release = 0.05f, volume = 0.06f },
            new Instrument { name = "arp", wave = Wave.Pulse, duty = 0.125f, attack = 0.002f, decay = 0.05f, sustain = 0.25f,
                             release = 0.03f, volume = 0.055f },
            new Instrument { name = "bass", wave = Wave.Triangle, attack = 0.003f, decay = 0.12f, sustain = 0.75f,
                             release = 0.04f, volume = 0.34f },
            new Instrument { name = "bell", wave = Wave.Sine, attack = 0.002f, release = 0.15f, volume = 0.16f,
                             bellDecay = 4.5f, octaveUp = 0.35f },
            new Instrument { name = "pad", wave = Wave.Pulse, duty = 0.5f, attack = 0.03f, decay = 0.2f, sustain = 0.5f,
                             release = 0.12f, volume = 0.035f, vibratoHz = 4f, vibratoDepth = 0.08f, vibratoDelay = 0f },
        };

        // Original tunes (C major). Menu: easy-going I-iii-IV-V at 104 bpm with a music-box bell.
        // Race: I-vi-IV-V at 144 bpm, split into a base layer (bass, arp, drums) and a lead layer
        // that the game fades in as the streak builds. Both race layers are the same length so they
        // stay locked when looped together.
        private static Track[] DefaultTracks() => new[]
        {
            new Track
            {
                name = "menu", bpm = 104f, bars = 8, volume = 0.9f, channels = new[]
                {
                    new Channel { instrument = "bell", pattern =
                        "G5 . . . E5 . . . C6 . . . G5 . . . | B5 . . . G5 . . . E5 . . . G5 . . . | " +
                        "A5 . . . C6 . . . F5 . . . A5 . . . | G5 . . . B5 . . . D6 . . . B5 . . . | " +
                        "C6 . . . G5 . . . E5 . G5 . C6 . . . | B5 . . . G5 . . . E5 . . . B4 . . . | " +
                        "A5 . . . F5 . . . G5 . . . D6 . . . | C6 . . . . . . . G5 . E5 . C5 . . ." },
                    new Channel { instrument = "bass", pattern =
                        "C3 - . . G3 - . . C3 - . . G3 - . . | E3 - . . B3 - . . E3 - . . B3 - . . | " +
                        "F2 - . . C3 - . . F2 - . . C3 - . . | G2 - . . D3 - . . G2 - . . D3 - . . | " +
                        "C3 - . . G3 - . . C3 - . . G3 - . . | E3 - . . B3 - . . E3 - . . B3 - . . | " +
                        "F2 - . . C3 - . . G2 - . . D3 - . . | C3 - . . G3 - . . C3 - - - - - . ." },
                    new Channel { instrument = "pad", pattern =
                        "E4 - - - - - - - - - - - - - - . | E4 - - - - - - - - - - - - - - . | " +
                        "F4 - - - - - - - - - - - - - - . | D4 - - - - - - - - - - - - - - . | " +
                        "E4 - - - - - - - - - - - - - - . | E4 - - - - - - - - - - - - - - . | " +
                        "F4 - - - - - - - D4 - - - - - - . | E4 - - - - - - - - - - - - - - ." },
                    new Channel { instrument = "pad", pattern =
                        "G4 - - - - - - - - - - - - - - . | B4 - - - - - - - - - - - - - - . | " +
                        "A4 - - - - - - - - - - - - - - . | B4 - - - - - - - - - - - - - - . | " +
                        "G4 - - - - - - - - - - - - - - . | B4 - - - - - - - - - - - - - - . | " +
                        "A4 - - - - - - - B4 - - - - - - . | G4 - - - - - - - - - - - - - - ." },
                    new Channel { instrument = "drums", pattern =
                        "k . h . . . h . k . h . . . h h | k . h . . . h . k . h . . . h . | " +
                        "k . h . . . h . k . h . . . h h | k . h . . . h . k . h . s . h . | " +
                        "k . h . . . h . k . h . . . h h | k . h . . . h . k . h . . . h . | " +
                        "k . h . . . h . k . h . . . h h | k . h . s . h . k . s . s . s ." },
                },
            },
            new Track
            {
                name = "run_base", bpm = 144f, bars = 8, volume = 1f, channels = new[]
                {
                    new Channel { instrument = "bass", pattern =
                        "C3 . C4 . C3 . C4 . C3 . C4 . C3 . C4 . | A2 . A3 . A2 . A3 . A2 . A3 . A2 . A3 . | " +
                        "F2 . F3 . F2 . F3 . F2 . F3 . F2 . F3 . | G2 . G3 . G2 . G3 . G2 . G3 . B2 . D3 . | " +
                        "C3 . C4 . C3 . C4 . C3 . C4 . C3 . C4 . | A2 . A3 . A2 . A3 . A2 . A3 . A2 . A3 . | " +
                        "F2 . F3 . F2 . F3 . F2 . F3 . F2 . F3 . | G2 . G3 . G2 . G3 . G2 G2 G3 G3 B2 B2 D3 D3" },
                    new Channel { instrument = "arp", pattern =
                        "C5 E5 G5 C6 C5 E5 G5 C6 C5 E5 G5 C6 C5 E5 G5 C6 | A4 C5 E5 A5 A4 C5 E5 A5 A4 C5 E5 A5 A4 C5 E5 A5 | " +
                        "F4 A4 C5 F5 F4 A4 C5 F5 F4 A4 C5 F5 F4 A4 C5 F5 | G4 B4 D5 G5 G4 B4 D5 G5 G4 B4 D5 G5 G4 B4 D5 G5 | " +
                        "C5 E5 G5 C6 C5 E5 G5 C6 C5 E5 G5 C6 C5 E5 G5 C6 | A4 C5 E5 A5 A4 C5 E5 A5 A4 C5 E5 A5 A4 C5 E5 A5 | " +
                        "F4 A4 C5 F5 F4 A4 C5 F5 F4 A4 C5 F5 F4 A4 C5 F5 | G4 B4 D5 G5 G4 B4 D5 G5 G4 B4 D5 G5 B4 D5 G5 B5" },
                    new Channel { instrument = "drums", pattern =
                        "k . h . s . h . k . k h s . h h | k . h . s . h . k . k h s . h o | " +
                        "k . h . s . h . k . k h s . h h | k . h . s . h . k . k h s . s s | " +
                        "k . h . s . h . k . k h s . h h | k . h . s . h . k . k h s . h o | " +
                        "k . h . s . h . k . k h s . h h | k . s . s . s s k s s s s s s s" },
                },
            },
            new Track
            {
                name = "run_lead", bpm = 144f, bars = 8, volume = 1f, channels = new[]
                {
                    new Channel { instrument = "lead", pattern =
                        "E5 - - G5 - - C6 - - - B5 - G5 - E5 - | A5 - - - G5 - E5 - C5 - - - E5 - - - | " +
                        "F5 - - A5 - - C6 - - - A5 - F5 - A5 - | G5 - - - - - D5 - G5 - B5 - D6 - - - | " +
                        "E6 - - D6 - - C6 - - - G5 - E5 - G5 - | A5 - C6 - A5 - E5 - - - C5 - E5 - - - | " +
                        "F5 - A5 - C6 - F6 - - - E6 - C6 - A5 - | B5 - - - D6 - - - G6 - - - - - . ." },
                    new Channel { instrument = "counter", pattern =
                        "C5 - - - . . E5 - . . G5 - . . E5 - | C5 - - - . . E5 - . . A4 - . . C5 - | " +
                        "A4 - - - . . C5 - . . F5 - . . C5 - | B4 - - - . . D5 - . . G4 - . . B4 - | " +
                        "C5 - - - . . E5 - . . G5 - . . E5 - | C5 - - - . . E5 - . . A4 - . . C5 - | " +
                        "A4 - - - . . C5 - . . F5 - . . A5 - | G5 - - - B5 - - - D6 - - - . . . ." },
                },
            },
        };
    }
}
