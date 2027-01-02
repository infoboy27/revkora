using System.Collections.Generic;
using Revkora.Persistence;
using UnityEngine;

namespace Revkora.UI
{
    /// <summary>Wall shelf with the newest cups of the car on the turntable; hidden until it wins one.</summary>
    public sealed class TrophyShelf : MonoBehaviour
    {
        /// <summary>From Beginner to Pro.</summary>
        private static readonly Color[] Metals =
        {
            new Color(0.72f, 0.42f, 0.2f), new Color(0.78f, 0.8f, 0.84f), new Color(1, 0.72f, 0.2f),
            new Color(0.3f, 0.75f, 0.55f), new Color(0.3f, 0.55f, 0.95f), new Color(0.95f, 0.35f, 0.15f)
        };

        /// <summary>A little light of its own keeps the metal readable at night, where there is not much to reflect.</summary>
        public static void Tint(Renderer trophy, int tier)
        {
            var metal = Metals[Mathf.Clamp(tier, 0, Metals.Length - 1)];
            // ProjectSetup keeps the metal in the first slot.
            trophy.material.SetColor("_BaseColor", metal);
            trophy.material.SetColor("_EmissionColor", metal.linear * 0.3f);
        }

        [SerializeField] private Renderer[] trophies;

        public void Show(List<TrophySave> won)
        {
            gameObject.SetActive(won.Count > 0);
            for (int i = 0; i < trophies.Length; i++)
            {
                int k = won.Count - 1 - i;
                trophies[i].gameObject.SetActive(k >= 0);
                if (k >= 0) Tint(trophies[i], won[k].tier);
            }
        }
    }
}
