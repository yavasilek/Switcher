namespace Switcher;

internal static class TextHeuristics
{
    private static readonly Dictionary<char, char> LatinToCyrillic = BuildLatinToCyrillic();
    private static readonly Dictionary<char, char> CyrillicToLatin = LatinToCyrillic.ToDictionary(pair => pair.Value, pair => pair.Key);
    private static readonly HashSet<char> LatinLayoutExtraWordChars = new([',', '<', ';', ':', '\'', '"', '[', '{', ']', '}', '`', '~']);

    private static readonly HashSet<string> RussianWords = new(BuiltInWordBase.RussianWords, StringComparer.OrdinalIgnoreCase)
    {
        "привет", "пока", "спасибо", "пожалуйста", "да", "нет", "как", "что", "это", "этот",
        "эта", "эти", "там", "тут", "здесь", "меня", "тебя", "если", "или", "для",
        "без", "при", "про", "надо", "нужно", "можно", "будет", "было", "есть", "сегодня",
        "завтра", "вчера", "работа", "проект", "код", "тест", "текст", "окно", "сайт", "почта",
        "файл", "папка", "пароль", "логин", "настройка", "настройки", "ошибка", "исправить",
        "сделать", "отправить", "сообщение", "документ", "таблица", "календарь", "встреча",
        "созвон", "письмо", "задача", "список", "данные", "сервер", "клиент", "браузер",
        "страница", "кнопка", "форма", "поиск", "ответ", "вопрос", "пример", "команда",
        "сборка", "приложение", "переключатель", "раскладка", "русский", "английский",
        "система", "авто", "автоматически", "слово", "слова", "замена", "звук", "назад",
        "вперед", "отмена", "готово", "начать", "закрыть", "открыть", "сохранить", "удалить",
        "обновить", "скопировать", "вставить", "директор", "менеджер", "админ", "адрес",
        "телефон", "номер", "город", "москва", "россия", "время", "день", "ночь", "утро",
        "вечер", "хорошо", "плохо", "важно", "срочно", "проверка", "решение", "проблема",
        "версия", "релиз", "коммит", "ветка", "репозиторий", "программа", "утилита",
        "пользователь", "пользователи", "профиль", "запуск", "автозагрузка", "обновление",
        "скачать", "установить", "установка", "импорт", "экспорт", "горячие", "клавиши",
        "клавиатура", "выделение", "буфер", "обмен", "копия", "ошибки", "исправление",
        "подсказка", "инструкция", "помощь", "раздел", "вкладка", "справка", "путь",
        "локально", "локальный", "параметр", "параметры", "проверить", "собрать",
        "выпустить", "опубликовать", "скачивание", "фоновая", "фон", "тихо", "быстро",
        "медленно", "работает", "запущено", "установлено", "доступно", "найдено",
        "ссылка", "окей", "понял", "давай", "нормально", "класс", "супер", "сейчас",
        "потом", "после", "перед", "первый", "последний", "новый", "старый", "общий",
        "дом", "квартира", "комната", "кухня", "коридор", "ванная", "туалет", "дверь",
        "стена", "пол", "потолок", "стол", "стул", "шкаф", "диван", "кровать", "лампа",
        "свет", "вода", "молоко", "чай", "кофе", "еда", "магазин", "улица", "машина",
        "поезд", "такси", "ключ", "сумка", "деньги", "карта", "чек", "заказ", "цена",
        "товар", "доставка", "самовывоз", "звонок", "контакт", "имя", "фамилия",
        "семья", "друг", "друзья", "ребенок", "дети", "школа", "офис", "склад",
        "пишу", "пишешь", "написать", "написал", "получить", "получил", "почему",
        "когда", "куда", "откуда", "который", "которая", "которые", "правильно",
        "неправильно", "дальше", "лучше", "хуже", "главное", "обычный", "частый",
    };

