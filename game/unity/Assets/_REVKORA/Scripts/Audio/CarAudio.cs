using UnityEngine;

namespace Revkora.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class CarAudio : MonoBehaviour
    {
        private EngineSynth _synth;

        public EngineSynth Synth => _synth ??= new EngineSynth(AudioSettings.outputSampleRate);

        private void Awake()
        {
            _ = Synth;
            // A playing source is needed for Unity to call the filter.
            var source = GetComponent<AudioSource>();
            source.spatialBlend = 0;
            source.loop = true;
            source.Play();
        }

        private void OnAudioFilterRead(float[] data, int channels) => _synth?.Render(data, channels);
    }
}
