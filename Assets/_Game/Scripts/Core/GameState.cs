namespace CandyKart.Core
{
    /// <summary>
    /// The run's lifecycle. Nothing in the game branches on more than one of these
    /// at a time, which is what keeps the HUD, the spawner and the kart in step.
    /// </summary>
    public enum GameState
    {
        /// <summary>Services are coming up; nothing is on screen yet.</summary>
        Booting,

        /// <summary>Main menu is up and the road idles past behind it.</summary>
        Menu,

        /// <summary>A sub-screen (shop, modes, missions, leaderboard) is up over the menu.</summary>
        Browsing,

        /// <summary>The run is live.</summary>
        Playing,

        /// <summary>Run is frozen by the player or by losing focus.</summary>
        Paused,

        /// <summary>
        /// Coming back from the pause screen. The world is held still and steering is
        /// ignored while the 3-2-1 counts down, so the player is never dropped straight
        /// back into a gate they cannot react to.
        /// </summary>
        Resuming,

        /// <summary>Wrong gate hit; the crash animation is playing.</summary>
        Crashing,

        /// <summary>
        /// The stun has played and the run is offering a second chance (coins or a rewarded
        /// ad) on a short timer. The road stands still. Declining or letting the timer run
        /// out finishes the run; accepting counts back in through <see cref="Resuming"/>.
        /// </summary>
        ReviveOffer,

        /// <summary>Crash finished; the score card is up.</summary>
        GameOver
    }

    public static class GameStateExtensions
    {
        /// <summary>True while the road should be rolling at run speed.</summary>
        public static bool IsRunActive(this GameState state) =>
            state == GameState.Playing || state == GameState.Crashing;

        /// <summary>True while the player is allowed to steer.</summary>
        public static bool AcceptsSteering(this GameState state) =>
            state == GameState.Playing;

        /// <summary>
        /// True for every state that belongs to a live run, including the ones where the
        /// road is standing still. The HUD and the run music key off this rather than
        /// listing states, so a new one cannot silently drop either.
        /// </summary>
        public static bool IsDuringRun(this GameState state) =>
            state == GameState.Playing || state == GameState.Crashing ||
            state == GameState.Paused || state == GameState.Resuming ||
            state == GameState.ReviveOffer;

        /// <summary>True while the menu's idle road should be rolling.</summary>
        public static bool IsMenuish(this GameState state) =>
            state == GameState.Menu || state == GameState.Browsing;
    }
}
