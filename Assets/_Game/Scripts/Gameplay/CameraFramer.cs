using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Keeps the four-lane road on screen whatever shape the window is.
    ///
    /// A fixed vertical field of view would crop the outside lanes on a tall phone,
    /// so on anything narrower than the reference aspect the vertical FOV is widened
    /// until the required half-width is back inside the frustum. Landscape keeps the
    /// authored FOV, portrait opens up - which is exactly how the two mockups differ.
    ///
    /// This is also where <see cref="WorldWidth"/> is solved, because the window shape
    /// is the only input either of them has and they must never disagree about it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [ExecuteAlways]
    public sealed class CameraFramer : MonoBehaviour
    {
        [SerializeField] private GameConfig config;

        private Camera _camera;
        private int _lastWidth;
        private int _lastHeight;
        private float _baseFov = -1f;
        private float _speedFov;   // smoothed extra degrees from pace and surge

        private void Awake() => _camera = GetComponent<Camera>();

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _lastWidth = 0;
            Apply();
        }

        private void Update()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight) Apply();
            ApplySpeedLens();
        }

        /// <summary>
        /// Widens the lens a little as the run speeds up, and kicks it wider for a zone surge.
        /// Speed you can only read off a number is speed you do not feel; a wider lens makes
        /// the road stream past faster at the edges.
        /// </summary>
        private void ApplySpeedLens()
        {
            if (_camera == null || config == null || _baseFov <= 0f) return;
            Core.GameManager game = Application.isPlaying ? Core.GameManager.Instance : null;
            float target = game == null ? 0f
                : config.SpeedFovBoost * game.SpeedFraction + config.SurgeFovBoost * game.Surge;
            _speedFov = Mathf.Lerp(_speedFov, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
            _camera.fieldOfView = _baseFov + _speedFov;
        }

        private void Apply()
        {
            if (_camera == null || config == null) return;

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;

            // Sprites are flat quads at different depths, so they must be sorted by
            // true distance from the camera rather than along a single axis.
            _camera.transparencySortMode = TransparencySortMode.Perspective;
            _camera.orthographic = false;

            float aspect = _camera.aspect;
            if (aspect <= 0f || float.IsNaN(aspect)) return;

            // The world is built wider on a wider window, so solve that first: the
            // framing below measures a road whose width has already changed.
            WorldWidth.Solve(config, aspect);

            float fov = config.ReferenceVerticalFov;

            // The kart is the anchor. Solving the vertical FOV so it lands at the same
            // fraction of the frame in every window shape is the only way both mockups
            // can hold: they are drawn in different perspectives, and a single authored
            // FOV put the kart off the bottom of a 16:9 window entirely.
            Vector3 toKart = -transform.position;
            float depth = Vector3.Dot(toKart, transform.forward);
            float drop = -Vector3.Dot(toKart, transform.up);
            if (depth > 0.01f && drop > 0.001f && config.KartScreenAnchor > 0.01f)
            {
                fov = 2f * Mathf.Atan(drop / (depth * config.KartScreenAnchor)) * Mathf.Rad2Deg;
            }

            if (aspect < config.ReferenceAspect)
            {
                // Distance from the camera to the plane the player reads the sign on.
                float distance = Mathf.Abs(config.ReadPlaneZ - transform.position.z);
                if (distance > 0.01f)
                {
                    // tan(hFov/2) = requiredHalfWidth / distance, and
                    // tan(hFov/2) = tan(vFov/2) * aspect, so solve for vFov.
                    float tanHalfHorizontal = config.RequiredHalfWidth * WorldWidth.Scale / distance;
                    float tanHalfVertical = tanHalfHorizontal / aspect;
                    float required = 2f * Mathf.Atan(tanHalfVertical) * Mathf.Rad2Deg;
                    fov = Mathf.Max(fov, required);
                }
            }

            _baseFov = Mathf.Clamp(fov, 1f, config.MaxVerticalFov);
            _camera.fieldOfView = _baseFov + _speedFov;
        }
    }
}
