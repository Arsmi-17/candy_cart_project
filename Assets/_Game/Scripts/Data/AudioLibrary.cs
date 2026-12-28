using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// Every sound the game can make, in one asset. The audio manager only ever
    /// talks to this, so dropping in real recordings later is a drag-and-drop job.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Audio Library", fileName = "AudioLibrary")]
    public sealed class AudioLibrary : ScriptableObject
    {
        [System.Serializable]
        public struct Cue
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
            [Tooltip("Random pitch window, multiplied onto the base pitch.")]
            public Vector2 pitchRange;

            public float RandomPitch()
            {
                if (pitchRange == Vector2.zero) return 1f;
                return Random.Range(pitchRange.x, pitchRange.y);
            }
        }

        [Header("Gates")]
        [SerializeField] private Cue gateCorrect;
        [SerializeField] private Cue gateWrong;
        [Header("Kart")]
        [SerializeField] private Cue laneChange;
        [SerializeField] private Cue coinPickup;
        [Header("Milestones")]
        [SerializeField] private Cue zoneFanfare;
        [SerializeField] private Cue streakMilestone;
        [Header("Interface")]
        [SerializeField] private Cue uiPress;
        [SerializeField] private Cue uiBack;
        [Header("Music")]
        [SerializeField] private AudioClip menuLoop;
        [SerializeField] private AudioClip runLoop;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;

        public Cue GateCorrect => gateCorrect;
        public Cue GateWrong => gateWrong;
        public Cue LaneChange => laneChange;
        public Cue CoinPickup => coinPickup;
        public Cue ZoneFanfare => zoneFanfare;
        public Cue StreakMilestone => streakMilestone;
        public Cue UiPress => uiPress;
        public Cue UiBack => uiBack;
        public AudioClip MenuLoop => menuLoop;
        public AudioClip RunLoop => runLoop;
        public float MusicVolume => musicVolume;
    }
}
