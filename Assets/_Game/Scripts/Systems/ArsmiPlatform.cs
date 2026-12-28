using System;
using System.Collections;
using UnityEngine;
using CandyKart.UI;

namespace CandyKart.Systems
{
    /// <summary>
    /// The one place Candy Karts talks to the Arsmi Games platform.
    ///
    /// It lives in the boot scene beside <see cref="GameHubBridge"/> and survives scene
    /// loads, which matters more than it looks: the bridge reports what the game wired up
    /// one frame into the session, so a handler attached by a screen in the game scene can
    /// be counted as missing. Subscribing here, from an object alive before the game scene
    /// exists, is what makes that report tell the truth.
    ///
    /// Gameplay and UI never touch GameHubBridge directly - they read the statics below.
    /// Off the platform (the editor, or the game opened on its own) every one of them still
    /// has a sensible answer, so no caller has to know whether a platform is there at all.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class ArsmiPlatform : MonoBehaviour
    {
        public static ArsmiPlatform Instance { get; private set; }

        [Header("Bridge")]
        [Tooltip("The GameHubBridge this talks through. Left empty, it is found on this object.")]
        [SerializeField] private GameHubBridge bridge;

        [Header("Off-platform testing")]
        [Tooltip("Pretend a platform answered, so platform-only UI can be seen and rewarded " +
                 "ads exercised without uploading a build. Honoured in the editor only; a " +
                 "player has to be launched with -candySimulatePlatform instead. Either way " +
                 "it gives way the moment a real platform answers.")]
        [SerializeField] private bool simulatePlatform;

        [Tooltip("What a simulated rewarded ad reports. Switch off to rehearse the player " +
                 "closing the ad early.")]
        [SerializeField] private bool simulatedAdRewards = true;

        [Tooltip("Seconds a simulated ad takes, so the pause and resume around it are real.")]
        [SerializeField, Range(0.1f, 10f)] private float simulatedAdSeconds = 1.2f;

        // --- what the rest of the game reads ---------------------------------

        /// <summary>True once a platform has answered and said it is there.</summary>
        public static bool IsOnPlatform { get; private set; }

        /// <summary>
        /// Whether the question has been answered at all. False for the first frames of a
        /// real session, so "not on the platform" and "nobody has said yet" stay separable.
        /// </summary>
        public static bool PlatformKnown { get; private set; }

        /// <summary>Raised when the answer arrives, and again if it ever changes.</summary>
        public static event Action<bool> PlatformChanged;

        /// <summary>
        /// The platform's own volume button, held apart from the player's Sound toggle.
        /// Either one silences the game; neither overwrites the other.
        /// </summary>
        public static bool PlatformMuted { get; private set; }

        /// <summary>
        /// True when something outside the game wants it quiet: the platform's volume button,
        /// or an ad on screen. The platform mutes the frame around an ad but says plainly
        /// that the game should mute itself as well, so both reasons land here.
        /// </summary>
        public static bool WantsSilence => PlatformMuted || AdShowing;

        /// <summary>Raised whenever <see cref="WantsSilence"/> may have changed.</summary>
        public static event Action PlatformMuteChanged;

        /// <summary>True while a rewarded ad is on screen. The game should be paused.</summary>
        public static bool AdShowing { get; private set; }

        public static event Action AdStarted;

        /// <summary>True when the ad was watched to the end and the reward is owed.</summary>
        public static event Action<bool> AdFinished;

        /// <summary>
        /// Whether asking for a rewarded ad right now could do anything. UI that offers one
        /// should hide itself when this is false rather than showing a button that does
        /// nothing.
        /// </summary>
        public static bool CanShowRewardedAd => IsOnPlatform && !AdShowing;

        /// <summary>
        /// Whether the game is shown fullscreen. On the platform this is the platform's word
        /// (it owns the frame); anywhere else it is the window's own state.
        /// </summary>
        public static bool IsFullscreen =>
            Instance != null && Instance.bridge != null && IsOnPlatform && !Instance._simulating
                ? Instance.bridge.IsFullscreen
                : Screen.fullScreen;

        /// <summary>
        /// Whether a fullscreen button has anything to do right now. On the platform the SDK
        /// can only ask to go fullscreen (leaving is the platform's own control, or Esc), so the
        /// button is offered only while the game is windowed. Off the platform it toggles.
        /// </summary>
        public static bool CanToggleFullscreen => !(IsOnPlatform && IsFullscreen);

        /// <summary>Raised when fullscreen is entered or left, from either side.</summary>
        public static event Action<bool> FullscreenChanged;

        private bool _simulating;
        private Coroutine _simulatedAd;
        private bool _lastFullscreen;

        // --- lifetime ---------------------------------------------------------

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (bridge == null) bridge = GetComponent<GameHubBridge>();
            if (bridge == null) bridge = GameHubBridge.Instance;

            if (bridge == null)
            {
                Debug.LogWarning($"{nameof(ArsmiPlatform)} found no {nameof(GameHubBridge)}. " +
                                 "The game runs standalone: no volume button, no resize " +
                                 "callback and no ads.", this);
                return;
            }

            // Subscribed here rather than in Start, and from the boot scene rather than from
            // a screen, so all three are attached before the bridge reports the wiring.
            bridge.OnMuteChanged += HandleMuteChanged;
            bridge.OnFullscreenChanged += HandleFullscreenChanged;
            bridge.OnAdStarted += HandleAdStarted;
            bridge.OnAdFinished += HandleAdFinished;
            bridge.OnConnection += HandleConnection;
        }

