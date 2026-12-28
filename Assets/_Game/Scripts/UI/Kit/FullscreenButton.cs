using UnityEngine;
using UnityEngine.UI;
using CandyKart.Systems;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// The fullscreen button. All the work is <see cref="ArsmiPlatform.ToggleFullscreen"/>: on
    /// the Arsmi Games platform it asks the platform (the SDK's RequestFullscreen), anywhere else
    /// it toggles the window.
    ///
    /// On the platform the SDK can only ask to go fullscreen, so once the platform reports it is
    /// fullscreen the button fades out rather than sitting there doing nothing; Esc or the
    /// platform's own control brings the game back. It hides with a CanvasGroup, not by
    /// deactivating, so it keeps hearing when to come back.
    /// </summary>
    [RequireComponent(typeof(Button))]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class FullscreenButton : MonoBehaviour
    {
        private Button _button;
        private CanvasGroup _group;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _group = GetComponent<CanvasGroup>();
            _button.onClick.AddListener(ArsmiPlatform.ToggleFullscreen);
        }

        private void OnEnable()
        {
            ArsmiPlatform.FullscreenChanged += OnFullscreenChanged;
            ArsmiPlatform.PlatformChanged += OnPlatformChanged;
            Refresh();
        }

        private void OnDisable()
        {
            ArsmiPlatform.FullscreenChanged -= OnFullscreenChanged;
            ArsmiPlatform.PlatformChanged -= OnPlatformChanged;
        }

        private void OnFullscreenChanged(bool fullscreen) => Refresh();
        private void OnPlatformChanged(bool onPlatform) => Refresh();

        private void Refresh()
        {
            bool show = ArsmiPlatform.CanToggleFullscreen;
            _group.alpha = show ? 1f : 0f;
            _group.interactable = show;
            _group.blocksRaycasts = show;
        }
    }
}
