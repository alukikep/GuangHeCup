using System;
using UnityEngine;

namespace Ashfall
{
    [Serializable]
    public class SpriteClip
    {
        public string name;
        public Sprite[] frames;
        public float fps = 10f;
        public bool loop = true;
    }

    /// <summary>
    /// Tiny sprite-sheet-free animator. Keeps the whole prototype asset-light and
    /// deterministic (no AnimatorController assets required).
    /// </summary>
    public class SpriteAnimator : MonoBehaviour
    {
        public SpriteClip[] clips;
        public string defaultClip = "idle";
        public bool playOnEnable = true;
        public SpriteRenderer target;
        [Tooltip("Scales playback speed; used by slowed enemies during the player's attack stance.")]
        public float speedMultiplier = 1f;

        private SpriteClip current;
        private int frameIndex;
        private float timer;
        private bool finished;
        private float secondsPerFrame = 0.1f;

        public Action<string> ClipFinished;
        public string CurrentClip => current != null ? current.name : string.Empty;
        public bool IsFinished => finished;
        public bool HasClip(string clipName)
        {
            if (clips == null) return false;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && clips[i].name == clipName) return true;
            return false;
        }

        private void Awake()
        {
            if (target == null) target = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            if (playOnEnable) Play(defaultClip, true);
        }

        private void Update()
        {
            if (current == null || current.frames == null || current.frames.Length == 0) return;
            if (finished) return;

            timer += Time.deltaTime * speedMultiplier;
            while (timer >= secondsPerFrame)
            {
                timer -= secondsPerFrame;
                frameIndex++;
                if (frameIndex >= current.frames.Length)
                {
                    if (current.loop)
                    {
                        frameIndex = 0;
                    }
                    else
                    {
                        frameIndex = current.frames.Length - 1;
                        finished = true;
                        ClipFinished?.Invoke(current.name);
                        break;
                    }
                }
            }
            ApplyFrame();
        }

        public void Play(string clipName, bool restart = false)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            if (!restart && current != null && current.name == clipName && !finished) return;
            SpriteClip clip = FindClip(clipName);
            if (clip == null)
            {
                Debug.LogWarning($"[SpriteAnimator] Missing clip '{clipName}' on {name}", this);
                return;
            }
            current = clip;
            frameIndex = 0;
            timer = 0f;
            finished = false;
            secondsPerFrame = 1f / Mathf.Max(1f, clip.fps);
            ApplyFrame();
        }

        public void PlayOnce(string clipName)
        {
            SpriteClip clip = FindClip(clipName);
            if (clip != null) clip.loop = false;
            Play(clipName, true);
            if (clip != null) clip.loop = false;
        }

        public void SetFrame(string clipName, int frame)
        {
            SpriteClip clip = FindClip(clipName);
            if (clip == null || clip.frames == null || clip.frames.Length == 0) return;
            current = clip;
            frameIndex = Mathf.Clamp(frame, 0, clip.frames.Length - 1);
            finished = true;
            secondsPerFrame = 1f / Mathf.Max(1f, clip.fps);
            ApplyFrame();
        }

        private SpriteClip FindClip(string clipName)
        {
            if (clips == null) return null;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null && clips[i].name == clipName) return clips[i];
            return null;
        }

        private void ApplyFrame()
        {
            if (target == null || current == null || current.frames == null || current.frames.Length == 0) return;
            Sprite s = current.frames[Mathf.Clamp(frameIndex, 0, current.frames.Length - 1)];
            if (s != null) target.sprite = s;
        }
    }
}
