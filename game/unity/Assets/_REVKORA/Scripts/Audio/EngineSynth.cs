using System;

namespace Revkora.Audio
{
    /// <summary>
    /// Original procedural car sound: no recordings or samples. Presentation only; it reads engine state and never
    /// feeds the simulation. Setters run on the main thread and Render on the audio thread.
    /// </summary>
    public sealed class EngineSynth
    {
        private const double TwoPi = Math.PI * 2;
        private readonly double _rate;
        private volatile float _rpm = 900, _load, _spin, _volume = 1;
        private volatile float _beepHz;
        private volatile bool _beepPending, _shiftPending;

        private double _phase, _smoothRpm = 900, _smoothLoad, _smoothSpin, _smoothVolume, _lowpass, _noiseBand;
        private double _beepPhase, _beepLeft, _beepStep, _shiftLeft;
        private uint _noise = 0x2545F491;

        public EngineSynth(int sampleRate)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            _rate = sampleRate;
        }

        public void Set(float rpm, float load, bool wheelSpin, float volume)
        {
            _rpm = Math.Max(0, Math.Min(12000, rpm));
            _load = Math.Max(0, Math.Min(1, load));
            _spin = wheelSpin ? 1 : 0;
            _volume = Math.Max(0, Math.Min(1, volume));
        }

        public void Beep(float hz) { _beepHz = hz; _beepPending = true; }
        public void Shift() => _shiftPending = true;

        public void Render(float[] data, int channels)
        {
            if (_beepPending) { _beepPending = false; _beepLeft = 0.16; _beepPhase = 0; _beepStep = TwoPi * _beepHz / _rate; }
            if (_shiftPending) { _shiftPending = false; _shiftLeft = 0.09; }
            double ease = 1 - Math.Exp(-1 / (0.025 * _rate));
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                _smoothRpm += (_rpm - _smoothRpm) * ease;
                _smoothLoad += (_load - _smoothLoad) * ease;
                _smoothSpin += (_spin - _smoothSpin) * ease;
                _smoothVolume += (_volume - _smoothVolume) * ease;

                // Four-stroke four-cylinder: two firings per revolution, plus half orders for roughness.
                _phase += TwoPi * _smoothRpm / 60 / _rate;
                if (_phase > TwoPi * 2) _phase -= TwoPi * 2;
                double tone = 0.55 * Math.Sin(2 * _phase) + 0.3 * Math.Sin(4 * _phase + 0.6) + 0.17 * Math.Sin(6 * _phase + 1.1)
                    + 0.22 * Math.Sin(_phase) + 0.12 * Math.Sin(1.5 * _phase) + 0.1 * Math.Sin(8 * _phase);
                tone = Math.Tanh(tone * (1.1 + 1.6 * _smoothLoad));
                double cutoff = 500 + 3200 * _smoothLoad + 0.25 * _smoothRpm;
                _lowpass += (tone - _lowpass) * (1 - Math.Exp(-TwoPi * cutoff / _rate));
                double mix = _lowpass * (0.22 + 0.3 * _smoothLoad);

                _noise ^= _noise << 13; _noise ^= _noise >> 17; _noise ^= _noise << 5;
                double white = _noise / (double)uint.MaxValue * 2 - 1;
                _noiseBand += (white - _noiseBand) * 0.25;
                mix += (white - _noiseBand) * 0.11 * _smoothSpin;
                if (_shiftLeft > 0) { mix += _noiseBand * 0.9 * (_shiftLeft / 0.09); _shiftLeft -= 1 / _rate; }
                if (_beepLeft > 0)
                {
                    _beepPhase += _beepStep;
                    mix += Math.Sin(_beepPhase) * 0.3 * Math.Min(1, _beepLeft / 0.03);
                    _beepLeft -= 1 / _rate;
                }

                float sample = (float)(Math.Tanh(mix) * _smoothVolume);
                for (int c = 0; c < channels; c++) data[i + c] += sample;
            }
        }
    }
}
