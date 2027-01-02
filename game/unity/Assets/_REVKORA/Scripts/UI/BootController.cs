using System.Collections;
using Revkora.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Revkora.UI
{
    public sealed class BootController : MonoBehaviour
    {
        [SerializeField] private Sprite logo;
        [SerializeField] private float seconds = 1.5f;

        private IEnumerator Start()
        {
            var ui = UiFactory.Canvas("BootUI");
            UiFactory.Panel(ui, "Background", new Rect(-0.5f, -0.5f, 2, 2), Brand.Carbon);
            var image = UiFactory.Panel(ui, "Logo", new Rect(0.25f, 0.35f, 0.5f, 0.3f), Color.white);
            image.sprite = logo;
            image.preserveAspect = true;
            yield return new WaitForSecondsRealtime(seconds);
            SceneManager.LoadScene(SceneNames.Garage);
        }
    }
}