    private static readonly HashSet<string> EnglishWords = new(BuiltInWordBase.EnglishWords, StringComparer.OrdinalIgnoreCase)
    {
        "hello", "thanks", "thank", "please", "yes", "no", "the", "this", "that", "there",
        "here", "what", "when", "where", "why", "with", "without", "for", "from", "about",
        "into", "will", "would", "could", "should", "work", "project", "code", "test", "text",
        "window", "site", "email", "file", "folder", "password", "login", "settings", "error",
        "fix", "make", "send", "message", "document", "table", "calendar", "meeting", "call",
        "letter", "task", "list", "data", "server", "client", "browser", "page", "button",
        "form", "search", "answer", "question", "example", "command", "build", "application",
        "app", "switcher", "layout", "russian", "english", "system", "auto", "automatic",
        "word", "words", "replace", "sound", "back", "forward", "undo", "ready", "start",
        "close", "open", "save", "delete", "update", "copy", "paste", "admin", "address",
        "phone", "number", "city", "time", "day", "night", "morning", "evening", "good",
        "bad", "important", "urgent", "check", "solution", "problem", "version", "release",
        "commit", "branch", "repository", "user", "name", "value", "key", "token", "api",
        "my", "me", "we", "us", "it", "is", "am", "hi", "in", "on", "of", "to", "as", "at",
        "if", "do", "go", "he", "she", "you", "not", "and", "but", "can", "may",
        "github", "windows", "keyboard", "shortcut", "hotkey", "design", "program",
        "utility", "profile", "startup", "autostart", "install", "installer", "portable",
        "download", "upload", "import", "export", "json", "background", "silent",
        "notification", "tray", "menu", "dialog", "selection", "clipboard", "copy",
        "versioning", "publish", "artifact", "workflow", "action", "local", "global",
        "parameter", "option", "check", "compile", "create", "read", "write", "edit",
        "settings", "configuration", "config", "help", "hint", "guide", "first", "last",
        "new", "old", "current", "latest", "available", "found", "path", "link",
        "normal", "class", "super", "now", "later", "before", "after", "next",
        "room", "house", "home", "kitchen", "corridor", "bathroom", "toilet", "door",
        "wall", "floor", "ceiling", "chair", "desk", "lamp", "light", "water", "milk",
        "coffee", "tea", "food", "shop", "store", "street", "car", "train", "taxi",
        "money", "card", "order", "price", "product", "delivery", "pickup", "contact",
        "family", "friend", "children", "school", "office", "warehouse", "write",
        "typing", "typed", "wrong", "correct", "better", "worse", "main", "common",
    };

    private static readonly string[] RussianFragments =
    [
        "пр", "ст", "но", "то", "на", "ен", "ов", "ни", "ра", "ко", "по", "ре", "ть",
        "ор", "ро", "ри", "ид", "до", "ом", "мо", "ол", "ло", "ок", "ва", "ал", "ел",
        "ла", "ит", "ся", "де", "ле", "ка", "ки", "за", "да", "вы", "ый", "ой",
        "ого", "его", "ать", "ить", "ный", "ая", "ое", "ые", "ение", "ция",
    ];

    private static readonly string[] EnglishFragments =
    [
        "th", "he", "in", "er", "an", "re", "on", "at", "en", "nd", "st", "es", "or",
        "te", "co", "ro", "ri", "id", "do", "ra", "al", "le", "el", "ve", "se", "ar",
        "ow", "ou", "ch", "sh", "ck", "om", "ing", "ion", "tion", "ed", "ly", "ent",
        "ment", "ous", "pro", "com", "ver", "der",
    ];

    public static bool TryAutoCorrect(string word, AppSettings settings, out CorrectionResult correction)
    {
        return TryAutoCorrect(word, settings, out correction, out _);
    }

