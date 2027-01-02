using TMPro;
using UnityEngine;

namespace Revkora.UI
{
    /// <summary>Confetti for a win; a cup title adds the trophy beside the car.</summary>
    public sealed class Celebration : MonoBehaviour
    {
        [SerializeField] private ParticleSystem confetti;
        [SerializeField] private Renderer trophy;
        [SerializeField] private TextMeshPro plaque;

        public bool TrophyShown => trophy.gameObject.activeSelf;

        /// <summary>Tier is the category of the title just won, or -1 for a single race.</summary>
        public void Play(Vector3 car, int tier, string title)
        {
            plaque.text = title;
            transform.position = car;
            trophy.gameObject.SetActive(tier >= 0);
            if (tier >= 0) TrophyShelf.Tint(trophy, tier);
            confetti.Clear();
            confetti.Emit(tier >= 0 ? 140 : 60);
        }

        public void Stop()
        {
            confetti.Clear();
            trophy.gameObject.SetActive(false);
        }

        private void Update()
        {
            // Sways instead of spinning, so the plaque stays readable.
            if (trophy.gameObject.activeSelf) trophy.transform.localRotation = Quaternion.Euler(0, 12 + 28 * Mathf.Sin(Time.time * 0.8f), 0);
        }
    }
}
