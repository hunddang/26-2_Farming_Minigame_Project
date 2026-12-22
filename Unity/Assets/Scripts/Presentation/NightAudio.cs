using UnityEngine;

namespace NightCafe
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class NightAudio : MonoBehaviour
    {
        public AudioClip bell, door, paper, pickup, flashlightOn, flashlightOff, glitch, clock;
        public AudioClip walking, microwave, keyboard, drowning;
        [Tooltip("Optional looping music. It keeps playing when the listener pauses gameplay audio.")]
        public AudioClip backgroundMusic;
        internal AudioClip LastFlashlightCue => flashlightSwitch.clip;

        private AudioSource effects, flashlightSwitch, steps, interference, countdown, failure;
        private float nextKey;
        private bool clockActive;

        private void Awake()
        {
            effects = GetComponent<AudioSource>();
            flashlightSwitch = Loop(null, .35f);
            flashlightSwitch.loop = false;
            flashlightSwitch.ignoreListenerPause = true;
            steps = Loop(walking, .30f);
            interference = Loop(glitch, .22f);
            countdown = Loop(clock, .29f);
            failure = Loop(drowning, .36f);
            failure.loop = false;
            if (backgroundMusic != null)
            {
                var music = Loop(backgroundMusic, .35f);
                music.ignoreListenerPause = true;
                music.Play();
            }
        }

        private AudioSource Loop(AudioClip clip, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.clip = clip;
            source.volume = volume;
            return source;
        }

        public void Play(AudioClip clip, float volume = 1)
        {
            if (clip != null) effects.PlayOneShot(clip, volume);
        }

        public void Flashlight(bool on)
        {
            var clip = on ? flashlightOn : flashlightOff;
            if (clip == null) return;
            flashlightSwitch.clip = clip;
            flashlightSwitch.Play();
        }

        public void PlayPickup()
        {
            if (pickup != null) flashlightSwitch.PlayOneShot(pickup, .7f);
        }

        public void Steps(bool moving, bool running)
        {
            steps.pitch = running ? 1.44f : 1f;
            Toggle(steps, moving);
        }

        public void Interference(bool visible) => Toggle(interference, visible);

        public void Countdown(float remaining, bool paused)
        {
            bool warning = remaining > 0 && remaining <= 10;
            if (!warning)
            {
                countdown.Stop();
                clockActive = false;
                return;
            }
            if (paused)
            {
                if (clockActive) countdown.Pause();
                return;
            }
            if (clockActive) countdown.UnPause();
            else
            {
                Toggle(countdown, true);
                clockActive = countdown.isPlaying;
            }
        }

        public void Type()
        {
            if (Time.unscaledTime < nextKey) return;
            nextKey = Time.unscaledTime + .25f;
            Play(keyboard, .5f);
        }

        public void Drown() => Toggle(failure, true);
        public void StopFailure() => failure.Stop();

        private static void Toggle(AudioSource source, bool playing)
        {
            if (playing && source.clip != null && !source.isPlaying) source.Play();
            else if (!playing && source.isPlaying) source.Stop();
        }
    }
}
