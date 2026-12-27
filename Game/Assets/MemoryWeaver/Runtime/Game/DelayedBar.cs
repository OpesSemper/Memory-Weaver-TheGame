using UnityEngine;

namespace MemoryWeaver.Game
{
    /// <summary>The pale part behind a bar. It waits after a loss, then drains to the real value.</summary>
    public sealed class DelayedBar
    {
        public const float Delay = 0.45f;
        const float SharePerSecond = 0.55f;

        float _last = 1, _wait;

        public float Trail { get; private set; } = 1;

        public float Step(float value, float seconds)
        {
            if (value < _last) _wait = Delay;
            _last = value;
            _wait -= seconds;
            if (value >= Trail) Trail = value;
            else if (_wait <= 0) Trail = Mathf.MoveTowards(Trail, value, SharePerSecond * seconds);
            return Trail;
        }
    }
}
