using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace GlukhoyMys
{
    public enum SfxBus { Sfx, Music, Ambient, Voice }

    // Clip registry and playback. Clips live in Resources/Audio as <key>_<n>; a key picks a random variation.
    public class Sfx : MonoBehaviour
    {
        public static Sfx I { get; private set; }

        const int PoolSize = 28;

        AudioMixer mixer;
        readonly Dictionary<SfxBus, AudioMixerGroup> groups = new();
        readonly Dictionary<string, List<AudioClip>> clips = new();
        readonly Dictionary<string, int> lastPick = new();
        readonly HashSet<string> warned = new();
        readonly List<AudioSource> pool = new();
        AudioSource musicA, musicB;
        bool musicOnA;
        string currentMusic;
        float duckDb;
        Coroutine musicFade;

        void Awake()
        {
            I = this;
            mixer = Resources.Load<AudioMixer>("GameMixer");
            if (mixer != null)
            {
                groups[SfxBus.Sfx] = FirstGroup("SFX");
                groups[SfxBus.Music] = FirstGroup("Music");
                groups[SfxBus.Ambient] = FirstGroup("Ambient");
                groups[SfxBus.Voice] = FirstGroup("Voice");
            }

            foreach (var clip in Resources.LoadAll<AudioClip>("Audio"))
            {
                string key = KeyOf(clip.name);
                if (!clips.TryGetValue(key, out var list)) clips[key] = list = new List<AudioClip>();
                list.Add(clip);
            }

            for (int i = 0; i < PoolSize; i++) pool.Add(NewSource("Voice" + i, SfxBus.Sfx));
            musicA = NewSource("MusicA", SfxBus.Music);
            musicB = NewSource("MusicB", SfxBus.Music);
            musicA.loop = musicB.loop = true;
        }

        void Start()
        {
            // AudioMixer.SetFloat is ignored during Awake.
            ApplyVolumes();
            GameSettings.Changed += ApplyVolumes;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= ApplyVolumes;
            if (I == this) I = null;
        }

        AudioMixerGroup FirstGroup(string name)
        {
            var found = mixer.FindMatchingGroups(name);
            return found != null && found.Length > 0 ? found[0] : null;
        }

        AudioSource NewSource(string name, SfxBus bus)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.dopplerLevel = 0f;
            Route(src, bus);
            return src;
        }

        void Route(AudioSource src, SfxBus bus)
        {
            if (groups.TryGetValue(bus, out var g) && g != null) src.outputAudioMixerGroup = g;
        }

        static string KeyOf(string clipName)
        {
            int i = clipName.LastIndexOf('_');
            if (i > 0 && int.TryParse(clipName.Substring(i + 1), out _)) return clipName.Substring(0, i);
            return clipName;
        }

        public static bool Has(string key) => I != null && key != null && I.clips.ContainsKey(key);

        public static int KeyCount => I != null ? I.clips.Count : 0;

        AudioClip Pick(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (!clips.TryGetValue(key, out var list) || list.Count == 0)
            {
                if (warned.Add(key)) Debug.LogWarning($"[Sfx] no clip for key '{key}'");
                return null;
            }
            int idx = Random.Range(0, list.Count);
            if (list.Count > 1 && lastPick.TryGetValue(key, out int last) && last == idx) idx = (idx + 1) % list.Count;
            lastPick[key] = idx;
            return list[idx];
        }

        AudioSource Rent()
        {
            AudioSource oldest = pool[0];
            foreach (var s in pool)
            {
                if (!s.isPlaying) return s;
                if (s.time > oldest.time) oldest = s;
            }
            oldest.Stop();
            return oldest;
        }

        public static AudioSource Play(string key, float volume = 1f, float pitchVar = 0.03f, SfxBus bus = SfxBus.Sfx)
        {
            if (I == null) return null;
            var clip = I.Pick(key);
            if (clip == null) return null;
            var s = I.Rent();
            I.Route(s, bus);
            s.transform.localPosition = Vector3.zero;
            s.spatialBlend = 0f;
            s.loop = false;
            s.clip = clip;
            s.volume = volume;
            s.pitch = 1f + Random.Range(-pitchVar, pitchVar);
            s.Play();
            return s;
        }

        public static AudioSource PlayAt(string key, Vector3 position, float volume = 1f, float minDistance = 1.5f,
            float maxDistance = 20f, float pitchVar = 0.06f, SfxBus bus = SfxBus.Sfx)
        {
            if (I == null) return null;
            var clip = I.Pick(key);
            if (clip == null) return null;
            var s = I.Rent();
            I.Route(s, bus);
            s.transform.position = position;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.spread = 30f;
            s.loop = false;
            s.clip = clip;
            s.volume = volume;
            s.pitch = 1f + Random.Range(-pitchVar, pitchVar);
            s.Play();
            return s;
        }

        // A dedicated looping source parented to an emitter. Returns null when the clip is missing.
        public static AudioSource CreateLoop(string key, Transform parent, float volume, bool spatial,
            float minDistance = 2f, float maxDistance = 20f, SfxBus bus = SfxBus.Ambient, bool play = true)
        {
            if (I == null) return null;
            var clip = I.Pick(key);
            if (clip == null) return null;
            var go = new GameObject("Loop_" + key);
            go.transform.SetParent(parent != null ? parent : I.transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            I.Route(s, bus);
            s.clip = clip;
            s.loop = true;
            s.volume = volume;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.spread = 40f;
            s.time = Random.Range(0f, clip.length * 0.9f);
            if (play) s.Play();
            return s;
        }

        public static void Music(string key, float volume = 1f, float fade = 1.5f)
        {
            if (I == null) return;
            if (I.currentMusic == key) return;
            I.currentMusic = key;
            if (I.musicFade != null) I.StopCoroutine(I.musicFade);
            I.musicFade = I.StartCoroutine(I.CrossfadeMusic(key, volume, fade));
        }

        IEnumerator CrossfadeMusic(string key, float volume, float fade)
        {
            var from = musicOnA ? musicA : musicB;
            var to = musicOnA ? musicB : musicA;
            musicOnA = !musicOnA;
            var clip = string.IsNullOrEmpty(key) ? null : Pick(key);
            float fromStart = from.volume;
            if (clip != null)
            {
                to.clip = clip;
                to.volume = 0f;
                to.Play();
            }
            yield return Ease.Tween(fade, t =>
            {
                from.volume = Mathf.Lerp(fromStart, 0f, t);
                if (clip != null) to.volume = Mathf.Lerp(0f, volume, t);
            }, Ease.Linear);
            from.Stop();
            musicFade = null;
        }

        // Pause ducking goes through MasterVol, which the settings sliders never touch.
        public static void Duck(float db)
        {
            if (I == null) return;
            I.duckDb = db;
            I.ApplyVolumes();
        }

        void ApplyVolumes()
        {
            if (mixer == null) return;
            float music = GameSettings.Music ? GameSettings.MusicVolume : 0f;
            mixer.SetFloat("MusicVol", ToDb(music));
            mixer.SetFloat("SFXVol", ToDb(GameSettings.SfxVolume));
            mixer.SetFloat("AmbientVol", ToDb(GameSettings.SfxVolume));
            mixer.SetFloat("VoiceVol", ToDb(GameSettings.SfxVolume));
            mixer.SetFloat("MasterVol", duckDb);
        }

        static float ToDb(float v) => v <= 0.0001f ? -80f : Mathf.Log10(v) * 20f;
    }
}