        private void OnDestroy()
        {
            if (bridge != null)
            {
                bridge.OnMuteChanged -= HandleMuteChanged;
                bridge.OnFullscreenChanged -= HandleFullscreenChanged;
                bridge.OnAdStarted -= HandleAdStarted;
                bridge.OnAdFinished -= HandleAdFinished;
                bridge.OnConnection -= HandleConnection;
            }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (IsOnPlatform || !WantsSimulation()) return;

            _simulating = true;
            Debug.Log($"[{nameof(ArsmiPlatform)}] Simulating a platform. Rewarded ads are fake.");
            SetOnPlatform(true);
        }

        /// <summary>
        /// Whether to pretend. The inspector toggle counts in the editor only, and a player
        /// has to be told on the command line - which a browser has no way of doing. A
        /// published WebGL build therefore cannot fake a platform however the scene was
        /// saved, so a simulated ad can never stand in for one the platform would have paid
        /// for.
        /// </summary>
        private bool WantsSimulation()
        {
            if (simulatePlatform && Application.isEditor) return true;

            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], "-candySimulatePlatform",
                                  StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // --- the two requirements --------------------------------------------

        private void HandleMuteChanged(bool muted, bool fromPlatform)
        {
            // Our own SetMuted echoes back through here with fromPlatform false. Acting on
            // that echo would latch the override on, and the player's Sound button would
            // then never bring the music back.
            if (!fromPlatform) return;
            if (PlatformMuted == muted) return;

            PlatformMuted = muted;
            PlatformMuteChanged?.Invoke();
        }

        private void HandleFullscreenChanged(bool fullscreen)
        {
            _lastFullscreen = fullscreen;
            FullscreenChanged?.Invoke(fullscreen);
            // The switcher already watches the screen every frame, so the layout would catch
            // up on its own. Asking for it now means the new frame is composed on the frame
            // the platform resized us, not the one after.
            if (ResponsiveSwitcher.Instance != null) ResponsiveSwitcher.Instance.ForceRefresh();
        }

        /// <summary>
        /// The game's fullscreen button. Inside the platform the build runs in an iframe that
        /// only the platform can size, so this asks it to (SDK RequestFullscreen) and the answer
        /// comes back through OnFullscreenChanged; calling Screen.fullScreen there would fight
        /// the chrome around the frame. Off the platform it toggles the window directly.
        /// </summary>
        public static void ToggleFullscreen()
        {
            if (Instance != null && Instance.bridge != null && IsOnPlatform && !Instance._simulating)
            {
                if (!Instance.bridge.IsFullscreen) Instance.bridge.RequestFullscreen();
                return;
            }
            Screen.fullScreen = !Screen.fullScreen;
        }

        private void Update()
        {
            // Off the platform nothing calls back when the window changes (Esc, F11, the OS),
            // so watch it. On the platform OnFullscreenChanged covers it.
            bool now = IsFullscreen;
            if (now == _lastFullscreen) return;
            _lastFullscreen = now;
            FullscreenChanged?.Invoke(now);
        }

        /// <summary>
        /// Tells the platform the player turned the sound off from inside the game, so its
        /// own volume button shows the same state. Safe to call off the platform.
        /// </summary>
        public static void PushMuteToPlatform(bool muted)
        {
            GameHubBridge hub = GameHubBridge.Instance;
            if (hub != null) hub.SetMuted(muted);
        }

        // --- rewarded ads -----------------------------------------------------

        /// <summary>
        /// Asks for a rewarded ad. Returns false when there is nothing to ask - off the
        /// platform, or one is already showing - so the caller can leave the game running.
        /// A true answer only means the ad was requested; wait for <see cref="AdFinished"/>
        /// before paying out, and pay out only when it reports true.
        /// </summary>
        public static bool TryShowRewardedAd(string placement = "game")
        {
            if (Instance == null || !CanShowRewardedAd) return false;
            return Instance.RequestAd(placement);
        }

        private bool RequestAd(string placement)
        {
            if (_simulating)
            {
                if (_simulatedAd != null) return false;
                _simulatedAd = StartCoroutine(SimulateAd());
                return true;
            }

            if (bridge == null) return false;
            bridge.ShowRewardedAd(placement);
            return true;
        }

        private IEnumerator SimulateAd()
        {
            HandleAdStarted();
            yield return new WaitForSecondsRealtime(simulatedAdSeconds);
            _simulatedAd = null;
            HandleAdFinished(simulatedAdRewards);
        }

        private void HandleAdStarted()
        {
            AdShowing = true;
            PlatformMuteChanged?.Invoke();
            AdStarted?.Invoke();
        }

        private void HandleAdFinished(bool rewarded)
        {
            AdShowing = false;
            PlatformMuteChanged?.Invoke();
            AdFinished?.Invoke(rewarded);
        }

        // --- connection -------------------------------------------------------

        private void HandleConnection(GameHubBridge.GameHubConnection connection)
        {
            // A real platform always wins, and ends any pretence. A "no platform" answer
            // does not: standalone and in the editor the bridge always answers no, which is
            // exactly the case the pretence exists to cover.
            if (connection.Connected) _simulating = false;
            SetOnPlatform(connection.Connected || _simulating);
        }

        private static void SetOnPlatform(bool on)
        {
            bool changed = on != IsOnPlatform || !PlatformKnown;
            IsOnPlatform = on;
            PlatformKnown = true;
            if (changed) PlatformChanged?.Invoke(on);
        }

        /// <summary>
        /// Clears the statics above between play sessions. Without this a project with
        /// domain reloading switched off would carry dead handlers - and a stale "we are on
        /// the platform" - into the next run.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            IsOnPlatform = false;
            PlatformKnown = false;
            PlatformMuted = false;
            AdShowing = false;
            PlatformChanged = null;
            PlatformMuteChanged = null;
            AdStarted = null;
            AdFinished = null;
            FullscreenChanged = null;
        }
    }
}
