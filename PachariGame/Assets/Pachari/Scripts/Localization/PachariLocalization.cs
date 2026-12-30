using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

namespace Pachari.Localization
{
    /// <summary>Locale choices and UI copy shared by the project setup tool and runtime.</summary>
    public static class PachariLocalizationContent
    {
        public static readonly (string Code, string NativeName, string FontName)[] Languages =
        {
            ("en", "English", ""), ("zh-Hans", "简体中文", "Microsoft YaHei"),
            ("ru", "Русский", ""), ("es-ES", "Español", ""), ("pt-BR", "Português (Brasil)", ""),
            ("de", "Deutsch", ""), ("ja", "日本語", "Yu Gothic UI"), ("fr", "Français", ""),
            ("pl", "Polski", ""), ("ko", "한국어", "Malgun Gothic")
        };

        // Each row is a stable localization key followed by values in Languages order.
        public static readonly (string Key, string[] Values)[] Rows =
        {
            ("settings.title", new[] { "SETTINGS", "设置", "НАСТРОЙКИ", "AJUSTES", "CONFIGURAÇÕES", "EINSTELLUNGEN", "設定", "PARAMÈTRES", "USTAWIENIA", "설정" }),
            ("settings.audio", new[] { "AUDIO", "音频", "ЗВУК", "AUDIO", "ÁUDIO", "AUDIO", "オーディオ", "AUDIO", "DŹWIĘK", "오디오" }),
            ("settings.master", new[] { "Master", "主音量", "Общая громкость", "Maestro", "Geral", "Gesamtlautstärke", "マスター", "Général", "Główna", "마스터" }),
            ("settings.music", new[] { "Music", "音乐", "Музыка", "Música", "Música", "Musik", "音楽", "Musique", "Muzyka", "음악" }),
            ("settings.effects", new[] { "Effects", "音效", "Эффекты", "Efectos", "Efeitos", "Effekte", "効果音", "Effets", "Efekty", "효과음" }),
            ("settings.ui_sounds", new[] { "Buttons", "界面音效", "Звуки интерфейса", "Sonidos de interfaz", "Sons da interface", "UI-Klänge", "UIサウンド", "Sons de l’interface", "Dźwięki interfejsu", "UI 사운드" }),
            ("settings.on", new[] { "On", "开", "Вкл.", "Sí", "Ligado", "Ein", "オン", "Activé", "Wł.", "켜짐" }),
            ("settings.off", new[] { "Off", "关", "Выкл.", "No", "Desligado", "Aus", "オフ", "Désactivé", "Wył.", "꺼짐" }),
            ("settings.mute_all", new[] { "Mute all audio", "静音所有音频", "Отключить весь звук", "Silenciar todo", "Silenciar tudo", "Gesamten Ton stummschalten", "すべてミュート", "Tout couper", "Wycisz cały dźwięk", "모든 소리 끄기" }),
            ("settings.display", new[] { "DISPLAY", "显示", "ЭКРАН", "PANTALLA", "TELA", "ANZEIGE", "画面", "AFFICHAGE", "EKRAN", "디스플레이" }),
            ("settings.resolution", new[] { "Resolution", "分辨率", "Разрешение", "Resolución", "Resolução", "Auflösung", "解像度", "Résolution", "Rozdzielczość", "해상도" }),
            ("settings.display_mode", new[] { "Display mode", "显示模式", "Режим экрана", "Modo de pantalla", "Modo de exibição", "Anzeigemodus", "表示モード", "Mode d’affichage", "Tryb wyświetlania", "화면 모드" }),
            ("settings.exclusive", new[] { "Fullscreen", "全屏", "Полный экран", "Pantalla completa", "Tela cheia", "Vollbild", "全画面", "Plein écran", "Pełny ekran", "전체 화면" }),
            ("settings.borderless", new[] { "Borderless fullscreen", "无边框全屏", "Безрамочный экран", "Pantalla completa sin bordes", "Tela cheia sem bordas", "Randloses Vollbild", "ボーダーレス全画面", "Plein écran sans bordure", "Pełny ekran bez ramek", "테두리 없는 전체 화면" }),
            ("settings.windowed", new[] { "Windowed", "窗口", "Оконный", "Ventana", "Janela", "Fenster", "ウィンドウ", "Fenêtré", "Okno", "창 모드" }),
            ("settings.quality", new[] { "Quality", "画质", "Качество", "Calidad", "Qualidade", "Qualität", "画質", "Qualité", "Jakość", "품질" }),
            ("settings.frame_rate", new[] { "Frame cap", "帧率上限", "Ограничение кадров", "Límite de FPS", "Limite de FPS", "Bildratenlimit", "フレーム上限", "Limite d’images", "Limit klatek", "프레임 제한" }),
            ("settings.vsync", new[] { "Vertical sync", "垂直同步", "Вертикальная синхронизация", "Sincronización vertical", "Sincronização vertical", "Vertikale Synchronisation", "垂直同期", "Synchronisation verticale", "Synchronizacja pionowa", "수직 동기화" }),
            ("settings.interface", new[] { "INTERFACE", "界面", "ИНТЕРФЕЙС", "INTERFAZ", "INTERFACE", "OBERFLÄCHE", "インターフェース", "INTERFACE", "INTERFEJS", "인터페이스" }),
            ("settings.ui_scale", new[] { "Text and button size", "界面缩放", "Масштаб интерфейса", "Escala de interfaz", "Escala da interface", "UI-Skalierung", "UIスケール", "Échelle de l’interface", "Skala interfejsu", "UI 크기" }),
            ("settings.compact_numbers", new[] { "Compact large numbers", "缩写大数字", "Сокращать большие числа", "Abreviar números grandes", "Abreviar números grandes", "Große Zahlen kürzen", "大きな数を省略", "Abréger les grands nombres", "Skracaj duże liczby", "큰 숫자 줄여 보기" }),
            ("settings.background_motion", new[] { "Background motion", "背景动态效果", "Движение фона", "Movimiento del fondo", "Movimento do fundo", "Hintergrundbewegung", "背景の動き", "Mouvement d’arrière-plan", "Ruch tła", "배경 움직임" }),
            ("settings.action_animations", new[] { "Combat animations", "战斗动画", "Анимация боя", "Animaciones de combate", "Animações de combate", "Kampfanimationen", "戦闘アニメーション", "Animations de combat", "Animacje walki", "전투 애니메이션" }),
            ("settings.item_notifications", new[] { "Item notifications", "物品提示", "Уведомления о предметах", "Avisos de objetos", "Notificações de itens", "Gegenstandsmeldungen", "アイテム通知", "Notifications d’objets", "Powiadomienia o przedmiotach", "아이템 알림" }),
            ("settings.language", new[] { "LANGUAGE", "语言", "ЯЗЫК", "IDIOMA", "IDIOMA", "SPRACHE", "言語", "LANGUE", "JĘZYK", "언어" }),
            ("language.choose", new[] { "CHOOSE YOUR LANGUAGE", "选择语言", "ВЫБЕРИТЕ ЯЗЫК", "ELIGE TU IDIOMA", "ESCOLHA SEU IDIOMA", "SPRACHE WÄHLEN", "言語を選択", "CHOISISSEZ VOTRE LANGUE", "WYBIERZ JĘZYK", "언어 선택" }),
            ("language.change_later", new[] { "You can change this later in Settings.", "之后可在设置中更改。", "Позже язык можно изменить в настройках.", "Puedes cambiarlo después en Ajustes.", "Você pode mudar isso depois em Configurações.", "Du kannst dies später in den Einstellungen ändern.", "あとで設定から変更できます。", "Vous pourrez le modifier dans les paramètres.", "Możesz zmienić to później w Ustawieniach.", "나중에 설정에서 변경할 수 있습니다." }),
            ("language.continue", new[] { "Continue", "继续", "Продолжить", "Continuar", "Continuar", "Weiter", "続ける", "Continuer", "Dalej", "계속" }),
            ("button.settings", new[] { "Settings", "设置", "Настройки", "Ajustes", "Configurações", "Einstellungen", "設定", "Paramètres", "Ustawienia", "설정" }),
            ("button.mastery", new[] { "Mastery", "精通", "Мастерство", "Maestría", "Maestria", "Meisterschaft", "熟練", "Maîtrise", "Mistrzostwo", "숙련" }),
            ("event.surge", new[] { "Skill Surge", "技能涌流", "Всплеск навыка", "Impulso de habilidad", "Surto de habilidade", "Fähigkeitsschub", "スキル急上昇", "Élan de compétence", "Zryw umiejętności", "기술 급증" }),
            ("skill.woodcutting", new[] { "Woodcutting", "伐木", "Рубка деревьев", "Tala", "Corte de madeira", "Holzfällerei", "木こり", "Bûcheronnage", "Drwalnictwo", "벌목" }),
            ("skill.mining", new[] { "Mining", "采矿", "Горное дело", "Minería", "Mineração", "Bergbau", "採掘", "Minage", "Górnictwo", "채광" }),
            ("skill.fishing", new[] { "Fishing", "钓鱼", "Рыбалка", "Pesca", "Pesca", "Angeln", "釣り", "Pêche", "Wędkarstwo", "낚시" }),
            ("skill.farming", new[] { "Farming", "耕种", "Фермерство", "Agricultura", "Agricultura", "Landwirtschaft", "農業", "Agriculture", "Rolnictwo", "농사" }),
            ("skill.cooking", new[] { "Cooking", "烹饪", "Кулинария", "Cocina", "Culinária", "Kochen", "料理", "Cuisine", "Gotowanie", "요리" }),
            ("skill.smithing", new[] { "Smithing", "锻造", "Кузнечное дело", "Herrería", "Ferraria", "Schmieden", "鍛冶", "Forge", "Kowalstwo", "대장기술" }),
            ("skill.woodworking", new[] { "Woodworking", "木工", "Обработка дерева", "Carpintería", "Marcenaria", "Holzverarbeitung", "木工", "Travail du bois", "Stolarstwo", "목공" }),
            ("skill.leatherworking", new[] { "Leatherworking", "皮革加工", "Кожевничество", "Curtiduría", "Curtume", "Lederverarbeitung", "革細工", "Travail du cuir", "Garbarstwo", "가죽 세공" }),
            ("skill.weaving", new[] { "Weaving", "织造", "Ткачество", "Tejeduría", "Tecelagem", "Weberei", "機織り", "Tissage", "Tkactwo", "직조" }),
            ("skill.runecarving", new[] { "Runecarving", "符文雕刻", "Резьба рун", "Tallado de runas", "Entalhe de runas", "Runenschnitzerei", "ルーン彫刻", "Gravure de runes", "Rzeźbienie run", "룬 조각" }),
            ("skill.alchemy", new[] { "Alchemy", "炼金术", "Алхимия", "Alquimia", "Alquimia", "Alchemie", "錬金術", "Alchimie", "Alchemia", "연금술" }),
            ("skill.herbalism", new[] { "Herbalism", "草药学", "Травничество", "Herboristería", "Herbalismo", "Kräuterkunde", "薬草学", "Herboristerie", "Zielarstwo", "약초학" }),
            ("skill.hunting", new[] { "Hunting", "狩猎", "Охота", "Caza", "Caça", "Jagd", "狩猟", "Chasse", "Łowiectwo", "사냥" }),
            ("skill.melee", new[] { "Knight", "骑士", "Рыцарь", "Caballero", "Cavaleiro", "Ritter", "騎士", "Chevalier", "Rycerz", "기사" }),
            ("skill.ranged", new[] { "Ranger", "游侠", "Следопыт", "Explorador", "Patrulheiro", "Waldläufer", "レンジャー", "Rôdeur", "Łowca", "레인저" }),
            ("skill.magic", new[] { "Mage", "法师", "Маг", "Mago", "Mago", "Magier", "魔術師", "Mage", "Mag", "마법사" }),
            ("skill.defence", new[] { "Defense", "防御", "Защита", "Defensa", "Defesa", "Verteidigung", "防御", "Défense", "Obrona", "방어" })
        };
    }

