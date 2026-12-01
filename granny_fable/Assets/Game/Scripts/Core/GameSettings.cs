using UnityEngine;

namespace GlukhoyMys
{
    public enum Difficulty { Practice = 0, Easy = 1, Normal = 2, Hard = 3, Nightmare = 4 }
    public enum HunterMode { Both = 0, KeeperOnly = 1, WifeOnly = 2 }

    public static class GameSettings
    {
        public static Difficulty Difficulty = Difficulty.Normal;
        public static HunterMode Hunters = HunterMode.Both;
        public static bool Darker;
        public static bool ExtraLocks;
        public static bool Music = true;
        public static int Quality = 2; // 0 low, 1 medium, 2 high
        public static float MusicVolume = 0.7f;
        public static float SfxVolume = 0.9f;
        public static float Sensitivity = 1f;
        public static bool HeadBob = true;
        public static int ResolutionHeight; // 0 = native, see DisplayOptions
        public static bool Fullscreen = true;
        public static bool ItemMarkers;

        public static event System.Action Changed;

        static bool loaded;

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            Difficulty = (Difficulty)PlayerPrefs.GetInt("gm.difficulty", (int)Difficulty.Normal);
            Hunters = (HunterMode)PlayerPrefs.GetInt("gm.hunters", 0);
            Darker = PlayerPrefs.GetInt("gm.darker", 0) == 1;
            ExtraLocks = PlayerPrefs.GetInt("gm.extralocks", 0) == 1;
            Music = PlayerPrefs.GetInt("gm.music", 1) == 1;
            Quality = PlayerPrefs.GetInt("gm.quality", 2);
            MusicVolume = PlayerPrefs.GetFloat("gm.musicvol", 0.7f);
            SfxVolume = PlayerPrefs.GetFloat("gm.sfxvol", 0.9f);
            Sensitivity = PlayerPrefs.GetFloat("gm.sens", 1f);
            HeadBob = PlayerPrefs.GetInt("gm.headbob", 1) == 1;
            ResolutionHeight = PlayerPrefs.GetInt("gm.resheight", 0);
            Fullscreen = PlayerPrefs.GetInt("gm.fullscreen", 1) == 1;
            ItemMarkers = PlayerPrefs.GetInt("gm.markers", 0) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("gm.difficulty", (int)Difficulty);
            PlayerPrefs.SetInt("gm.hunters", (int)Hunters);
            PlayerPrefs.SetInt("gm.darker", Darker ? 1 : 0);
            PlayerPrefs.SetInt("gm.extralocks", ExtraLocks ? 1 : 0);
            PlayerPrefs.SetInt("gm.music", Music ? 1 : 0);
            PlayerPrefs.SetInt("gm.quality", Quality);
            PlayerPrefs.SetFloat("gm.musicvol", MusicVolume);
            PlayerPrefs.SetFloat("gm.sfxvol", SfxVolume);
            PlayerPrefs.SetFloat("gm.sens", Sensitivity);
            PlayerPrefs.SetInt("gm.headbob", HeadBob ? 1 : 0);
            PlayerPrefs.SetInt("gm.resheight", ResolutionHeight);
            PlayerPrefs.SetInt("gm.fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt("gm.markers", ItemMarkers ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void NotifyChanged() => Changed?.Invoke();

        public static bool HuntersEnabled => Difficulty != Difficulty.Practice;

        public static int TotalNights => Difficulty == Difficulty.Nightmare ? 3 : 5;

        // Everything that makes one difficulty feel different from another lives here.
        public struct HunterTuning
        {
            public float grace;          // seconds the hunters stay asleep at the start of each night
            public float speed;          // walk and chase speed multiplier (player sprints at 4.5 m/s)
            public float hearing;        // noise radius multiplier
            public float keeperSight;    // Ефим barely sees: metres, light does not matter
            public float wifeSightDark;  // Агата: metres in the dark
            public float wifeSightLit;   // Агата: metres when the player stands in light or uses the flashlight
            public float detectTime;     // multiplier on the time it takes to recognise the player
            public float reaction;       // seconds between recognising and starting to run
            public float loseSight;      // seconds out of sight (and earshot) before a chase breaks
            public float noiseError;     // how badly a noise is placed, as a fraction of its distance
            public float sawHideCatch;   // chance to pull the player out when seen climbing in
            public float searchCatch;    // chance to find the player when checking a spot blindly
            public int spotChecks;       // hiding spots looked into after losing the player
            public float ghostStare;     // seconds of looking at Марья before she screams
            public float ghostInterval;  // average seconds between her appearances
        }

        public static HunterTuning Tune => Difficulty switch
        {
            Difficulty.Easy => new HunterTuning
            {
                grace = 30f, speed = 0.82f, hearing = 0.6f, keeperSight = 2.4f, wifeSightDark = 4f, wifeSightLit = 11f,
                detectTime = 1.8f, reaction = 1.1f, loseSight = 2f, noiseError = 0.35f, sawHideCatch = 0.35f,
                searchCatch = 0f, spotChecks = 1, ghostStare = 2.4f, ghostInterval = 150f
            },
            Difficulty.Hard => new HunterTuning
            {
                grace = 10f, speed = 1.15f, hearing = 1.05f, keeperSight = 3.6f, wifeSightDark = 7f, wifeSightLit = 19f,
                detectTime = 0.9f, reaction = 0.5f, loseSight = 4f, noiseError = 0.18f, sawHideCatch = 0.9f,
                searchCatch = 0.22f, spotChecks = 2, ghostStare = 1.3f, ghostInterval = 80f
            },
            Difficulty.Nightmare => new HunterTuning
            {
                grace = 6f, speed = 1.32f, hearing = 1.25f, keeperSight = 4.4f, wifeSightDark = 9f, wifeSightLit = 23f,
                detectTime = 0.65f, reaction = 0.3f, loseSight = 5f, noiseError = 0.12f, sawHideCatch = 1f,
                searchCatch = 0.35f, spotChecks = 3, ghostStare = 1f, ghostInterval = 55f
            },
            _ => new HunterTuning
            {
                grace = 18f, speed = 1f, hearing = 0.85f, keeperSight = 3f, wifeSightDark = 5.5f, wifeSightLit = 15f,
                detectTime = 1.25f, reaction = 0.75f, loseSight = 3f, noiseError = 0.25f, sawHideCatch = 0.7f,
                searchCatch = 0.1f, spotChecks = 2, ghostStare = 1.7f, ghostInterval = 110f
            }
        };

        public static float StunSeconds => Difficulty switch
        {
            Difficulty.Easy => 120f,
            Difficulty.Normal => 75f,
            Difficulty.Hard => 45f,
            Difficulty.Nightmare => 25f,
            _ => 120f
        };

        public static string DifficultyName(Difficulty d) => d switch
        {
            Difficulty.Practice => "Прогулка",
            Difficulty.Easy => "Лёгкая",
            Difficulty.Normal => "Обычная",
            Difficulty.Hard => "Тяжёлая",
            Difficulty.Nightmare => "Кошмар",
            _ => ""
        };

        public static string DifficultyHint(Difficulty d) => d switch
        {
            Difficulty.Practice => "Дом пуст. Никто вас не ищет:\nможно спокойно изучить мыс.",
            Difficulty.Easy => "Хозяева спят полминуты, медлительны и туговаты на ухо.\nВ укрытии вас не найдут, если не видели. Пять ночей.",
            Difficulty.Normal => "Шум за стеной слышен хуже, в темноте видно хуже.\nЗаметят, как вы прячетесь, скорее всего найдут. Пять ночей.",
            Difficulty.Hard => "Хозяева быстрее, чутче и дольше ищут.\nДаже в шкафу можно попасться. Пять ночей.",
            Difficulty.Nightmare => "Хозяева почти не уступают в беге и не прощают ошибок.\nВсего три ночи.",
            _ => ""
        };

        public static string HunterModeName(HunterMode m) => m switch
        {
            HunterMode.Both => "Оба",
            HunterMode.KeeperOnly => "Только Ефим",
            HunterMode.WifeOnly => "Только Агата",
            _ => ""
        };

        public static string QualityName(int q) => q switch { 0 => "Низкое", 1 => "Среднее", _ => "Высокое" };
    }
}
