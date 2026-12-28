using System;
using System.Collections.Generic;
using CandyKart.Data;
using UnityEngine;
using Wave = CandyKart.Data.SoundDesign.Wave;

namespace CandyKart.Systems
{
    /// <summary>
    /// Renders <see cref="SoundDesign"/> data into PCM. Pure C#, deterministic (fixed noise seed),
    /// no allocation beyond the output buffers.
    ///
    /// Pulse and saw voices use polyBLEP edge correction, so high notes stay clean instead of
    /// aliasing into a harsh fizz. Music is rendered into a buffer exactly one loop long, and
    /// every note's release wraps around to the start, so the loop point is seamless.
    /// </summary>
    public static class Synth
    {
        // ---------------------------------------------------------------- oscillators

        private static float PolyBlep(float t, float dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1f; }
            if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; }
            return 0f;
        }

        private struct Osc
        {
            public float phase;      // 0..1
            public float noise;      // sample-and-hold value for Noise
            public uint lfsr;

            public float Next(Wave wave, float hz, float duty, int rate)
            {
                float dt = Mathf.Clamp(hz / rate, 0f, 0.49f);
                float t = phase;
                float v;
                switch (wave)
                {
                    case Wave.Sine:
                        v = Mathf.Sin(t * 2f * Mathf.PI);
                        break;
                    case Wave.Triangle:
                        v = 1f - 4f * Mathf.Abs(t - 0.5f);
                        break;
                    case Wave.Saw:
                        v = 2f * t - 1f - PolyBlep(t, dt);
                        break;
                    case Wave.Noise:
                        // Pitched noise: a new random level every cycle, like the NES noise channel.
                        if (t + dt >= 1f || noise == 0f)
                        {
                            lfsr = lfsr * 1664525u + 1013904223u;
                            noise = ((lfsr >> 8) & 0xFFFF) / 32767.5f - 1f;
                        }
                        v = noise;
                        break;
                    default: // Pulse
                        v = (t < duty ? 1f : -1f) + PolyBlep(t, dt) - PolyBlep(Frac(t + 1f - duty), dt);
                        v -= 2f * duty - 1f; // remove DC so narrow pulses don't thump
                        break;
                }
                phase += dt;
                if (phase >= 1f) phase -= 1f;
                return v;
            }
        }

        private static float Frac(float x) => x - Mathf.Floor(x);

        private static float Semis(float s) => Mathf.Pow(2f, s / 12f);

        // ---------------------------------------------------------------- SFX

        public static float[] RenderSfx(SoundDesign.Sfx sfx, int rate)
        {
            float length = 0f;
            foreach (var t in sfx.tones) length = Mathf.Max(length, t.delay + t.attack + t.hold + t.release);
            var buf = new float[Mathf.Max(1, Mathf.CeilToInt((length + 0.01f) * rate))];
            uint seed = 0x9E3779B9u;
            foreach (var tone in sfx.tones) RenderTone(tone, buf, rate, seed++);
            Finish(buf, 1.2f, fadeOut: true);
            return buf;
        }

        private static void RenderTone(SoundDesign.Tone tone, float[] buf, int rate, uint seed)
        {
            int start = Mathf.RoundToInt(tone.delay * rate);
            float dur = tone.attack + tone.hold + tone.release;
            int n = Mathf.CeilToInt(dur * rate);
            var osc = new Osc { lfsr = seed };
            bool slide = tone.endHz > 0f && !Mathf.Approximately(tone.endHz, tone.hz);
            float slideSpan = Mathf.Max(0.001f, tone.attack + tone.hold);
            for (int i = 0; i < n && start + i < buf.Length; i++)
            {
                float time = i / (float)rate;
                float hz = tone.hz;
                if (slide) hz = tone.hz * Mathf.Pow(tone.endHz / tone.hz, Mathf.Clamp01(time / slideSpan));
                if (tone.jumpAt > 0f && time >= tone.jumpAt) hz *= tone.jumpRatio;
                if (tone.arp != null && tone.arp.Length > 0 && tone.arpStep > 0f)
                    hz *= Semis(tone.arp[Mathf.Min(tone.arp.Length - 1, (int)(time / tone.arpStep))]);
                if (tone.vibratoHz > 0f) hz *= Semis(tone.vibratoDepth * Mathf.Sin(2f * Mathf.PI * tone.vibratoHz * time));

                float env;
                if (time < tone.attack) env = time / Mathf.Max(0.0001f, tone.attack);
                else if (time < tone.attack + tone.hold) env = 1f;
                else
                {
                    float r = Mathf.Clamp01((time - tone.attack - tone.hold) / Mathf.Max(0.0001f, tone.release));
                    env = (1f - r) * (1f - r);
                }
                buf[start + i] += osc.Next(tone.wave, hz, tone.duty, rate) * env * tone.volume;
            }
        }

        // ---------------------------------------------------------------- music

        private static readonly Dictionary<char, int> NoteBase = new Dictionary<char, int>
        { { 'C', 0 }, { 'D', 2 }, { 'E', 4 }, { 'F', 5 }, { 'G', 7 }, { 'A', 9 }, { 'B', 11 } };

        /// <summary>"C5", "F#4", "Bb3" → Hz (A4 = 440). Returns 0 for anything else.</summary>
        public static float NoteHz(string token)
        {
            if (string.IsNullOrEmpty(token) || !NoteBase.TryGetValue(char.ToUpperInvariant(token[0]), out int semi)) return 0f;
            int i = 1;
            if (i < token.Length && token[i] == '#') { semi++; i++; }
            else if (i < token.Length && token[i] == 'b') { semi--; i++; }
            if (!int.TryParse(token.Substring(i), out int octave)) return 0f;
            int midi = (octave + 1) * 12 + semi;
            return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        }

        public static List<string> Tokens(string pattern)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(pattern)) return list;
            foreach (string raw in pattern.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                if (raw != "|") list.Add(raw);
            return list;
        }

        private const int StepsPerBeat = 4;

        public static int TrackSteps(SoundDesign.Track track) => track.bars * 4 * StepsPerBeat;

        public static float StepSeconds(SoundDesign.Track track) => 60f / track.bpm / StepsPerBeat;

        /// <summary>Samples in one loop of the track.</summary>
        public static int LoopSamples(SoundDesign.Track track, int rate) =>
            Mathf.RoundToInt(TrackSteps(track) * StepSeconds(track) * rate);

        /// <summary>Whole track at once (editor previews). The game renders channel by channel.</summary>
        public static float[] RenderTrack(SoundDesign design, SoundDesign.Track track, int rate)
        {
            var buf = new float[LoopSamples(track, rate)];
            for (int c = 0; c < track.channels.Length; c++) RenderChannel(design, track, c, buf, rate);
            FinishTrack(design, track, buf);
            return buf;
        }

        /// <summary>Adds one channel of the track into <paramref name="buf"/> (one loop long).</summary>
        public static void RenderChannel(SoundDesign design, SoundDesign.Track track, int channel, float[] buf, int rate)
        {
            int steps = TrackSteps(track);
            float stepSec = StepSeconds(track);
            SoundDesign.Channel ch = track.channels[channel];
            uint seed = 12345u + (uint)channel * 7919u;
            List<string> tok = Tokens(ch.pattern);
            if (tok.Count != steps)
                Debug.LogWarning($"[synth] {track.name}/{ch.instrument}: {tok.Count} steps, expected {steps}.");

            if (ch.instrument == "drums")
            {
                for (int s = 0; s < steps && s < tok.Count; s++)
                {
                    int at = Mathf.RoundToInt(s * stepSec * rate);
                    switch (tok[s])
                    {
                        case "k": Kick(buf, at, rate, design.kickVolume); break;
                        case "s": Snare(buf, at, rate, design.snareVolume, seed++); break;
                        case "h": Hat(buf, at, rate, design.hatVolume, 0.045f, seed++); break;
                        case "o": Hat(buf, at, rate, design.hatVolume * 0.9f, 0.16f, seed++); break;
                    }
                }
                return;
            }

            SoundDesign.Instrument inst = design.FindInstrument(ch.instrument);
            if (inst == null) { Debug.LogWarning($"[synth] unknown instrument '{ch.instrument}'"); return; }

            for (int s = 0; s < steps && s < tok.Count; s++)
            {
                float hz = NoteHz(tok[s]);
                if (hz <= 0f) continue;
                int len = 1;
                while (s + len < steps && s + len < tok.Count && tok[s + len] == "-") len++;
                int at = Mathf.RoundToInt(s * stepSec * rate);
                Note(buf, at, len * stepSec, hz, inst, rate, seed++);
                if (inst.octaveUp > 0f) Note(buf, at, len * stepSec, hz * 2f, inst, rate, seed++, inst.octaveUp);
            }
        }

        /// <summary>Track volume and the mix-bus soft clip, once every channel is in.</summary>
        public static void FinishTrack(SoundDesign design, SoundDesign.Track track, float[] buf)
        {
            for (int i = 0; i < buf.Length; i++) buf[i] *= track.volume;
            Finish(buf, design.mixDrive, fadeOut: false);
        }

        private static void Note(float[] buf, int at, float length, float hz, SoundDesign.Instrument inst, int rate,
            uint seed, float gain = 1f)
        {
            float total = length + inst.release;
            int n = Mathf.CeilToInt(total * rate);
            var osc = new Osc { lfsr = seed };
            int N = buf.Length;
            float f = hz;
            float bell = 1f;
            float bellStep = inst.bellDecay > 0f ? Mathf.Exp(-inst.bellDecay / rate) : 1f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                // Vibrato is slow (a few Hz): refreshing it every 16 samples is inaudible and much cheaper.
                if ((i & 15) == 0)
                {
                    f = hz;
                    if (inst.vibratoHz > 0f && t > inst.vibratoDelay)
                        f *= Semis(inst.vibratoDepth * Mathf.Sin(2f * Mathf.PI * inst.vibratoHz * (t - inst.vibratoDelay)));
                }

                float env;
                if (inst.bellDecay > 0f)
                {
                    if (t < inst.attack) env = t / Mathf.Max(0.0001f, inst.attack);
                    else { env = bell; bell *= bellStep; }
                    if (t > length) env *= 1f - Mathf.Clamp01((t - length) / Mathf.Max(0.0001f, inst.release));
                }
                else
                {
                    if (t < inst.attack) env = t / Mathf.Max(0.0001f, inst.attack);
                    else if (t < inst.attack + inst.decay) env = Mathf.Lerp(1f, inst.sustain, (t - inst.attack) / Mathf.Max(0.0001f, inst.decay));
                    else env = inst.sustain;
                    if (t > length)
                    {
                        float r = Mathf.Clamp01((t - length) / Mathf.Max(0.0001f, inst.release));
                        env *= 1f - r;
                    }
                }

                float v = osc.Next(inst.wave, f, inst.duty, rate);
                if (inst.wave == Wave.Sine && inst.bellDecay > 0f)
                    v = 0.8f * v + 0.2f * Mathf.Sin(osc.phase * 6f * Mathf.PI); // a touch of 3rd harmonic: music box
                buf[(at + i) % N] += v * env * inst.volume * gain;
            }
        }

        // ---------------------------------------------------------------- drums

        private static void Kick(float[] buf, int at, int rate, float vol)
        {
            int n = Mathf.CeilToInt(0.32f * rate);
            float phase = 0f;
            int N = buf.Length;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float hz = 48f + 120f * Mathf.Exp(-t * 30f);
                phase += hz / rate;
                float v = Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Exp(-t * 9f);
                if (i < rate * 0.003f) v += 0.4f * (1f - i / (rate * 0.003f)); // beater click
                buf[(at + i) % N] += v * vol;
            }
        }

        private static void Snare(float[] buf, int at, int rate, float vol, uint seed)
        {
            int n = Mathf.CeilToInt(0.2f * rate);
            uint lfsr = seed * 2654435761u + 1u;
            float prev = 0f, phase = 0f;
            int N = buf.Length;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lfsr = lfsr * 1664525u + 1013904223u;
                float white = ((lfsr >> 8) & 0xFFFF) / 32767.5f - 1f;
                float hp = white - prev * 0.55f; prev = white;            // brighten the noise
                phase += (200f - 60f * Mathf.Clamp01(t * 20f)) / rate;    // tonal "zap" body
                float body = (1f - 4f * Mathf.Abs(Frac(phase) - 0.5f)) * Mathf.Exp(-t * 35f);
                float v = hp * Mathf.Exp(-t * 20f) * 0.75f + body * 0.55f;
                buf[(at + i) % N] += v * vol;
            }
        }

        private static void Hat(float[] buf, int at, int rate, float vol, float decaySec, uint seed)
        {
            int n = Mathf.CeilToInt(decaySec * 3f * rate);
            uint lfsr = seed * 2246822519u + 7u;
            float prev = 0f;
            int N = buf.Length;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lfsr = lfsr * 1664525u + 1013904223u;
                float white = ((lfsr >> 8) & 0xFFFF) / 32767.5f - 1f;
                float hp = white - prev; prev = white;                    // strong high-pass: sizzle only
                buf[(at + i) % N] += hp * 0.5f * Mathf.Exp(-t / decaySec) * vol;
            }
        }

        // ---------------------------------------------------------------- mix bus

        /// <summary>Soft clip (tanh) with drive, normalised so a full-scale peak stays at ~0.9.</summary>
        private static void Finish(float[] buf, float drive, bool fadeOut)
        {
            float d = Mathf.Max(0.1f, drive);
            float norm = 0.9f / (float)Math.Tanh(d);
            for (int i = 0; i < buf.Length; i++) buf[i] = (float)Math.Tanh(buf[i] * d) * norm * 0.85f;
            if (!fadeOut) return;
            int fade = Mathf.Min(buf.Length, 64);
            for (int i = 0; i < fade; i++) buf[buf.Length - 1 - i] *= i / (float)fade;
        }

        // ---------------------------------------------------------------- clips

        public static AudioClip ToClip(string name, float[] data, int rate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