    public static bool TryAutoCorrect(string word, AppSettings settings, out CorrectionResult correction, out string reason)
    {
        correction = default!;
        reason = "";
        if (IsNeverCorrectWord(word, settings))
        {
            reason = "слово в списке 'никогда не исправлять'";
            return false;
        }

        var rule = AutoReplacementRule.Find(settings.CustomAutoReplacements, word);
        if (rule is { Enabled: false })
        {
            reason = "точечная замена отключена";
            return false;
        }

        if (rule is not null && TryCreateAutoReplacementCorrection(word, rule.Corrected, out correction))
        {
            // Preserve the actual Shift/CapsLock pattern for ordinary keyboard mappings,
            // but never rewrite deliberately customized spellings.
            if (word != rule.Original && TryConvertAny(word, out var mapped)
                && string.Equals(mapped.Text, rule.Corrected, StringComparison.OrdinalIgnoreCase)
                && rule.Corrected.All(ch => !char.IsUpper(ch)))
            {
                correction = mapped;
            }

            reason = "точечная пользовательская замена";
            return true;
        }

        if (word.Length < 2)
        {
            reason = "слово короче 2 символов";
            return false;
        }

        if (!TryConvertAny(word, out var converted))
        {
            reason = "слово не состоит целиком из русских или английских букв";
            return false;
        }

        var targetRussian = converted.Direction == LayoutDirection.LatinToCyrillic;
        var sourceIsKnownWord = targetRussian
            ? IsKnownEnglishWord(word, settings)
            : IsKnownRussianWord(word, settings);
        if (sourceIsKnownWord)
        {
            reason = "исходное слово уже похоже на известное слово";
            return false;
        }

        var targetIsKnownWord = targetRussian
            ? IsKnownRussianWord(converted.Text, settings)
            : IsKnownEnglishWord(converted.Text, settings);

        var allowShortGuess = settings.AggressiveShortWords || settings.CorrectionProfile == CorrectionProfile.Bold;
        if (word.Length < 4 && !targetIsKnownWord && !allowShortGuess)
        {
            reason = $"короткое слово, цель не найдена в словаре, профиль {DisplayProfile(settings.CorrectionProfile)}";
            return false;
        }

        var thresholds = CorrectionThresholds.For(settings.CorrectionProfile);
        var sourceScore = ScoreWord(word, !targetRussian, out var sourceVowelRatio);
        var targetScore = ScoreWord(converted.Text, targetRussian, out _) + (targetIsKnownWord ? 30 : 0);
        if (targetIsKnownWord && targetScore - sourceScore >= thresholds.KnownWordDelta)
        {
            correction = converted;
            reason = $"цель есть в словаре, профиль {DisplayProfile(settings.CorrectionProfile)}, score {sourceScore}->{targetScore}";
            return true;
        }

        if (word.Length < 4
            && allowShortGuess
            && targetScore >= thresholds.ShortWordTargetScore
            && targetScore - sourceScore >= thresholds.ShortWordDelta)
        {
            correction = converted;
            reason = $"короткое слово разрешено профилем {DisplayProfile(settings.CorrectionProfile)}, score {sourceScore}->{targetScore}";
            return true;
        }

        if (word.Length >= 5
            && !targetIsKnownWord
            && (sourceScore <= -8 || (word.Length >= 6 && sourceScore <= 0 && sourceVowelRatio <= 0.16))
            && targetScore >= thresholds.LongUnknownTargetScore
            && targetScore - sourceScore >= thresholds.LongUnknownDelta)
        {
            correction = converted;
            reason = $"длинное слово похоже на набор в неверной раскладке, профиль {DisplayProfile(settings.CorrectionProfile)}, score {sourceScore}->{targetScore}";
            return true;
        }

        if (targetScore >= thresholds.TargetScore && targetScore - sourceScore >= thresholds.ScoreDelta)
        {
            correction = converted;
            reason = $"эвристика уверена, профиль {DisplayProfile(settings.CorrectionProfile)}, score {sourceScore}->{targetScore}";
            return true;
        }

        reason = $"недостаточная уверенность для профиля {DisplayProfile(settings.CorrectionProfile)}, score {sourceScore}->{targetScore}, цель известна: {targetIsKnownWord}";
        return false;
    }

    public static bool CanLearnAutoReplacement(string original, string corrected)
    {
        if (!TryCreateAutoReplacementCorrection(original, corrected, out _)
            || !TryConvertAny(original, out var converted))
        {
            return false;
        }

        return string.Equals(converted.Text, corrected, StringComparison.OrdinalIgnoreCase);
    }


