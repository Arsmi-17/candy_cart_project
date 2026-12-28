using UnityEngine;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Slides a cloud sideways across the sky and wraps it round. Unscaled time, so
    /// the sky keeps breathing while the game is paused.
    /// </summary>
    public sealed class CloudDrift : MonoBehaviour
    {
        [SerializeField] private float speed = 1.4f;

        [Tooltip("X at which the cloud wraps back to the other side.")]
        [SerializeField] private float wrapAtX = 160f;

        private void Update()
        {
            Vector3 p = transform.localPosition;
            p.x += speed * Time.unscaledDeltaTime;
            if (p.x > wrapAtX) p.x = -wrapAtX;
            else if (p.x < -wrapAtX) p.x = wrapAtX;
            transform.localPosition = p;
        }
    }
}
