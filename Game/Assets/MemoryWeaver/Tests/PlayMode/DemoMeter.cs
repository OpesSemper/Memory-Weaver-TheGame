using System.Collections.Generic;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    /// <summary>Writes the sound level and frame times of the real build to its log every ten seconds.</summary>
    public sealed class DemoMeter : MonoBehaviour
    {
        const float Interval = 10;

        readonly float[] _samples = new float[1024];
        readonly List<float> _frames = new();
        float _next = Interval, _peak;
        double _energy;
        int _reads, _silent;

        void Start()
        {
            // To see how fast the game could run.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-novsync") >= 0) QualitySettings.vSyncCount = 0;
        }

        void Update()
        {
            _frames.Add(Time.unscaledDeltaTime * 1000);
            double sum = 0;
            for (int channel = 0; channel < 2; channel++)
            {
                AudioListener.GetOutputData(_samples, channel);
                foreach (float sample in _samples)
                {
                    sum += sample * sample;
                    _peak = Mathf.Max(_peak, Mathf.Abs(sample));
                }
            }
            double mean = sum / (2 * _samples.Length);
            _energy += mean;
            _reads++;
            if (mean < 1e-8) _silent++;
            if (Time.unscaledTime < _next) return;

            _next = Time.unscaledTime + Interval;
            _frames.Sort();
            float average = 0;
            foreach (float frame in _frames) average += frame / _frames.Count;
            Debug.Log($"Meter {Time.unscaledTime:0} s: {1000 / average:0} fps, slowest 1% {_frames[_frames.Count * 99 / 100]:0.0} ms, worst {_frames[^1]:0.0} ms; "
                + $"sound {10 * System.Math.Log10(_energy / _reads + 1e-12):0.0} dBFS, peak {20 * Mathf.Log10(_peak + 1e-6f):0.0} dBFS, silent {100 * _silent / _reads}%; "
                + $"{Screen.width}x{Screen.height}, vsync {QualitySettings.vSyncCount}");
            _frames.Clear();
            _peak = 0;
            _energy = 0;
            _reads = _silent = 0;
        }
    }
}
