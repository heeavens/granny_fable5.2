namespace GlukhoyMys
{
    public enum ItemId
    {
        None = 0,
        KeyFrontDoor, KeyNursery, KeySafe, KeyBoathouse, KeyPadlock,
        Crowbar, BoltCutters, Screwdriver,
        Fuse, FuelCan, SparkPlug, StarterCord,
        FlareGun, Locket
    }

    // All player-facing text lives here.
    public static class Texts
    {
        public const string Title = "ГЛУХОЙ МЫС";
        public const string Subtitle = "ночи на маяке";

        public static string ItemName(ItemId id) => id switch
        {
            ItemId.KeyFrontDoor => "Ключ от входной двери",
            ItemId.KeyNursery => "Ключ от детской",
            ItemId.KeySafe => "Ключ от сейфа",
            ItemId.KeyBoathouse => "Ключ от эллинга",
            ItemId.KeyPadlock => "Ржавый ключ",
            ItemId.Crowbar => "Гвоздодёр",
            ItemId.BoltCutters => "Болторез",
            ItemId.Screwdriver => "Отвёртка",
            ItemId.Fuse => "Предохранитель",
            ItemId.FuelCan => "Канистра с бензином",
            ItemId.SparkPlug => "Свеча зажигания",
            ItemId.StarterCord => "Пусковой шнур",
            ItemId.FlareGun => "Ракетница",
            ItemId.Locket => "Медальон Марьи",
            _ => ""
        };

        // Accusative / instrumental phrase for "Нужен ..." prompts.
        public static string ItemNeed(ItemId id) => id switch
        {
            ItemId.KeyFrontDoor => "Нужен ключ от входной двери",
            ItemId.KeyNursery => "Нужен ключ от детской",
            ItemId.KeySafe => "Нужен ключ от сейфа",
            ItemId.KeyBoathouse => "Нужен ключ от эллинга",
            ItemId.KeyPadlock => "Нужен ржавый ключ",
            ItemId.Crowbar => "Нужен гвоздодёр",
            ItemId.BoltCutters => "Нужен болторез",
            ItemId.Screwdriver => "Нужна отвёртка",
            ItemId.Fuse => "Нужен предохранитель",
            ItemId.FuelCan => "Нужна канистра с бензином",
            ItemId.SparkPlug => "Нужна свеча зажигания",
            ItemId.StarterCord => "Нужен пусковой шнур",
            ItemId.FlareGun => "Нужна ракетница",
            ItemId.Locket => "Нужен медальон",
            _ => ""
        };

        public static string ItemHint(ItemId id) => id switch
        {
            ItemId.KeyFrontDoor => "Латунный, тяжёлый. Отпирает дверь во двор.",
            ItemId.KeyNursery => "Маленький ключ на красной ленте.",
            ItemId.KeySafe => "Плоский ключ. Сейф стоит в хозяйской спальне.",
            ItemId.KeyBoathouse => "Длинный ключ с пробковым поплавком.",
            ItemId.KeyPadlock => "От навесного замка на воротах.",
            ItemId.Crowbar => "Отрывает прибитые доски.",
            ItemId.BoltCutters => "Перекусывает цепи.",
            ItemId.Screwdriver => "Выкручивает винты решёток и петель.",
            ItemId.Fuse => "Щиток в подвале ждёт именно его.",
            ItemId.FuelCan => "Хватит, чтобы уйти за мыс.",
            ItemId.SparkPlug => "Для лодочного мотора.",
            ItemId.StarterCord => "Без него мотор не дёрнуть.",
            ItemId.FlareGun => "ЛКМ: выстрел. Слепит надолго, но слышно на весь дом.",
            ItemId.Locket => "Внутри прядь мокрых волос.",
            _ => ""
        };

        // Prompts
        public const string KeyUse = "E";
        public const string KeyDrop = "G";
        public static string Take(string what) => $"[E]  Взять: {what}";
        public const string Open = "[E]  Открыть";
        public const string Close = "[E]  Закрыть";
        public const string Locked = "Заперто";
        public const string Read = "[E]  Прочитать";
        public const string Hide = "[E]  Спрятаться";
        public const string LeaveHide = "[E]  Выбраться";
        public const string Unlock = "[E]  Отпереть";
        public const string Use = "[E]  Использовать";
        public const string DropHint = "[G]  Положить";
        public const string HandsBusy = "Руки заняты";

        // World objects
        public const string GateBoards = "Доски на засове";
        public const string GateChain = "Цепь";
        public const string GatePadlock = "Навесной замок";
        public const string GateCode = "Кодовый замок";
        public const string GateOpen = "[E]  Открыть ворота";
        public const string GateStillLocked = "Ворота ещё держат замки";
        public const string PryBoards = "[E]  Оторвать доски";
        public const string CutChain = "[E]  Перекусить цепь";
        public const string UnlockPadlock = "[E]  Отпереть замок";
        public const string EnterCode = "[E]  Набрать код";
        public const string Unscrew = "[E]  Выкрутить винты";
        public const string PryLid = "[E]  Вскрыть ящик";
        public const string InsertFuse = "[E]  Вставить предохранитель";
        public const string PullLever = "[E]  Включить рубильник";
        public const string LeverDead = "Рубильник мёртв: в щитке нет предохранителя";
        public const string PowerOn = "Где-то внизу загудело. Эллинг под током.";
        public const string WinchButton = "[E]  Поднять решётку";
        public const string WinchNoPower = "Лебёдка обесточена";
        public const string InstallPlug = "[E]  Вкрутить свечу";
        public const string PourFuel = "[E]  Залить бензин";
        public const string AttachCord = "[E]  Поставить пусковой шнур";
        public const string StartMotor = "[E]  Завести мотор";
        public const string MotorNeedsParts = "Мотору не хватает:";
        public const string MotorGateClosed = "Решётка эллинга опущена";
        public const string WellCrank = "[E]  Крутить ворот";
        public const string LoadFlare = "[E]  Взять сигнальный патрон";
        public const string FlareNeedGun = "Патрон без ракетницы бесполезен, но пригодится";
        public const string FlareEmpty = "Ракетница пуста";
        public const string PlaceLocket = "[E]  Вернуть медальон";
        public const string LocketPlaced = "В доме стало тише.";
        public const string TowerLocked = "Башня заперта изнутри. Маяк молчит.";
        public const string ShedChain = "Цепь на двери сарая";
        public const string NurseryHasp = "Накладка на винтах";
        public const string SafeLocked = "Сейф заперт";

        public static string Night(int n) => n switch
        {
            1 => "НОЧЬ ПЕРВАЯ",
            2 => "НОЧЬ ВТОРАЯ",
            3 => "НОЧЬ ТРЕТЬЯ",
            4 => "НОЧЬ ЧЕТВЁРТАЯ",
            5 => "НОЧЬ ПЯТАЯ",
            _ => "НОЧЬ " + n
        };

        public static string NightSub(int n, int total)
        {
            int left = total - n;
            if (left <= 0) return "Последняя. К утру прилив закроет дорогу.";
            if (left == 1) return "Осталась ещё одна ночь.";
            return n == 1 ? "Шторм не выпустит вас раньше, чем вы сами найдёте выход." : $"Осталось ночей: {left + 1}";
        }

        public static readonly string[] IntroCards =
        {
            "Маяк на Глухом мысе молчит девятую ночь.",
            "Вас послали узнать, почему.\nСмотритель Ефим встретил у ворот и налил чаю.",
            "Чай был горьким.",
        };

        public static readonly string[] CaughtLines =
        {
            "«Лежи тихо. До прилива ещё есть время».",
            "«Марья любит, когда гости остаются».",
            "«Опять бегаешь. Ноги мы тебе побережём».",
            "«Шторм ещё не кончился. И ты не кончился».",
        };

        public static readonly string[] GameOverCards =
        {
            "На шестое утро вода поднялась до порога.",
            "Дорогу на материк закрыло до осени.",
            "На Глухом мысе снова трое. И гость.",
        };

        public static readonly string[] EscapeGateCards =
        {
            "Ворота остались открытыми.",
            "Дорога шла по отмели, и вода уже лизала колею.",
            "Вы не оглянулись, когда за спиной на башне зажёгся огонь.",
        };

        public static readonly string[] EscapeBoatCards =
        {
            "Мотор кашлял, но тянул.",
            "За каменным горлом грота открылось серое море.",
            "На мысе кто-то стоял с фонарём и смотрел вслед, пока его не съел туман.",
        };

        public const string EndingGateTitle = "ВЫ УШЛИ ПО ОТМЕЛИ";
        public const string EndingBoatTitle = "ВЫ УШЛИ МОРЕМ";
        public const string GameOverTitle = "ПРИЛИВ";
        public const string LocketEpilogue = "Медальон вернулся к хозяйке. Марья больше никого не зовёт.";

        // Menus
        public const string MenuPlay = "Играть";
        public const string MenuOptions = "Настройки";
        public const string MenuCredits = "Авторы";
        public const string MenuQuit = "Выход";
        public const string MenuResume = "Продолжить";
        public const string MenuRestart = "Начать заново";
        public const string MenuToTitle = "В главное меню";
        public const string MenuBack = "Назад";
        public const string MenuStart = "В дом";
        public const string PausedTitle = "ПАУЗА";
        public const string OptionsTitle = "НАСТРОЙКИ";
        public const string CreditsTitle = "АВТОРЫ";
        public const string OptDifficulty = "Сложность";
        public const string OptHunters = "Хозяева";
        public const string OptDarker = "Темнее";
        public const string OptExtraLocks = "Больше замков";
        public const string OptMusic = "Музыка";
        public const string OptQuality = "Качество";
        public const string OptMusicVol = "Громкость музыки";
        public const string OptSfxVol = "Громкость звуков";
        public const string OptSensitivity = "Чувствительность мыши";
        public const string OptHeadBob = "Покачивание камеры";
        public const string OptResolution = "Разрешение";
        public const string OptFullscreen = "Полный экран";
        public const string OptItemMarkers = "Метки предметов";
        public const string OptQualityHint = "Если игра идёт рывками, уменьшите разрешение или качество.";
        public const string PressAnyKey = "НАЖМИТЕ ЛЮБУЮ КЛАВИШУ";
        public const string Controls =
            "WASD: идти    Shift: бежать    Ctrl / C: пригнуться\n" +
            "E: действие    G: положить предмет    F: фонарик\n" +
            "ЛКМ: выстрел из ракетницы    Esc: пауза";
        public const string StatNights = "Ночей прожито";
        public const string StatTime = "Время";
        public const string StatRoute = "Путь";

        public const string Credits =
            "<b>ГЛУХОЙ МЫС</b>\n" +
            "оригинальная игра в жанре стелс-хоррора\n\n" +
            "<b>Движок</b>\nUnity 6, Universal Render Pipeline\n\n" +
            "<b>Модели</b>\nсобственные, собраны в Blender\n\n" +
            "<b>Текстуры, HDRI и часть реквизита</b>\nPoly Haven (polyhaven.com), лицензия CC0\n\n" +
            "<b>Звук</b>\nfreesound.org, записи под лицензией CC0\n\n" +
            "<b>Шрифты</b>\nRubik Distressed, PT Serif, Caveat (SIL Open Font License)\n\n" +
            "Спасибо, что дожили до утра.";

        // Notes. {0}/{1} are code digits filled in at runtime.
        public const string Note1Title = "Вахтенный журнал, лист 1";
        public const string Note1Body =
            "3 октября. Марья опять ходила к воде. Агата говорит, девочка слышит, как её зовут из грота.\n\n" +
            "Поставил на ворота кодовый замок, чтобы не ушла в отлив. Первую половину кода держу в голове и здесь: <b>{0} {1}</b>.\n\n" +
            "Вторую записала Агата. Спрячет у Марьи, туда я не хожу.";

        public const string Note2Title = "Листок из детской";
        public const string Note2Body =
            "Марьюшка, если папа забудет цифры, вторая половина тут: <b>{0} {1}</b>.\n\n" +
            "Не ходи к воде. Не слушай, кто зовёт. Мама видит всё, пока горит фонарь.\n\n" +
            "<i>Приписано другой рукой:</i> она видит. А он только слышит.";

        public const string Note3Title = "Вахтенный журнал, лист 14";
        public const string Note3Body =
            "19 октября. Марью нашли в гроте на третий день.\n\n" +
            "Огонь я больше не зажигаю. Пусть идут на камни, пусть море берёт других, раз взяло её.\n\n" +
            "Агата говорит, Марья ходит по дому и ищет свой медальон. Когда на неё смотришь, она кричит. Я не смотрю. Мне и не нужно.";

        public const string Note4Title = "Записка на верстаке";
        public const string Note4Body =
            "Лодку не трогать. Свечу вынул, шнур снял, бензин слил в сарай.\n\n" +
            "Решётку эллинга поднимает лебёдка, лебёдка сидит на щитке в котельной. Предохранитель я убрал. Не скажу куда, сам забуду и ладно.\n\n" +
            "Ефим.";

        public const string Note5Title = "Листок под дверью";
        public const string Note5Body =
            "Если ты это читаешь, ты следующий после меня.\n\n" +
            "Он слепой, но слышит, как падает ложка на другом этаже. Половицы, двери, бег: всё к нему. Ходи пригнувшись.\n\n" +
            "Она глухая, зато видит через весь коридор. Увидел свет фонаря, уходи с глаз, лезь в шкаф, под кровать.\n\n" +
            "У меня было пять ночей. Четыре уже прошли.";
    }
}
