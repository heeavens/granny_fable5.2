using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    // Марья: appears where the player is not looking. Staring at her makes her scream,
    // and the scream brings both keepers.
    public class Apparition : MonoBehaviour
    {
        public Transform[] spawnPoints;
        public GameObject visual;
        public Light glow;
        public Transform headPoint;
        public float visibleSeconds = 16f;
        public float stareRange = 15f;

        float timer;
        float stare;
        bool active;
        bool banished;
        AudioSource whisper, box;
        float glowBase;

        public bool Visible => active;

        void Awake()
        {
            if (glow != null) glowBase = glow.intensity;
            SetVisible(false);
            timer = GameSettings.Tune.ghostInterval * Random.Range(0.5f, 0.8f);
        }

        void Start()
        {
            whisper = Sfx.CreateLoop("ghost_whisper", transform, 0f, true, 1.5f, 14f, SfxBus.Voice);
            box = Sfx.CreateLoop("music_box", transform, 0f, true, 2f, 18f, SfxBus.Ambient);
        }

        public void Banish()
        {
            banished = true;
            StopAllCoroutines();
            SetVisible(false);
            if (whisper != null) whisper.volume = 0f;
            if (box != null) box.volume = 0f;
        }

        public void ResetNight()
        {
            StopAllCoroutines();
            SetVisible(false);
            timer = GameSettings.Tune.ghostInterval * Random.Range(0.5f, 0.8f);
            if (whisper != null) whisper.volume = 0f;
            if (box != null) box.volume = 0f;
        }

        void SetVisible(bool on)
        {
            active = on;
            if (visual != null) visual.SetActive(on);
            if (glow != null) glow.enabled = on;
            stare = 0f;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (banished || gm == null || gm.State != GameState.Playing || !GameSettings.HuntersEnabled || !gm.HuntersAwake) return;
            var player = gm.Player;
            float dt = Time.deltaTime;

            if (!active)
            {
                timer -= dt;
                if (timer <= 0f)
                {
                    timer = GameSettings.Tune.ghostInterval * Random.Range(0.75f, 1.25f);
                    TryAppear(player);
                }
                return;
            }

            // Face the player, flicker.
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Ease.Damp(transform.rotation, Quaternion.LookRotation(to), 1.5f, dt);
            if (glow != null) glow.intensity = glowBase * (0.7f + 0.5f * Mathf.PerlinNoise(Time.time * 7f, 0.3f));

            Vector3 headPos = headPoint != null ? headPoint.position : transform.position + Vector3.up * 1.4f;
            Vector3 view = headPos - player.EyePosition;
            float dist = view.magnitude;
            bool looking = dist < stareRange && !player.IsHidden &&
                           Vector3.Dot(player.cam.transform.forward, view / Mathf.Max(0.01f, dist)) > 0.94f &&
                           !Physics.Linecast(player.EyePosition, headPos, Layers.SightMask, QueryTriggerInteraction.Ignore);
            stare = looking ? stare + dt : Mathf.Max(0f, stare - dt * 0.5f);
            float stareLimit = GameSettings.Tune.ghostStare;
            UIManager.I.SetDread(Mathf.Clamp01(stare / stareLimit));
            if (stare >= stareLimit) StartCoroutine(Scream(player));
        }

        void TryAppear(PlayerController player)
        {
            if (spawnPoints == null) return;
            Transform best = null;
            float bestScore = float.MinValue;
            foreach (var p in spawnPoints)
            {
                if (p == null) continue;
                float d = Vector3.Distance(p.position, player.transform.position);
                if (d < 5f || d > 18f) continue;
                if (Mathf.Abs(p.position.y - player.transform.position.y) > 1.5f) continue;
                Vector3 dir = (p.position + Vector3.up * 1.4f - player.EyePosition).normalized;
                // Appear out of view, never pop in front of the camera.
                if (Vector3.Dot(player.cam.transform.forward, dir) > 0.35f &&
                    !Physics.Linecast(player.EyePosition, p.position + Vector3.up * 1.4f, Layers.SightMask, QueryTriggerInteraction.Ignore)) continue;
                float score = -Mathf.Abs(d - 9f) + Random.value * 3f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (best == null) { timer = 12f; return; }
            transform.SetPositionAndRotation(best.position, best.rotation);
            StartCoroutine(Appear());
        }

        IEnumerator Appear()
        {
            SetVisible(true);
            yield return Ease.Tween(2f, t =>
            {
                if (whisper != null) whisper.volume = 0.7f * t;
                if (box != null) box.volume = 0.55f * t;
            }, Ease.Linear, false);
            yield return new WaitForSeconds(visibleSeconds);
            yield return Vanish(1.5f);
        }

        IEnumerator Vanish(float fade)
        {
            float w0 = whisper != null ? whisper.volume : 0f, b0 = box != null ? box.volume : 0f;
            yield return Ease.Tween(fade, t =>
            {
                if (whisper != null) whisper.volume = Mathf.Lerp(w0, 0f, t);
                if (box != null) box.volume = Mathf.Lerp(b0, 0f, t);
                if (glow != null) glow.intensity = glowBase * (1f - t);
            }, Ease.Linear, false);
            SetVisible(false);
            UIManager.I.SetDread(0f);
        }

        IEnumerator Scream(PlayerController player)
        {
            stare = 0f;
            StopAllCoroutines();
            Sfx.Play("ghost_scream", 1f, 0.02f, SfxBus.Voice);
            Sfx.Play("sting_spotted", 0.8f);
            player.AddTrauma(0.9f);
            UIManager.I.Flash(Palette.GhostLight, 0.55f, 0.6f);
            NoiseSystem.Alarm(player.transform.position, 60f);
            StartCoroutine(Vanish(0.5f));
            yield break;
        }
    }
}
