using UnityEngine;

namespace GlukhoyMys
{
    // A looping world sound: clock, lamp flame, humming fuse box.
    public class LoopEmitter : MonoBehaviour
    {
        public string key;
        public float volume = 0.5f;
        public float minDistance = 1f;
        public float maxDistance = 9f;
        public SfxBus bus = SfxBus.Ambient;
        public bool playOnStart = true;

        public AudioSource Source { get; private set; }

        void Start()
        {
            Source = Sfx.CreateLoop(key, transform, volume, true, minDistance, maxDistance, bus, playOnStart);
        }

        public void SetPlaying(bool on)
        {
            if (Source == null) return;
            if (on && !Source.isPlaying) Source.Play();
            else if (!on && Source.isPlaying) Source.Stop();
        }
    }
}