    private static bool TryCreateAutoReplacementCorrection(string original, string corrected, out CorrectionResult correction)
    {
        correction = default!;
        original = original.Trim();
        corrected = corrected.Trim();
        if (!AutoReplacementRule.IsValidText(original)
            || !AutoReplacementRule.IsValidText(corrected)
            || string.Equals(original, corrected, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (CanConvertFromLatin(original) && corrected.All(IsCyrillic))
        {
            correction = new CorrectionResult(
                corrected,
                LayoutDirection.LatinToCyrillic,
                KeyboardLayout.English,
                KeyboardLayout.Russian);
            return true;
        }

        if (CanConvertFromCyrillic(original) && corrected.All(IsLatin))
        {
            correction = new CorrectionResult(
                corrected,
                LayoutDirection.CyrillicToLatin,
                KeyboardLayout.Russian,
                KeyboardLayout.English);
            return true;
        }

        return false;
    }

    public static bool TryConvertText(string text, out CorrectionResult correction)
    {
        correction = default!;
        var latin = false;
        var cyrillic = false;
        foreach (var ch in text)
        {
            latin |= IsLatin(ch);
            cyrillic |= IsCyrillic(ch);
            if (latin && cyrillic)
            {
                return false;
            }
        }

        if (latin)
        {
            correction = new CorrectionResult(
                ConvertWithMap(text, LatinToCyrillic, selection: true),
                LayoutDirection.LatinToCyrillic,
                KeyboardLayout.English,
                KeyboardLayout.Russian);
            return true;
        }

        if (cyrillic)
        {
            correction = new CorrectionResult(
                ConvertWithMap(text, CyrillicToLatin, selection: true),
                LayoutDirection.CyrillicToLatin,
                KeyboardLayout.Russian,
                KeyboardLayout.English);
            return true;
        }

        return false;
    }

    public static bool TryConvertAny(string word, out CorrectionResult correction)
    {
        correction = default!;
        if (CanConvertFromLatin(word))
        {
            correction = new CorrectionResult(
                ConvertWithMap(word, LatinToCyrillic),
                LayoutDirection.LatinToCyrillic,
                KeyboardLayout.English,
                KeyboardLayout.Russian);
            return true;
        }

        if (CanConvertFromCyrillic(word))
        {
            correction = new CorrectionResult(
                ConvertWithMap(word, CyrillicToLatin),
                LayoutDirection.CyrillicToLatin,
                KeyboardLayout.Russian,
                KeyboardLayout.English);
            return true;
        }

        return false;
    }

    public static bool CanConvert(string word)
    {
        return CanConvertFromLatin(word) || CanConvertFromCyrillic(word);
    }

    public static bool IsWordChar(char ch)
    {
        return IsLatinLayoutWordChar(ch) || IsCyrillicLayoutWordChar(ch);
    }

    public static bool IsDelimiter(char ch)
    {
        return char.IsWhiteSpace(ch)
            || ch is '.' or ',' or ';' or ':' or '!' or '?' or ')' or ']' or '}' or '"' or '\'';
    }

    private static int ScoreWord(string word, bool russian, out double vowelRatio)
    {
        var lower = word.ToLowerInvariant();
        var score = FragmentScore(lower, russian ? RussianFragments : EnglishFragments);
        var vowels = russian ? "аеёиоуыэюя" : "aeiouy";
        var vowelCount = 0;
        foreach (var ch in lower)
        {
            if (vowels.Contains(ch))
            {
                vowelCount++;
            }
        }

        vowelRatio = (double)vowelCount / lower.Length;
        if (vowelCount == 0)
        {
            score -= lower.Length >= 5 ? 14 : 4;
        }
        else if (vowelRatio is > 0.18 and < 0.7)
        {
            score += 4;
        }

        if (russian && (lower.Contains("йй") || lower.Contains("щщ") || lower.Contains("ъъ")))
        {
            score -= 8;
        }
        else if (!russian && (lower.Contains("qq") || lower.Contains("ww") || lower.Contains("jj") || lower.Contains("zx")))
        {
            score -= 7;
        }

        return score;
    }

    private static int FragmentScore(string lower, string[] fragments)
    {
        var score = 0;
        foreach (var fragment in fragments)
        {
            if (lower.Contains(fragment, StringComparison.Ordinal))
            {
                score += fragment.Length >= 3 ? 4 : 2;
                if (score >= 14)
                {
                    return 14;
                }
            }
        }

        return score;
    }

    private static bool IsKnownRussianWord(string word, AppSettings settings)
    {
        return RussianWords.Contains(word) || settings.CustomRussianWords.Contains(word, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsKnownEnglishWord(string word, AppSettings settings)
    {
        return EnglishWords.Contains(word) || settings.CustomEnglishWords.Contains(word, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsNeverCorrectWord(string word, AppSettings settings)
    {
        return settings.CustomNeverCorrectWords.Contains(word, StringComparer.OrdinalIgnoreCase);
    }

    private static string DisplayProfile(CorrectionProfile profile)
    {
        return profile switch
        {
            CorrectionProfile.Careful => "Осторожный",
            CorrectionProfile.Bold => "Смелый",
            _ => "Обычный",
        };
    }

    private readonly record struct CorrectionThresholds(
        int KnownWordDelta,
        int ShortWordTargetScore,
        int ShortWordDelta,
        int LongUnknownTargetScore,
        int LongUnknownDelta,
        int TargetScore,
        int ScoreDelta)
    {
        public static CorrectionThresholds For(CorrectionProfile profile)
        {
            return profile switch
            {
                CorrectionProfile.Careful => new CorrectionThresholds(12, 14, 12, 18, 22, 28, 20),
                CorrectionProfile.Bold => new CorrectionThresholds(5, 8, 6, 12, 12, 18, 10),
                _ => new CorrectionThresholds(8, 10, 8, 14, 14, 22, 14),
            };
        }
    }

    private static string ConvertWithMap(string text, Dictionary<char, char> map, bool selection = false)
    {
        return string.Create(text.Length, (text, map, selection), static (result, state) =>
        {
            var (text, map, selection) = state;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (selection && !IsSelectionLetter(text, i, map == LatinToCyrillic))
                {
                    result[i] = ch;
                    continue;
                }

                result[i] = map.TryGetValue(ch, out var converted) ? converted : ch;
            }
        });
    }

    private static bool IsSelectionLetter(string text, int index, bool latin)
    {
        var ch = text[index];
        if (!latin)
        {
            return IsCyrillic(ch);
        }

        // Punctuation also shares keys with Russian letters. Preserve separators
        // at word boundaries, but convert keys within words and leading ",k..." (бл...).
        if (!IsLatinLayoutWordChar(ch))
        {
            return false;
        }

        if (ch is ',' or ';' or ':' or '"' or '\'' or ']' or '}'
            && (index + 1 == text.Length || char.IsWhiteSpace(text[index + 1])))
        {
            return false;
        }

        return ch is not ('"' or '\'') || (index > 0 && !char.IsWhiteSpace(text[index - 1]));
    }

    private static bool CanConvertFromLatin(string text)
    {
        return text.Length > 0 && text.All(IsLatinLayoutWordChar);
    }

    private static bool CanConvertFromCyrillic(string text)
    {
        return text.Length > 0 && text.All(IsCyrillicLayoutWordChar);
    }

    private static bool IsLatinLayoutWordChar(char ch)
    {
        return IsLatin(ch) || LatinLayoutExtraWordChars.Contains(ch);
    }

    private static bool IsCyrillicLayoutWordChar(char ch)
    {
        return IsCyrillic(ch)
            || (CyrillicToLatin.TryGetValue(ch, out var converted) && IsLatin(converted));
    }

    private static bool IsLatin(char ch)
    {
        return (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z');
    }

    private static bool IsCyrillic(char ch)
    {
        return (ch >= 'а' && ch <= 'я') || (ch >= 'А' && ch <= 'Я') || ch is 'ё' or 'Ё';
    }

    private static Dictionary<char, char> BuildLatinToCyrillic()
    {
        var map = new Dictionary<char, char>();
        AddPair(map, '`', 'ё');
        AddPair(map, 'q', 'й');
        AddPair(map, 'w', 'ц');
        AddPair(map, 'e', 'у');
        AddPair(map, 'r', 'к');
        AddPair(map, 't', 'е');
        AddPair(map, 'y', 'н');
        AddPair(map, 'u', 'г');
        AddPair(map, 'i', 'ш');
        AddPair(map, 'o', 'щ');
        AddPair(map, 'p', 'з');
        AddPair(map, '[', 'х');
        AddPair(map, ']', 'ъ');
        AddPair(map, 'a', 'ф');
        AddPair(map, 's', 'ы');
        AddPair(map, 'd', 'в');
        AddPair(map, 'f', 'а');
        AddPair(map, 'g', 'п');
        AddPair(map, 'h', 'р');
        AddPair(map, 'j', 'о');
        AddPair(map, 'k', 'л');
        AddPair(map, 'l', 'д');
        AddPair(map, ';', 'ж');
        AddPair(map, '\'', 'э');
        AddPair(map, 'z', 'я');
        AddPair(map, 'x', 'ч');
        AddPair(map, 'c', 'с');
        AddPair(map, 'v', 'м');
        AddPair(map, 'b', 'и');
        AddPair(map, 'n', 'т');
        AddPair(map, 'm', 'ь');
        AddPair(map, ',', 'б');
        AddPair(map, '.', 'ю');
        AddPair(map, '/', '.');
        AddPair(map, '~', 'Ё');
        AddPair(map, '{', 'Х');
        AddPair(map, '}', 'Ъ');
        AddPair(map, ':', 'Ж');
        AddPair(map, '"', 'Э');
        AddPair(map, '<', 'Б');
        AddPair(map, '>', 'Ю');
        AddPair(map, '?', ',');
        return map;
    }

    private static void AddPair(Dictionary<char, char> map, char latin, char cyrillic)
    {
        map[latin] = cyrillic;
        if (char.IsLetter(latin))
        {
            map[char.ToUpperInvariant(latin)] = char.ToUpperInvariant(cyrillic);
        }
    }
}
