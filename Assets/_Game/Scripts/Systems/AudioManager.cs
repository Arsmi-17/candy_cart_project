using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>
    /// One-shot SFX off a small round-robin of AudioSources, plus layered music. It subscribes to
    /// <see cref="GameEvents"/> rather than being called from gameplay, so gameplay has no idea
    /// sound exists.
    ///
    /// Every clip is synthesised at startup from <see cref="SoundDesign"/> (the brief allows no
    /// audio files). A clip dropped into <see cref="AudioLibrary"/> still wins, so real recordings
    /// can replace any synth sound one at a time.
    ///
    /// The race music is two loops of identical length started on the same DSP tick: a base
    /// (bass, arpeggio, drums) and a lead melody whose volume follows the streak. Play well and the
    /// tune joins in; crash and it drops out.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [SerializeField] private AudioLibrary library;
        [SerializeField] private SoundDesign design;

        [Tooltip("Sources used round-robin for one-shots. Six is plenty for this game.")]
        [SerializeField] private AudioSource[] sfxSources = new AudioSource[0];

        [SerializeField] private AudioSource musicSource;

        [Tooltip("Seconds taken to fade between the menu loop and the run loop.")]
        [SerializeField] private float musicFadeSeconds = 0.6f;

        [Header("Reactive music")]
        [Tooltip("Streak at which the race melody is fully in.")]
        [SerializeField] private int leadFullAtStreak = 3;
        [Tooltip("Lead level with no streak (0 = only bass and drums).")]
        [SerializeField, Range(0f, 1f)] private float leadFloor = 0.25f;
        [Tooltip("Music level while paused, as a fraction.")]
        [SerializeField, Range(0f, 1f)] private float pausedDuck = 0.35f;
        [Tooltip("Correct-gate pitch climb per point of score, capped (game-balance: 520 + 18n Hz, n ≤ 20).")]
        [SerializeField] private float correctHzPerPoint = 18f;
        [SerializeField] private float correctBaseHz = 520f;
        [SerializeField] private int correctClimbCap = 20;

        private int _nextSource;
        private AudioSource _layerSource;
        private readonly Dictionary<string, AudioClip> _synth = new Dictionary<string, AudioClip>();
        private AudioClip _menuLoop, _runBase, _runLead;

        private enum Music { None, Menu, Run }
        private Music _wanted = Music.None, _playing = Music.None;
        private int _musicZone;
        private float _musicPitch = 1f;
        private float _fade = 0f;          // 0..1 master fade for the current music
        private float _leadLevel;
        private float _resumeMusicAt = -1f;
        private GameState _state = GameState.Menu;
        private int _streak;

        /// <summary>
        /// The player's own Sound toggle. The platform's volume button is a separate layer
        /// (<see cref="ArsmiPlatform.PlatformMuted"/>) and the two are deliberately not the
        /// same switch: folding them together would let the platform's override be written
        /// into the save, after which the player's button could never turn the music back on.
        /// </summary>
        public bool Muted
        {
            get => SaveSystem.Profile.Muted;
            set
            {
                SaveSystem.Profile.Muted = value;
                SaveSystem.Save();
                ApplyMute();

                // Keep the platform's own volume button showing what the player just chose.
                ArsmiPlatform.PushMuteToPlatform(value);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            ApplyMute();

            if (musicSource != null)
            {
                _layerSource = gameObject.AddComponent<AudioSource>();
                _layerSource.outputAudioMixerGroup = musicSource.outputAudioMixerGroup;
                _layerSource.playOnAwake = false;
                _layerSource.loop = true;
                _layerSource.spatialBlend = 0f;
                _layerSource.priority = musicSource.priority;
                musicSource.loop = true;
                musicSource.playOnAwake = false;
            }

            BuildSfx();
            StartCoroutine(BuildMusic());
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            GameEvents.StateChanged += OnStateChanged;
            GameEvents.GateCleared += OnGateCleared;
            GameEvents.GateMissed += OnGateMissed;
            GameEvents.ZoneEntered += OnZoneEntered;
            GameEvents.StreakMilestone += OnStreakMilestone;
            GameEvents.NewBestReached += OnNewBest;
            GameEvents.ResumeCountdown += OnResumeCountdown;
            GameEvents.RunEnded += OnRunEnded;
            GameEvents.GateGraded += OnGateGraded;
            GameEvents.GumdropCollected += OnGumdrop;
            GameEvents.PowerUpCollected += OnPowerUp;
            GameEvents.ShieldSaved += OnShieldSaved;
            ArsmiPlatform.PlatformMuteChanged += ApplyMute;
            SaveSystem.Reloaded += ApplyMute;   // the Sound setting may have come from another device

            // The platform can answer the volume question while the boot scene is still up,
            // before this object exists, so take the current value rather than only changes.
            ApplyMute();
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= OnStateChanged;
            GameEvents.GateCleared -= OnGateCleared;
            GameEvents.GateMissed -= OnGateMissed;
            GameEvents.ZoneEntered -= OnZoneEntered;
            GameEvents.StreakMilestone -= OnStreakMilestone;
            GameEvents.NewBestReached -= OnNewBest;
            GameEvents.ResumeCountdown -= OnResumeCountdown;
            GameEvents.RunEnded -= OnRunEnded;
            GameEvents.GateGraded -= OnGateGraded;
            GameEvents.GumdropCollected -= OnGumdrop;
            GameEvents.PowerUpCollected -= OnPowerUp;
            GameEvents.ShieldSaved -= OnShieldSaved;
            ArsmiPlatform.PlatformMuteChanged -= ApplyMute;
            SaveSystem.Reloaded -= ApplyMute;
        }

        // --- synthesis ----------------------------------------------------------

        private SoundDesign Design
        {
            get
            {
                if (design == null) design = ScriptableObject.CreateInstance<SoundDesign>(); // code defaults
                return design;
            }
        }

        private void BuildSfx()
        {
            SoundDesign d = Design;
            foreach (SoundDesign.Sfx s in d.sfx)
            {
                if (s == null || string.IsNullOrEmpty(s.name) || s.tones == null) continue;
                _synth[s.name] = Synth.ToClip("sfx_" + s.name, Synth.RenderSfx(s, d.sampleRate), d.sampleRate);
            }
            // A saved asset predates any sound added since; fill those in from the code defaults.
            foreach (SoundDesign.Sfx s in SoundDesign.Defaults())
            {
                if (_synth.ContainsKey(s.name)) continue;
                _synth[s.name] = Synth.ToClip("sfx_" + s.name, Synth.RenderSfx(s, d.sampleRate), d.sampleRate);
            }
        }

        private IEnumerator BuildMusic()
        {
            SoundDesign d = Design;
            // The menu tune first (it is needed first), then the race layers. Rendered one channel
            // per frame, so a single-threaded WebGL build never freezes on boot.
            var result = new AudioClip[1];
            if (library != null && library.MenuLoop != null) _menuLoop = library.MenuLoop;
            else { yield return RenderTrack(d, "menu", result); _menuLoop = result[0]; }

            if (library != null && library.RunLoop != null) _runBase = library.RunLoop;
            else { yield return RenderTrack(d, "run_base", result); _runBase = result[0]; }

            yield return RenderTrack(d, "run_lead", result);
            _runLead = result[0];
            if (_runLead != null && _runBase != null && _runLead.samples != _runBase.samples)
            {
                Debug.LogWarning("[audio] run_lead and run_base differ in length; the lead layer is off.");
                _runLead = null;
            }
        }

        private static IEnumerator RenderTrack(SoundDesign d, string id, AudioClip[] result)
        {
            result[0] = null;
            SoundDesign.Track t = d.FindTrack(id);
            if (t == null || t.channels == null) yield break;
            var buf = new float[Synth.LoopSamples(t, d.sampleRate)];
            for (int c = 0; c < t.channels.Length; c++)
            {
                Synth.RenderChannel(d, t, c, buf, d.sampleRate);
                yield return null;
            }
            Synth.FinishTrack(d, t, buf);
            result[0] = Synth.ToClip("music_" + id, buf, d.sampleRate);
        }

        private AudioClip Synth_(string id) => _synth.TryGetValue(id, out AudioClip c) ? c : null;

        // --- music --------------------------------------------------------------

        private void Update()
        {
            if (musicSource == null) return;
            float dt = Time.unscaledDeltaTime;

            if (_resumeMusicAt > 0f && Time.unscaledTime >= _resumeMusicAt)
            {
                _resumeMusicAt = -1f;
                _wanted = Music.Menu;
            }

            float rate = 1f / Mathf.Max(0.05f, musicFadeSeconds);
            if (_wanted != _playing)
            {
                _fade = Mathf.MoveTowards(_fade, 0f, dt * rate * 2f);
                if (_fade <= 0.001f || !musicSource.isPlaying) StartMusic(_wanted);
            }
            else
            {
                _fade = Mathf.MoveTowards(_fade, 1f, dt * rate);
            }

            float master = library != null ? library.MusicVolume : 0.45f;
            float duck = _state == GameState.Paused ? pausedDuck : 1f;
            musicSource.volume = master * _fade * duck;

            // The run tune quickens a touch with every zone. Both layers share one pitch, so
            // they stay locked together.
            float pitchTarget = 1f;
            GameManager game = GameManager.Instance;
            if (_playing == Music.Run && game != null && game.Config != null)
                pitchTarget = Mathf.Min(game.Config.MaxMusicPitch, 1f + game.Config.MusicPitchPerZone * _musicZone);
            _musicPitch = Mathf.MoveTowards(_musicPitch, pitchTarget, dt * 0.05f);
            musicSource.pitch = _musicPitch;
            if (_layerSource != null) _layerSource.pitch = _musicPitch;

            if (_layerSource != null)
            {
                float leadTarget = _playing == Music.Run
                    ? Mathf.Lerp(leadFloor, 1f, Mathf.Clamp01(_streak / (float)Mathf.Max(1, leadFullAtStreak)))
                    : 0f;
                _leadLevel = Mathf.MoveTowards(_leadLevel, leadTarget, dt * 1.5f);
                _layerSource.volume = master * _fade * duck * _leadLevel;
            }
        }

        private void StartMusic(Music which)
        {
            AudioClip main = which == Music.Menu ? _menuLoop : which == Music.Run ? _runBase : null;
            AudioClip layer = which == Music.Run ? _runLead : null;
            if (which != Music.None && main == null) return; // still rendering; try next frame

            musicSource.Stop();
            if (_layerSource != null) _layerSource.Stop();
            _playing = which;
            _fade = 0f;
            _musicPitch = 1f;   // every tune starts at its own tempo; the run's climbs from there
            if (main == null) return;

            // Same DSP tick for both layers, so they stay locked for the whole session.
            double at = AudioSettings.dspTime + 0.06;
            musicSource.clip = main;
            musicSource.PlayScheduled(at);
            if (_layerSource != null && layer != null)
            {
                _layerSource.clip = layer;
                _layerSource.PlayScheduled(at);
            }
        }

        // --- public API ------------------------------------------------------

        public void PlayUiPress() { if (library != null) Play(library.UiPress, "press"); }
        public void PlayUiBack() { if (library != null) Play(library.UiBack, "back"); }
        public void PlayLaneChange() { if (library != null) Play(library.LaneChange, "move"); }
        public void PlayCoin() { if (library != null) Play(library.CoinPickup, "coin"); }

        public void Play(AudioLibrary.Cue cue) => Play(cue, null);

        private void Play(AudioLibrary.Cue cue, string synthId, float pitch = 0f)
        {
            AudioClip clip = cue.clip != null ? cue.clip : Synth_(synthId);
            PlayClip(clip, cue.volume <= 0f ? 1f : cue.volume, pitch > 0f ? pitch : cue.RandomPitch());
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || sfxSources.Length == 0) return;

            AudioSource source = sfxSources[_nextSource];
            _nextSource = (_nextSource + 1) % sfxSources.Length;
            if (source == null) return;

            source.pitch = pitch;
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        // --- event handlers ---------------------------------------------------

        private void OnStateChanged(GameState from, GameState to)
        {
            _state = to;
            // The music drops out on the hit and stays out while CONTINUE? is asked.
            if (to == GameState.Crashing || to == GameState.ReviveOffer) { _wanted = Music.None; _resumeMusicAt = -1f; return; }
            if (to == GameState.GameOver) return; // OnRunEnded plays a jingle, then brings the menu tune back
            _resumeMusicAt = -1f;
            _wanted = to.IsDuringRun() ? Music.Run : Music.Menu;
            if (to.IsDuringRun() && !from.IsDuringRun()) _streak = 0;
        }

        private void OnGateCleared(int score, int streak)
        {
            _streak = streak;
            if (library == null) return;
            // game-balance: correct notes are 520 + 18n Hz with n = min(score, 20).
            float n = Mathf.Min(score, correctClimbCap);
            float pitch = (correctBaseHz + correctHzPerPoint * n) / correctBaseHz;
            Play(library.GateCorrect, "correct", pitch);
        }

        private void OnGateMissed(CandyColorDef sign, CandyColorDef hit)
        {
            _streak = 0;
            if (library != null) Play(library.GateWrong, "wrong", 1f);
        }

        private void OnZoneEntered(int index, ZoneDef zone)
        {
            _musicZone = Mathf.Max(0, index);
            if (library != null && index > 0) Play(library.ZoneFanfare, "zone", 1f);
            if (index > 0) PlayClip(Synth_("boost"), 0.8f, 1f);   // SPEED UP!
        }

        private void OnNewBest(int score)
        {
            PlayClip(Synth_("newbest"), 0.9f, 1f);
        }

        private void OnStreakMilestone(int streak)
        {
            if (library != null) Play(library.StreakMilestone, "streak", 1f);
        }

        private void OnResumeCountdown(int secondsLeft)
        {
            PlayClip(Synth_(secondsLeft > 0 ? "tick" : "go"), 0.9f, 1f);
        }

        private void OnGateGraded(GateScore score)
        {
            // A PERFECT gets a bright sparkle on top of the gate chime, so the grade is heard
            // as well as read. Higher still once the combo is paying a multiplier.
            if (score.Grade != GateGrade.Perfect) return;
            PlayClip(Synth_("coin"), 0.55f, score.Multiplier > 1 ? 1.5f : 1.3f);
        }

        private int _gumdropChain;
        private float _lastGumdropAt = -10f;

        private void OnGumdrop(int coins)
        {
            // A trail plays as a rising run: a semitone up per gumdrop, reset after a pause.
            _gumdropChain = Time.unscaledTime - _lastGumdropAt < 0.6f ? Mathf.Min(_gumdropChain + 1, 12) : 0;
            _lastGumdropAt = Time.unscaledTime;
            PlayClip(Synth_("gumdrop"), 0.7f, Mathf.Pow(2f, _gumdropChain / 12f));
        }

        private void OnPowerUp(PowerUpSet.PowerUpDef def) => PlayClip(Synth_("pickup"), 0.9f, 1f);

        private void OnShieldSaved(int gates) => PlayClip(Synth_("shield"), 0.95f, 1f);

        private void OnRunEnded(RunResult result)
        {
            AudioClip jingle = Synth_(result.NewBest ? "newbest" : "gameover");
            PlayClip(jingle, 0.9f, 1f);
            // Let the jingle finish before the menu tune creeps back in.
            float wait = jingle != null ? jingle.length + 0.3f : 0.5f;
            _wanted = Music.None;
            _resumeMusicAt = Time.unscaledTime + wait;
        }

        private void ApplyMute()
        {
            // Either switch silences the game, and neither overwrites the other: turning the
            // platform's volume back up restores exactly the state the player had chosen.
            bool silent = SaveSystem.Profile.Muted || ArsmiPlatform.WantsSilence;
            AudioListener.volume = silent ? 0f : 1f;
        }

    }
}
