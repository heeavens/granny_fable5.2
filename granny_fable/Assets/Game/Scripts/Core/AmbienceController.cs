using UnityEngine;

namespace GlukhoyMys
{
    public enum Zone { Outdoor, House, Cellar, Grotto }

    // Crossfades the ambience beds by where the listener stands.
    public class AmbienceController : MonoBehaviour
    {
        public Bounds house, cellar, grotto;
        public StormController storm;

        AudioSource rainIn, rainOut, wind, cellarBed, sea;
        float creakTimer;

        public Zone Current { get; private set; } = Zone.Outdoor;

        void Start()
        {
            rainIn = Sfx.CreateLoop("amb_rain_indoor", transform, 0f, false);
            rainOut = Sfx.CreateLoop("amb_rain_outdoor", transform, 0f, false);
            wind = Sfx.CreateLoop("amb_wind", transform, 0f, false);
            cellarBed = Sfx.CreateLoop("amb_cellar", transform, 0f, false);
            sea = Sfx.CreateLoop("amb_sea_cave", transform, 0f, false);
            creakTimer = Random.Range(10f, 20f);
        }

        public Zone ZoneAt(Vector3 p)
        {
            if (grotto.Contains(p)) return Zone.Grotto;
            if (cellar.Contains(p)) return Zone.Cellar;
            if (house.Contains(p)) return Zone.House;
            return Zone.Outdoor;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            Vector3 p = gm.ListenerPosition;
            Current = ZoneAt(p);
            float fRainIn = 0f, fRainOut = 0f, fWind = 0f, fCellar = 0f, fSea = 0f, thunder = 1f;
            switch (Current)
            {
                case Zone.Outdoor: fRainOut = 0.8f; fWind = 0.55f; fSea = 0.12f; thunder = 1f; break;
                case Zone.House: fRainIn = 0.55f; fWind = 0.2f; thunder = 0.7f; break;
                case Zone.Cellar: fRainIn = 0.08f; fCellar = 0.6f; fWind = 0.05f; thunder = 0.3f; break;
                case Zone.Grotto: fSea = 0.8f; fCellar = 0.25f; fWind = 0.15f; thunder = 0.35f; break;
            }
            float dt = Time.unscaledDeltaTime * 0.6f;
            Fade(rainIn, fRainIn, dt); Fade(rainOut, fRainOut, dt); Fade(wind, fWind, dt); Fade(cellarBed, fCellar, dt); Fade(sea, fSea, dt);
            if (storm != null) storm.ThunderGain = thunder;

            if (gm.State == GameState.Playing && (Current == Zone.House || Current == Zone.Cellar))
            {
                creakTimer -= Time.deltaTime;
                if (creakTimer <= 0f)
                {
                    creakTimer = Random.Range(14f, 34f);
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(5f, 11f);
                    Sfx.PlayAt("house_creak", p + new Vector3(r.x, Random.Range(-1f, 3f), r.y), 0.6f, 3f, 20f, 0.1f, SfxBus.Ambient);
                }
            }
        }

        static void Fade(AudioSource s, float target, float step)
        {
            if (s != null) s.volume = Mathf.MoveTowards(s.volume, target, step);
        }
    }
}
