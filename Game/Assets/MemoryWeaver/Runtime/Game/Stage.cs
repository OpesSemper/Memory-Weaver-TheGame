using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace MemoryWeaver.Game
{
    /// <summary>
    /// The one place of the demo, lit for evening or night, with its marks for actors. Runs after the camera has moved,
    /// so that the village is back in the same picture in which the camera leaves the granary.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class Stage : MonoBehaviour
    {
        [Serializable]
        public sealed class Look
        {
            public Vector3 sunAngles;
            public Color sun;
            public float sunIntensity;
            public Color ambientSky, ambientEquator, ambientGround;
            public Color fog;
            public float fogDensity;
            [Tooltip("The colour of far things, and of the thin layer on the ground. Alpha is how much.")]
            public Color mist, lowMist;
            public Color skyTop, skyMiddle, skyHorizon, cloud, cloudShade, cloudRim;
            public float clouds, glow, stars, moons;
            public float lanternIntensity, windowIntensity, beamIntensity, fillIntensity;
        }

        [SerializeField] Light sun;
        [SerializeField] Material sky;
        [SerializeField] Look evening = new();
        [SerializeField] Look night = new();
        [SerializeField] Light[] lanterns = Array.Empty<Light>();
        [SerializeField] Light[] windows = Array.Empty<Light>();
        [SerializeField] LineRenderer[] floorThreads = Array.Empty<LineRenderer>();
        [SerializeField] GameObject doorBlock;
        [SerializeField] Transform village;
        [SerializeField] Light moonBeam;
        [SerializeField] Light fill;

        [Header("Marks")]
        public Transform titleCamera;
        public Transform creatorPlayer;
        public Transform creatorCompanion;
        public Transform eveningPlayer;
        public Transform eveningCompanion;
        public Transform bench;
        public Transform nightPlayer;
        public Transform nightCompanion;
        public Transform nightVillager;
        public Transform insideDoor;
        public Transform fightPlayer;
        public Transform fightCompanion;
        public Transform fightEnemy;
        public Transform enemyHiding;
        public Transform doorVillager;
        public Transform roofGap;
        public Transform endPlayer;
        public Transform endCompanion;
        public Transform endVillager;

        static readonly Bounds Granary = new(new Vector3(0, 4, 0), new Vector3(11.5f, 12, 17.6f));

        Renderer[] _outside;
        bool _isOutsideHidden;
        Material _sky;
        float _threads, _lanternBase;

        public void Bind(Light sunLight, Material skyMaterial, Look eveningLook, Look nightLook, Light[] lanternLights, Light[] windowLights,
            LineRenderer[] threads, GameObject door, Light beam, Light arenaFill, Transform villageRoot)
        {
            sun = sunLight;
            sky = skyMaterial;
            evening = eveningLook;
            night = nightLook;
            lanterns = lanternLights;
            windows = windowLights;
            floorThreads = threads;
            doorBlock = door;
            moonBeam = beam;
            fill = arenaFill;
            village = villageRoot;
        }

        /// <summary>A closed door keeps the fight inside.</summary>
        public bool DoorClosed
        {
            set => doorBlock.SetActive(value);
        }

        public void SetNight(bool isNight)
        {
            var look = isNight ? night : evening;
            _sky ??= new Material(sky);
            sun.transform.rotation = Quaternion.Euler(look.sunAngles);
            sun.color = look.sun;
            sun.intensity = look.sunIntensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.ambientSky;
            RenderSettings.ambientEquatorColor = look.ambientEquator;
            RenderSettings.ambientGroundColor = look.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = look.fog;
            RenderSettings.fogDensity = look.fogDensity;
            Shader.SetGlobalVector("_MistColor", look.mist.linear);
            Shader.SetGlobalVector("_LowMistColor", look.lowMist.linear);
            RenderSettings.skybox = _sky;
            _sky.SetColor("_TopColor", look.skyTop);
            _sky.SetColor("_MiddleColor", look.skyMiddle);
            _sky.SetColor("_HorizonColor", look.skyHorizon);
            _sky.SetColor("_CloudColor", look.cloud);
            _sky.SetColor("_CloudShade", look.cloudShade);
            _sky.SetColor("_CloudRim", look.cloudRim);
            _sky.SetVector("_Toward", -sun.transform.forward);
            _sky.SetFloat("_CloudAmount", look.clouds);
            _sky.SetFloat("_Glow", look.glow);
            _sky.SetFloat("_Stars", look.stars);
            _sky.SetFloat("_Moons", look.moons);
            _lanternBase = look.lanternIntensity;
            foreach (var window in windows) window.intensity = look.windowIntensity;
            moonBeam.intensity = look.beamIntensity;
            fill.intensity = look.fillIntensity;
            moonBeam.enabled = fill.enabled = isNight;
        }

        public IEnumerator ShowThreads(bool show, float seconds)
        {
            float from = _threads;
            for (float t = 0; t < 1; t += Time.deltaTime / seconds)
            {
                _threads = Mathf.Lerp(from, show ? 1 : 0, Ease.InOut(t));
                yield return null;
            }
            _threads = show ? 1 : 0;
        }

        void OnDestroy() => Destroy(_sky);

        /// <summary>Behind the closed door nobody sees the village, so the fight does not pay for drawing it.</summary>
        void LateUpdate()
        {
            bool isHidden = doorBlock.activeSelf && Camera.main is { } eye && Granary.Contains(eye.transform.position);
            if (isHidden == _isOutsideHidden) return;
            _isOutsideHidden = isHidden;
            _outside ??= village.GetComponentsInChildren<Renderer>(true);
            foreach (var part in _outside) part.forceRenderingOff = isHidden;
        }

        void Update()
        {
            for (int i = 0; i < lanterns.Length; i++)
            {
                float flicker = 0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 3.1f, i * 7.7f);
                lanterns[i].intensity = _lanternBase * flicker;
                lanterns[i].enabled = _lanternBase > 0.01f;
            }
            foreach (var thread in floorThreads)
            {
                thread.enabled = _threads > 0.01f;
                thread.widthMultiplier = 0.09f * _threads * (0.8f + 0.2f * Mathf.Sin(Time.time * 1.7f + thread.transform.position.x));
            }
        }
    }
}