    /// <summary>Small runtime bridge to Unity Localization. Missing entries safely return English.</summary>
    public static class PachariLocalization
    {
        public const string TableName = "Pachari UI";
        private static readonly Dictionary<string, string> English = BuildEnglishFallback();
        private static readonly Dictionary<string, string> Current = new(StringComparer.Ordinal);
        private static readonly Dictionary<Label, (string key, string fallback)> BoundLabels = new();
        private static Locale currentLocale;
        private static Font localeFont;
        private static bool initialized;
        private static int loadVersion;

        public static event Action LocaleChanged;

        public static string Get(string key, string fallback = null)
        {
            if (!string.IsNullOrEmpty(key) && Current.TryGetValue(key, out string translated) && !string.IsNullOrWhiteSpace(translated))
                return translated;
            if (!string.IsNullOrEmpty(key) && English.TryGetValue(key, out string english)) return english;
            return fallback ?? key ?? string.Empty;
        }

        public static string LanguageName(string code)
        {
            foreach (var language in PachariLocalizationContent.Languages)
                if (string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase)) return language.NativeName;
            return PachariLocalizationContent.Languages[0].NativeName;
        }

        public static string CodeForLanguageName(string nativeName)
        {
            foreach (var language in PachariLocalizationContent.Languages)
                if (language.NativeName == nativeName) return language.Code;
            return "en";
        }

