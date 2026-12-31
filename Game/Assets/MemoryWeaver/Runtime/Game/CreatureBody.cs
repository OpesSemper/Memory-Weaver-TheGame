using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MemoryWeaver.Game
{
    public enum CreatureClip { Idle, Walk, Run, Pounce, Bite, Hurt }

    /// <summary>
    /// A creature that moves by its clips. The rules advance the clips on fixed ticks, so a blow lands in the same
    /// moment as on screen, and the picture is smooth between the ticks.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CreatureBody : MonoBehaviour
    {
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int ClipCount = System.Enum.GetValues(typeof(CreatureClip)).Length;

        [Tooltip("In the order of CreatureClip. Empty for a stand-in, which only slides.")]
        [SerializeField] AnimationClip[] clips = System.Array.Empty<AnimationClip>();
        [SerializeField] Renderer[] parts = System.Array.Empty<Renderer>();
        [SerializeField] Transform mouth;

        readonly float[] _time = new float[ClipCount], _timeFrom = new float[ClipCount];
        readonly float[] _weight = new float[ClipCount], _weightFrom = new float[ClipCount];
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        MaterialPropertyBlock _block;
        float _fade, _flash;

        public bool HasClips => clips.Length == ClipCount;
        public CreatureClip Clip { get; private set; } = CreatureClip.Idle;
        /// <summary>Seconds into the current clip.</summary>
        public float ClipTime => _time[(int)Clip];
        public Transform Mouth => mouth;

        public void Bind(AnimationClip[] inOrder, Renderer[] renderers, Transform mouthBone)
        {
            clips = inOrder;
            parts = renderers;
            mouth = mouthBone;
        }

        /// <summary>Goes over to a clip. One that is still partly seen goes on from where it is if it is a loop.</summary>
        public void Play(CreatureClip clip, float fadeSeconds)
        {
            int next = (int)clip;
            bool isLoop = clip <= CreatureClip.Run;
            if (!isLoop || Clip != clip && _weight[next] <= 0) _time[next] = _timeFrom[next] = 0;
            Clip = clip;
            _fade = fadeSeconds;
        }

        /// <summary>Advances one fixed tick.</summary>
        /// <param name="rate">Speed of the current clip. 0 holds its pose.</param>
        public void Step(float rate)
        {
            Hold();
            int now = (int)Clip;
            float dt = Time.fixedDeltaTime, before = _weight[now];
            float after = _fade > 0 ? Mathf.MoveTowards(before, 1, dt / _fade) : 1;
            for (int i = 0; i < ClipCount; i++)
            {
                if (i == now) _weight[i] = after;
                else _weight[i] = after >= 1 ? 0 : _weight[i] * (1 - after) / (1 - before);
                if (_weight[i] > 0) _time[i] += dt * (i == now ? rate : 1);
            }
        }

        /// <summary>Holds still for a tick, for hit-stop and frozen time.</summary>
        public void Hold()
        {
            _time.CopyTo(_timeFrom, 0);
            _weight.CopyTo(_weightFrom, 0);
        }

        public void Flash(float strength) => SetFlash(Mathf.Max(_flash, strength));

        void Awake()
        {
            _weight[0] = _weightFrom[0] = 1;
            if (!HasClips) return;
            _graph = PlayableGraph.Create(name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _mixer = AnimationMixerPlayable.Create(_graph, ClipCount);
            for (int i = 0; i < ClipCount; i++) _graph.Connect(AnimationClipPlayable.Create(_graph, clips[i]), 0, _mixer, i);
            AnimationPlayableOutput.Create(_graph, "Body", GetComponent<Animator>()).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        void Update()
        {
            if (_flash > 0) SetFlash(Mathf.MoveTowards(_flash, 0, Time.deltaTime * 4.5f));
            if (HasClips) Draw(Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime));
        }

        void Draw(float t)
        {
            float carried = 0;
            for (int i = 0; i < ClipCount; i++)
            {
                float weight = Mathf.Lerp(_weightFrom[i], _weight[i], t), time = Mathf.Lerp(_timeFrom[i], _time[i], t);
                _mixer.SetInputWeight(i, weight);
                _mixer.GetInput(i).SetTime(time);
                if (i == (int)CreatureClip.Pounce) carried = weight * CreatureMoves.ClipTravel(time);
            }
            _graph.Evaluate();
            // The clip carries the body forward, and the Mover does that already.
            transform.localPosition = Vector3.back * carried;
        }

        void SetFlash(float value)
        {
            _flash = value;
            _block ??= new MaterialPropertyBlock();
            foreach (var part in parts)
            {
                part.GetPropertyBlock(_block);
                _block.SetFloat(FlashId, value);
                part.SetPropertyBlock(_block);
            }
        }
    }
}
