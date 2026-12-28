using UnityEngine;

namespace CandyKart.Systems
{
    /// <summary>
    /// One place gameplay reports what happened, for tuning: where runs end, which twist
    /// caught the player, how often a revive is taken. Callers pass a ready JSON object and
    /// never learn where it goes.
    ///
    /// Where it goes is decided here. In the editor and development builds every event is
    /// logged. On Arsmi Games it can be forwarded through the bridge's <c>Emit</c>, but that
    /// call is a raw page event, not a documented analytics feed, so it stays off until the
    /// platform side is ready to receive it (<see cref="ForwardToPlatform"/>). Nothing here
    /// may carry personal data: ids, names and e-mails never go into an event.
    /// </summary>
    public static class Analytics
    {
        /// <summary>Forward events to the platform through GameHubBridge.Emit. Off until agreed.</summary>
        public static bool ForwardToPlatform = false;

        /// <summary>Prefix on forwarded event names, so the page can tell them from SDK traffic.</summary>
        public const string PlatformPrefix = "candykart.";

        public static void Track(string eventName, string json = "{}")
        {
            if (string.IsNullOrEmpty(eventName)) return;
            if (string.IsNullOrEmpty(json)) json = "{}";

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[analytics] {eventName} {json}");
#endif
            if (!ForwardToPlatform || !ArsmiPlatform.IsOnPlatform) return;
            GameHubBridge hub = GameHubBridge.Instance;
            if (hub != null) hub.Emit(PlatformPrefix + eventName, json);
        }
    }
}