        public static void BindLabel(Label label, string key, string englishFallback)
        {
            if (label == null) return;
            BoundLabels[label] = (key, englishFallback);
            label.text = Get(key, englishFallback);
        }

        public static void ClearLabels() => BoundLabels.Clear();

        public static void Initialize()
        {
            if (!LocalizationSettings.HasSettings)
            {
                LocaleChanged?.Invoke();
                return;
            }
            if (initialized) return;
            initialized = true;
            LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
            var operation = LocalizationSettings.InitializationOperation;
            if (operation.IsDone) ApplySavedLocale();
            else operation.Completed += _ => ApplySavedLocale();
        }

        public static void SelectLocale(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) code = "en";
            Game.GameSettings.Language = code;
            Game.GameSettings.HasSelectedLanguage = true;
            PlayerPrefs.Save();
            Initialize();
            if (!LocalizationSettings.HasSettings) return;
            if (LocalizationSettings.InitializationOperation.IsDone) SetLocale(code);
            else LocalizationSettings.InitializationOperation.Completed += _ => SetLocale(code);
        }

        /// <summary>The styles use the game's own letters (UI/Fonts) only inside an element with this class.</summary>
        public const string GameFontsClass = "game-fonts";

        // The game's own letters cover these languages. The others keep a font of the computer, so no text shows boxes.
        private static readonly string[] GameFontLanguages = { "en", "es-ES", "pt-BR", "de", "fr" };

        public static bool UsesGameFonts(string code) => GameFontLanguages.Contains(code, StringComparer.OrdinalIgnoreCase);

        public static void ApplyFont(VisualElement root)
        {
            if (root == null) return;
            string code = currentLocale != null ? currentLocale.Identifier.Code : Game.GameSettings.Language;
            string fontName = null;
            foreach (var language in PachariLocalizationContent.Languages)
                if (string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase)) { fontName = language.FontName; break; }
            root.EnableInClassList(GameFontsClass, fontName == null || UsesGameFonts(code));
            root.style.unityFont = StyleKeyword.Null;
            if (string.IsNullOrEmpty(fontName)) return;
            try
            {
                var installed = Font.GetOSInstalledFontNames();
                string resolved = installed.FirstOrDefault(name => string.Equals(name, fontName, StringComparison.OrdinalIgnoreCase));
                if (resolved == null && code == "ja")
                    resolved = installed.FirstOrDefault(name => name.IndexOf("Gothic", StringComparison.OrdinalIgnoreCase) >= 0);
                if (resolved == null) return; // keep the existing UI font if this machine has no matching CJK face
                localeFont = Font.CreateDynamicFontFromOSFont(resolved, 16);
                if (localeFont != null) root.style.unityFont = localeFont;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not load the installed {code} UI font: {exception.Message}");
            }
        }

        private static void SetLocale(string code)
        {
            var locale = LocalizationSettings.AvailableLocales?.Locales?
                .FirstOrDefault(candidate => string.Equals(candidate.Identifier.Code, code, StringComparison.OrdinalIgnoreCase));
            if (locale == null)
                locale = LocalizationSettings.AvailableLocales?.Locales?
                    .FirstOrDefault(candidate => candidate.Identifier.Code == "en");
            if (locale == null) return;
            if (LocalizationSettings.SelectedLocale != locale) LocalizationSettings.SelectedLocale = locale;
            else OnSelectedLocaleChanged(locale);
        }

        private static void OnSelectedLocaleChanged(Locale locale)
        {
            currentLocale = locale;
            Current.Clear();
            foreach (var pair in English) Current[pair.Key] = pair.Value;
            RefreshBoundLabels();
            LocaleChanged?.Invoke();
            LoadLocaleTable(locale);
        }

        private static void LoadLocaleTable(Locale locale)
        {
            if (locale == null || !LocalizationSettings.HasSettings) return;
            int version = ++loadVersion;
            var operation = LocalizationSettings.StringDatabase.GetTableAsync(TableName, locale);
            operation.Completed += handle =>
            {
                if (version != loadVersion || handle.Status != UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded || handle.Result == null)
                    return;
                foreach (var key in handle.Result.SharedData.Entries)
                {
                    var entry = handle.Result.GetEntry(key.Id);
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.Value)) Current[key.Key] = entry.Value;
                }
                RefreshBoundLabels();
                LocaleChanged?.Invoke();
            };
        }

        private static void ApplySavedLocale()
        {
            string code = Game.GameSettings.HasSelectedLanguage ? Game.GameSettings.Language : "en";
            SetLocale(code);
        }

        private static void RefreshBoundLabels()
        {
            foreach (var pair in BoundLabels)
                if (pair.Key != null) pair.Key.text = Get(pair.Value.key, pair.Value.fallback);
        }

        private static Dictionary<string, string> BuildEnglishFallback()
        {
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in PachariLocalizationContent.Rows)
                if (row.Values.Length > 0) entries[row.Key] = row.Values[0];
            return entries;
        }
    }
}
