using UnityEngine;
using UnityEngine.UIElements;

namespace MemoryWeaver.Game
{
    /// <summary>Damage numbers that rise from the point of contact. Labels are reused, so a fight creates none.</summary>
    public sealed class DamageNumbers
    {
        const int PoolSize = 16;
        const float Life = 0.85f;

        static readonly string[] Styles = { "damage--glance", "damage--normal", "damage--critical", "damage--devastating" };

        struct Entry
        {
            public Label Label;
            public Vector3 At;
            public float Age, Drift;
        }

        readonly VisualElement _layer;
        readonly Entry[] _entries = new Entry[PoolSize];
        int _next;

        public DamageNumbers(VisualElement layer)
        {
            _layer = layer;
            for (int i = 0; i < PoolSize; i++)
            {
                var label = new Label { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                label.AddToClassList("damage");
                label.style.display = DisplayStyle.None;
                layer.Add(label);
                _entries[i] = new Entry { Label = label, Age = Life };
            }
        }

        public void Show(in HitInfo hit)
        {
            ref var entry = ref _entries[_next];
            // Neighbours lean to different sides so that quick hits stay readable.
            entry.Drift = (_next % 3 - 1) * 46f;
            _next = (_next + 1) % PoolSize;
            entry.At = hit.At + Vector3.up * 0.45f;
            entry.Age = 0;
            entry.Label.text = hit.Tier == HitTier.Devastating ? $"{hit.Dealt}!" : hit.Dealt.ToString();
            for (int i = 0; i < Styles.Length; i++) entry.Label.EnableInClassList(Styles[i], i == (int)hit.Tier);
            entry.Label.BringToFront();
        }

        public void Update(Camera camera, float seconds)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                ref var entry = ref _entries[i];
                if (entry.Age >= Life) continue;
                entry.Age += seconds;
                bool visible = entry.Age < Life && camera && camera.WorldToViewportPoint(entry.At).z > 0;
                entry.Label.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) continue;
                float t = entry.Age / Life;
                Vector2 point = RuntimePanelUtils.CameraTransformWorldToPanel(_layer.panel, entry.At, camera);
                float rise = Ease.OutCubic(t);
                entry.Label.style.left = point.x + entry.Drift * rise;
                entry.Label.style.top = point.y - 90f * rise;
                float pop = Mathf.Lerp(1.7f, 1f, Ease.OutCubic(Mathf.Clamp01(entry.Age / 0.14f)));
                entry.Label.style.scale = new Scale(new Vector2(pop, pop));
                entry.Label.style.opacity = 1 - Mathf.Clamp01((t - 0.6f) / 0.4f);
            }
        }
    }
}
