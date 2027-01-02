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
        private volatile float _firing = 1;
        private volatile float _boost, _shiftSeconds = 0.25f;

        private double _phase, _smoothRpm = 900, _smoothLoad, _smoothSpin, _smoothVolume, _lowpass, _noiseBand;
        private double _beepPhase, _beepLeft, _beepStep;
        private double _shiftTime = 10, _shiftLength, _popLevel, _popBand, _smoothBoost, _whistlePhase, _blowOff, _hiss;
        private uint _noise = 0x2545F491;

        public EngineSynth(int sampleRate)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            _rate = sampleRate;
        }

        public void Set(float rpm, float load, bool wheelSpin, float volume, float boost = 0)
        {
            _boost = Math.Max(0, Math.Min(1, boost));
            _rpm = Math.Max(0, Math.Min(12000, rpm));
            _load = Math.Max(0, Math.Min(1, load));
            _spin = wheelSpin ? 1 : 0;
            _volume = Math.Max(0, Math.Min(1, volume));
        }

        /// <summary>More cylinders fire more often, which raises and smooths the note.</summary>
        public void Cylinders(int count) => _firing = Math.Max(2, Math.Min(12, count)) / 4f;

        public void Beep(float hz) { _beepHz = hz; _beepPending = true; }
        /// <summary>Starts a gear change lasting as long as the simulated one.</summary>
        public void Shift(float seconds = 0.25f) { _shiftSeconds = Math.Max(0.05f, Math.Min(1, seconds)); _shiftPending = true; }
        /// <summary>Engine speed being played; it glides where the simulation jumps.</summary>
        public double HeardRpm => _smoothRpm;

        private double Ease(double seconds) => 1 - Math.Exp(-1 / (seconds * _rate));

        private static double Knock(double t, double white)
        {
            if (t < 0 || t > 0.15) return 0;
            return 0.6 * Math.Sin(TwoPi * 105 * t) * Math.Exp(-34 * t) + 0.3 * Math.Sin(TwoPi * 265 * t) * Math.Exp(-55 * t)
                + 0.35 * white * Math.Exp(-260 * t);
        }

        public void Render(float[] data, int channels)
        {
            if (_beepPending) { _beepPending = false; _beepLeft = 0.16; _beepPhase = 0; _beepStep = TwoPi * _beepHz / _rate; }
            if (_shiftPending)
            {
                _shiftPending = false;
                _shiftTime = 0;
                _shiftLength = _shiftSeconds;
                _blowOff = _smoothBoost;
            }
            double dt = 1 / _rate;
            double ease = Ease(0.025), coast = Ease(0.34 * _shiftLength + 0.005), cut = Ease(0.012), grab = Ease(0.05), spool = Ease(0.3);
            for (int i = 0; i + channels <= data.Length; i += channels)
            {
                // Clutch out: the engine coasts down to the next gear unloaded. Clutch in: torque returns and the
                // driveline rocks for a moment.
                bool open = _shiftTime < _shiftLength;
                double since = _shiftTime - _shiftLength;
                bool settling = !open && since < 0.45;
                _smoothRpm += (_rpm - _smoothRpm) * (open ? coast : ease);
                _smoothLoad += ((open ? 0 : _load) - _smoothLoad) * (open ? cut : settling ? grab : ease);
                _smoothBoost += (_boost * _load * Math.Min(1, _smoothRpm / 4500) - _smoothBoost) * (open ? cut : spool);
                double pitch = settling ? 1 - 0.03 * Math.Exp(-9 * since) * Math.Cos(TwoPi * 8 * since) : 1;
                _smoothSpin += (_spin - _smoothSpin) * ease;
                _smoothVolume += (_volume - _smoothVolume) * ease;

                // Four-stroke: cylinders / 2 firings per revolution, plus half orders for roughness.
                _phase += TwoPi * _smoothRpm * pitch / 60 / _rate;
                if (_phase > TwoPi * 4) _phase -= TwoPi * 4;
                double p = _phase * _firing;
                double tone = 0.55 * Math.Sin(2 * p) + 0.3 * Math.Sin(4 * p + 0.6) + 0.17 * Math.Sin(6 * p + 1.1)
                    + 0.22 * Math.Sin(p) + 0.12 * Math.Sin(1.5 * p) + 0.1 * Math.Sin(8 * p);
                tone = Math.Tanh(tone * (1.1 + 1.6 * _smoothLoad));
                double cutoff = 500 + 3200 * _smoothLoad + 0.25 * _smoothRpm;
                _lowpass += (tone - _lowpass) * (1 - Math.Exp(-TwoPi * cutoff / _rate));
                double mix = _lowpass * (0.22 + 0.3 * _smoothLoad);

                _noise ^= _noise << 13; _noise ^= _noise >> 17; _noise ^= _noise << 5;
                double white = _noise / (double)uint.MaxValue * 2 - 1;
                _noiseBand += (white - _noiseBand) * 0.25;
                mix += (white - _noiseBand) * 0.11 * _smoothSpin;
                if (_shiftTime < 1)
                {
                    // Lever leaves one gear softly and lands in the next with a heavier knock.
                    mix += Knock(_shiftTime - 0.02, white) * 0.35 + Knock(since + 0.03, white) * 0.8;
                    // Unburnt fuel crackles in the exhaust while the throttle is shut at high revs.
                    if (_shiftTime > 0.04 && since < 0.08 && _smoothRpm > 3200 && (_noise & 0xFFFF) < 65536 * 26 * dt)
                        _popLevel = 0.5 + 0.5 * Math.Abs(white);
                    _shiftTime += dt;
                }
                if (_popLevel > 1e-3)
                {
                    _popBand += (white - _popBand) * 0.12;
                    mix += _popBand * _popLevel * 1.5;
                    _popLevel *= 1 - 75 * dt;
                }
                if (_smoothBoost > 1e-3)
                {
                    _whistlePhase += TwoPi * (2200 + 0.75 * _smoothRpm) / _rate;
                    if (_whistlePhase > TwoPi) _whistlePhase -= TwoPi;
                    mix += Math.Sin(_whistlePhase) * 0.028 * _smoothBoost;
                }
                if (_blowOff > 1e-3)
                {
                    _hiss += (white - _hiss) * 0.45;
                    mix += (_hiss - _noiseBand) * 0.5 * _blowOff * Math.Min(1, _shiftTime / 0.02);
                    _blowOff *= 1 - 11 * dt;
                }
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
