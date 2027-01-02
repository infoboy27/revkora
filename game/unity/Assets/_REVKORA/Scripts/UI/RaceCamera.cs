using UnityEngine;

namespace Revkora.UI
{
    /// <summary>
    /// Chase view, with one path to the front of the car: the strip opens on the front and glides back, and a win glides
    /// forward again. Presentation only; the race can start at any moment and never waits for the camera.
    /// </summary>
    public sealed class RaceCamera
    {
        private const float IntroHold = 0.9f, IntroSeconds = 2.6f, SkipSeconds = 0.35f, CelebrationSeconds = 1.8f;
        private static readonly Vector3 Front = new Vector3(2.3f, 0.95f, 5.9f), ChaseTarget = new Vector3(-1.7f, 0.45f, 4), FrontTarget = new Vector3(-1.5f, 0.75f, 0);

        private readonly Transform _camera;
        private readonly Vector3 _chase;
        private float _front, _hold, _orbit;
        private bool _skip, _celebrating;

        public RaceCamera(Camera camera, Vector3 chase)
        {
            _camera = camera.transform;
            _chase = chase;
        }

        public bool InIntro => !_celebrating && _front > 0;

        public void PlayIntro()
        {
            _front = 1;
            _hold = IntroHold;
            _skip = false;
        }

        /// <summary>Drops to the chase view at once, for the countdown.</summary>
        public void Skip() => _skip = true;

        public void Celebrate()
        {
            _celebrating = true;
            _orbit = 0;
        }

        public void Chase()
        {
            _celebrating = _skip = false;
            _front = _hold = 0;
        }

        public void Present(Vector3 car, float deltaTime)
        {
            if (_celebrating)
            {
                _front = Mathf.MoveTowards(_front, 1, deltaTime / CelebrationSeconds);
                if (_front >= 1) _orbit += deltaTime;
            }
            else if (_hold > 0 && !_skip) _hold -= deltaTime;
            else _front = Mathf.MoveTowards(_front, 0, deltaTime / (_skip ? SkipSeconds : IntroSeconds));

            float t = Mathf.SmoothStep(0, 1, _front);
            var at = Vector3.Lerp(_chase, Front, t);
            // Swing wide of the door; the barrier is about 3.2 m from the middle of the car.
            at.x += 0.3f * Mathf.Sin(t * Mathf.PI);
            at.x -= 0.9f * Mathf.Sin(_orbit * 0.25f);
            _camera.position = car + at;
            _camera.LookAt(car + Vector3.Lerp(ChaseTarget, FrontTarget, t));
        }
    }
}
