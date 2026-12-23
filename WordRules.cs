using System.Text;

namespace Switcher;

internal sealed record AutoReplacementRule
{
    public string Original { get; set; } = "";
    public string Corrected { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool Learned { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public static bool IsValidText(string? text) => text is { Length: > 0 and <= 64 }
        && !text.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch));

    // Keep the editable grid and JSON in their original order. Reuse the normalization
    // dictionary for the keyboard hook instead of walking every built-in rule per word.
    private sealed class IndexedRules(Dictionary<string, AutoReplacementRule> index)
        : List<AutoReplacementRule>(index.Values)
    {
        public Dictionary<string, AutoReplacementRule> ByWord { get; } = index;
    }

    public static AutoReplacementRule? Find(List<AutoReplacementRule> rules, string word)
    {
        if (rules is IndexedRules indexed && indexed.Count == indexed.ByWord.Count)
        {
            return indexed.ByWord.GetValueOrDefault(word);
        }

        foreach (var rule in rules)
        {
            if (string.Equals(rule.Original, word, StringComparison.OrdinalIgnoreCase))
            {
                return rule;
            }
        }

        return null;
    }

    public static List<AutoReplacementRule> Normalize(IEnumerable<AutoReplacementRule> rules)
    {
        var normalized = new Dictionary<string, AutoReplacementRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in rules)
        {
            if (rule?.Original is null || rule.Corrected is null)
            {
                continue;
            }

            var original = rule.Original.Trim();
            var corrected = rule.Corrected.Trim();
            if (!IsValidText(original)
                || !IsValidText(corrected)
                || string.Equals(original, corrected, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            normalized[original] = rule with
            {
                Original = original,
                Corrected = corrected,
                CreatedAt = rule.CreatedAt == default ? DateTime.Now : rule.CreatedAt,
            };
        }

        return new IndexedRules(normalized);
    }

    public static bool AddOrUpdate(List<AutoReplacementRule> rules, string original, string corrected, bool learned)
    {
        original = original.Trim();
        corrected = corrected.Trim();
        if (!IsValidText(original) || !IsValidText(corrected)
            || string.Equals(original, corrected, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var existing = Find(rules, original);
        if (existing is not null)
        {
            if ((learned && (!existing.Enabled || !existing.Learned))
                || (existing.Enabled && existing.Learned == learned
                    && string.Equals(existing.Corrected, corrected, StringComparison.Ordinal)))
            {
                return false;
            }

            existing.Original = original;
            existing.Corrected = corrected;
            existing.Enabled = true;
            existing.Learned = learned;
            return true;
        }

        var added = new AutoReplacementRule
        {
            Original = original,
            Corrected = corrected,
            Learned = learned,
        };
        rules.Insert(0, added);
        if (rules is IndexedRules indexed)
        {
            indexed.ByWord.Add(original, added);
        }
        return true;
    }
}

internal static class BuiltInWordBase
{
    public static readonly string[] RussianWords = ParseWordList(RussianRaw);
    public static readonly string[] EnglishWords = ParseWordList(EnglishRaw);

    private static string[] ParseWordList(string raw)
    {
        return raw
            .Split([' ', '\r', '\n', '\t', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(word => word.Length > 0)
            .Where(word => word.All(char.IsLetter))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private const string RussianRaw = """
        бы вы во все всё где да для до его ее ещё же за из или как ко кто ли мы на над не
        нет ни но об он она они оно от по под при про со там те то тот тут уже чем что
        а август августе автор автора авто автомобиль автомобиля адреса акция акции активный
        алексей анализ англия английского английские английских апрель апреля архив банка банк
        базе база базы баланс без безопасность белый белая билет билеты бизнес бизнеса близко
        больше большой большая большие больших брал брать буду будем будет будете будешь будут
        бывает быстро важно важная важные важных вариант варианты ваш ваша ваше ваши вашего
        вашими введи ввести весь вещи вещь видео вид видимо видеть вижу вкладке включен включена
        включить вместе вместо взял взять видно внимание внутри вода воды возможно возможность
        возможности вопроса вопросы вот вообще время времени всем всеми всему вчера выбрать
        выбора выбрал выгрузка выдать выйти выход выходит выше где сделал делаем делать дела
        делах день деньги денег декабря дети директор документа документы должен должна должны
        долго дома домой доступ доступа другой другая другие других думал думаю дальше дальше
        ездить если есть еще жду ждет жизнь за заказ заказа заказы завтра загрузка загрузить
        закрыто закрытый залить заменить заменил замену заново записать запись запуске запускать
        запрос запроса запросы зачем звонить звонок звонка здесь здравствуйте зеленый значит
        идея идеи идет идти из изменить изменения или именно иногда информация информации их
        кабинет как какая какие каким какой какому карта карты касса кассы каталог качества
        клиент клиента клиенты клиентов книга кнопку когда кодом кое комментарий комментарии
        компания компании кому конец конечно контакт контакта контакты копировать короткий
        короткие который которую которых кто куда купить купил курс курса лет летом либо лист
        листа листы лицо логика лучше любые любой магазин магазина магазины май мало марта
        материал материалы машина машины медленно место месяца месяц минут минута минуты много
        может можете можешь мои мой можно мои мои монета москва нужно нужны нужен нужна новое
        новой новых номером ночь ноября нормально новый новым новых надо назад название название
        написать написал написала написали например начать начало недели неделя нельзя нету
        ничего новый об обмена объект объекта обязательно обновления обычно один одна одной
        одним окно окна онлайн оплатить оплата оплаты опять открыть открыт открыта открытые
        отправка отправки отправил отправила отправить офисе ошибка ошибки очень пакет пароля
        первый первая первые передать перевод перейти переход период письмо письма план плана
        плохо по поводу поздно позже поиск поиска показать показал показать получить получено
        получил получила получили полностью помочь понял понятна понятно порт портативный потом
        почему почту почты права править правильно правило правила пред после последний
        последнее последние посмотреть поставил поставить почти почта правда предыдущий привет
        пример проверить проверил проверка проверки проверить проекте проекта проекты просьба
        простой просто процесса процессы пункт пункты пусть путь пятница работа работы рабочий
        рабочая рабочие рабочих раз раза разные разных раньше реально режим результата результат
        результаты решить решение решения риск риска руб рублей русский русские русских рядом
        сам сама сами сайт сайта сайты сегодня сейчас сказать сказал сказала сказали скачать
        скрин скриншот следующий следующая следующие слишком слово словами случай случаи снова
        сначала список списка списки спросить ссылка ссылки смотреть смог сможет смогу сначала
        сообщение сообщения создать создал создать создали созвон спасибо способ способа способы
        справа срок срока сроки сразу старый старая старые статус статуса столе стороны строка
        строки суббота сумма суммы таблица таблицы так также такое такой такую там тема темы
        теперь терминал терминала теста тесты текстовый текстовые телефон телефона тогда тоже
        только товар товара товары точно точка точки три тут удалить удаление удалил удалили
        уже указать указан указана указано утро файл файле файла файлы февраля фильтр форма
        формы форум фото фотографии хорошо хочу хочешь хотим хотел хотела хотели хотя час часа
        части часть чат чата через чисто чтобы что что-то четверг шаблон шаблона шапка школа
        штук штуки экран экрана экспорт электронная элементы это этим этой этого январь ясно
        явный язык языка языки
        """;

    private const string EnglishRaw = """
        am an as at be by do go he hi if in is it me my no of ok on or so to up us we
        ability about above accept access account action active actually add address admin after
        again against age agent ago agree ahead alert allow almost alone along already also always
        amount analysis android answer anyone anything appear apply april area around ask asset
        attach attempt august available avoid backup balance bank basic batch because become before
        begin behind below best between bill billing bit black block blue body book branch bring
        broken budget build builder business call called camera cancel cannot card case category
        cause center change channel chat check checked checking child children choose city clear
        click client close closed cloud color column comment comments common company complete
        completed confirm connect connection contact content continue control convert copy correct
        cost count country create created customer daily dark dashboard data database date debug
        december default delete deleted delivery desktop detail details device dialog different
        directory document done door download draft drive due during each early edit editor email
        enable enabled end engine enough enter entry error event example exchange existing export
        extra fail failed false family feature february field file filter final find finish fixed
        flow folder follow footer force form format found friday friend full future general get
        github given global going google green group guide half handle hard header help high hint
        history home host hour hours however idea image import important improve include index
        info input install installed installer issue item january job json july june keep keyboard
        key kind kitchen known language last late later latest launch learn left level light line
        link list local log login long look main manual march market master match matter maybe
        meeting member menu message method microsoft minute missing mode monday money month more
        morning most move name needed network never next night normal note notice november number
        object october offer office offline online open opened option order output owner package
        page paid panel parameter parent password paste path payment pending people percent phone
        pick picture place plan please point popup portable possible power prepare preview price
        primary problem process product profile program progress project prompt public publish
        pull push query quick ready reason receive recent record red release reload remove report
        request reset result retry review right risk room rule run running save screen screenshot
        search second section select selected send sent september server service set setting setup
        share sheet short shortcut should show shown simple since site size slow small source space
        start started state status step still stop store street string strong student style subject
        success summary sunday support switch system table tab target task team template terminal
        test text theme thing ticket time title today token tomorrow tool total train try tuesday
        type typed update updated upload urgent user value version view visible wait waiting want
        warning water wednesday week weekend white window windows word words work workflow working
        wrong year yellow yesterday
        """;
}

internal static class AutoReplacementDefaults
{
    public const int Version = 4;

    private const string LatinKeys = "`qwertyuiop[]asdfghjkl;'zxcvbnm,./";
    private const string CyrillicKeys = "ёйцукенгшщзхъфывапролджэячсмитьбю.";

    private static readonly string[] RussianWords =
    [
        "привет", "пока", "спасибо", "пожалуйста", "да", "нет", "как", "что", "это",
        "меня", "тебя", "тест", "текст", "код", "проект", "работа", "файл", "папка",
        "пароль", "логин", "настройки", "ошибка", "исправить", "сделать", "отправить",
        "сообщение", "документ", "таблица", "встреча", "задача", "список", "данные",
        "сервер", "клиент", "браузер", "страница", "кнопка", "форма", "поиск", "ответ",
        "вопрос", "пример", "команда", "сборка", "приложение", "раскладка", "русский",
        "английский", "система", "слово", "замена", "звук", "назад", "вперед", "отмена",
        "готово", "открыть", "закрыть", "сохранить", "удалить", "обновить", "скопировать",
        "вставить", "адрес", "телефон", "номер", "город", "москва", "россия", "время",
        "день", "ночь", "утро", "вечер", "хорошо", "плохо", "важно", "срочно", "проверка",
        "решение", "проблема", "версия", "релиз", "коммит", "ветка", "репозиторий",
        "программа", "утилита", "пользователь", "профиль", "запуск", "автозагрузка",
        "скачать", "установить", "установка", "импорт", "экспорт", "горячие", "клавиши",
        "клавиатура", "выделение", "буфер", "обмен", "копия", "подсказка", "инструкция",
        "помощь", "раздел", "вкладка", "путь", "локально", "параметр", "проверить",
        "собрать", "выпустить", "опубликовать", "скачивание", "фоновая", "быстро",
        "медленно", "работает", "запущено", "установлено", "доступно", "найдено",
        "ссылка", "понял", "давай", "нормально", "сейчас", "потом", "после", "перед",
        "новый", "старый", "общий",
        "квартира", "комната", "кухня", "коридор", "ванная", "туалет", "дверь",
        "стена", "потолок", "стол", "стул", "шкаф", "диван", "кровать", "лампа",
        "молоко", "магазин", "улица", "машина", "поезд", "такси", "деньги",
        "карта", "заказ", "товар", "доставка", "звонок", "контакт", "фамилия",
        "семья", "друзья", "ребенок", "школа", "офис", "склад", "написать",
        "получить", "почему", "когда", "откуда", "который", "которая", "которые",
        "правильно", "неправильно", "дальше", "лучше", "главное", "обычный", "частый",
    ];

    private static readonly string[] EnglishWords =
    [
        "hello", "hi", "thanks", "thank", "please", "yes", "no", "this", "that", "what",
        "when", "where", "why", "work", "project", "code", "test", "text", "window",
        "site", "email", "file", "folder", "password", "login", "settings", "error",
        "fix", "make", "send", "message", "document", "table", "calendar", "meeting",
        "call", "task", "list", "data", "server", "client", "browser", "page", "button",
        "form", "search", "answer", "question", "example", "command", "build", "application",
        "app", "switcher", "layout", "russian", "english", "system", "auto", "word", "words",
        "replace", "sound", "back", "forward", "undo", "ready", "start", "close", "open",
        "save", "delete", "update", "copy", "paste", "admin", "address", "phone", "number",
        "city", "time", "day", "night", "morning", "evening", "good", "bad", "important",
        "urgent", "check", "solution", "problem", "version", "release", "commit", "branch",
        "repository", "user", "name", "value", "key", "token", "api", "my", "me", "we",
        "us", "it", "is", "am", "in", "on", "of", "to", "as", "at", "if", "do", "go",
        "you", "not", "and", "but", "can", "may", "github", "windows", "keyboard", "shortcut",
        "hotkey", "design", "program", "utility", "profile", "startup", "install", "installer",
        "portable", "download", "upload", "import", "export", "json", "background", "silent",
        "notification", "tray", "menu", "dialog", "selection", "clipboard", "configuration",
        "config", "help", "hint", "guide", "first", "last", "new", "old", "current", "latest",
        "available", "found", "path", "link", "normal", "now", "later", "before", "after", "next",
        "room", "house", "kitchen", "corridor", "bathroom", "toilet", "door", "wall",
        "floor", "ceiling", "chair", "desk", "lamp", "light", "water", "milk", "coffee",
        "food", "shop", "store", "street", "train", "taxi", "money", "order", "price",
        "product", "delivery", "pickup", "contact", "family", "friend", "children",
        "school", "office", "warehouse", "write", "typing", "wrong", "correct", "better",
        "worse", "common",
    ];

    public static List<AutoReplacementRule> Create()
    {
        var rules = new List<AutoReplacementRule>();
        foreach (var word in RussianWords.Concat(BuiltInWordBase.RussianWords))
        {
            AddRule(rules, ConvertWithMap(word, CyrillicKeys, LatinKeys), word);
        }

        foreach (var word in EnglishWords.Concat(BuiltInWordBase.EnglishWords))
        {
            AddRule(rules, ConvertWithMap(word, LatinKeys, CyrillicKeys), word);
        }

        return AutoReplacementRule.Normalize(rules);
    }

    public static void MergeInto(List<AutoReplacementRule> rules)
    {
        var existing = new HashSet<string>(rules.Select(rule => rule.Original), StringComparer.OrdinalIgnoreCase);
        foreach (var rule in Create())
        {
            if (existing.Add(rule.Original))
            {
                rules.Add(rule);
            }
        }
    }

    private static void AddRule(List<AutoReplacementRule> rules, string original, string corrected)
    {
        if (string.Equals(original, corrected, StringComparison.OrdinalIgnoreCase)
            || !AutoReplacementRule.IsValidText(original)
            || !AutoReplacementRule.IsValidText(corrected))
        {
            return;
        }

        rules.Add(new AutoReplacementRule
        {
            Original = original,
            Corrected = corrected,
            Enabled = true,
            Learned = false,
            CreatedAt = DateTime.Now,
        });
    }

    private static string ConvertWithMap(string text, string source, string target)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            var lower = char.ToLowerInvariant(ch);
            var index = source.IndexOf(lower, StringComparison.Ordinal);
            if (index < 0)
            {
                builder.Append(ch);
                continue;
            }

            var converted = target[index];
            builder.Append(char.IsUpper(ch) ? char.ToUpperInvariant(converted) : converted);
        }

        return builder.ToString();
    }
}
