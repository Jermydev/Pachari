using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// The pages, windows and settings of the game by name, so the search of the journal finds them as well as items and monsters.
    /// The screen knows how to open each one (MainScreenController.Pages).
    /// </summary>
    public static class GamePages
    {
        public sealed class Page
        {
            public readonly string Id, Name, Note;
            /// <summary>Other words a player may type for it.</summary>
            public readonly string Words;
            public Page(string id, string name, string note, string words) { Id = id; Name = name; Note = note; Words = words; }
        }

        public const string Setting = "setting.", People = "journal.people", TaskbarLevel = Setting + "settings-taskbar-level", MuteBehind = Setting + "settings-mute-behind", LargerText = Setting + "settings-larger-text", UiScale = Setting + "settings-ui-scale";

        public static readonly IReadOnlyList<Page> All = new[]
        {
            new Page("bank", "Bank", "Page", "items inventory storage sell slots"),
            new Page("camp", "Camp", "Page", "friends multiplayer online host invite fire together"),
            new Page("town", "Town", "Page", "buildings build"),
            new Page("quests", "Quests", "Page", "story missions"),
            new Page("shop", "Shop", "Page", "buy gold upgrades potions seeds"),
            new Page("party", "Party", "Page, to play with friends", "raids dungeons group friends"),
            new Page("requests", "Camp requests", "At your camp", "ask friends need materials give gift help board missing"),
            new Page("trophies", "Trophies", "At your camp", "show decorate banner post stump boss put up display"),
            new Page("friends", "Friends", "At your camp", "look inspect player card levels gear profile"),
            new Page("fight", "Combat", "Page", "fighting battle enemy weapon armor armour gear class knight ranger mage"),
            new Page("specials", "Special attacks", "Window, for fighting", "skills abilities specials powers slots charge heavy blow"),
            new Page("contracts", "Contracts", "On the notice board, in the town", "slayer jobs monster hunter garrick thorn marks hunt shop notice board"),
            new Page("journal.stories", "Stories", "In your journal", "story pages book lore wishes king queen beasts road crowns journal"),
            new Page(People, "People", "In your journal", "characters persons story wren bramble ashe ansel who background journal"),
            new Page("journal.sets", "Sets", "In your journal", "collection complete finish reward claim gold items missing journal"),
            new Page("journal.recipes", "Secret recipes", "In your journal", "hidden recipe craft find hint journal"),
            new Page("journal.map", "Treasure map", "In your journal", "dig riddle pieces chest treasure journal"),
            new Page("library", "Item library", "In the town", "items where from used for"),
            new Page("looks", "Outfits and dyes", "In the shop", "looks clothes skins colors cosmetics"),
            new Page("bankspace", "Bank space", "In the shop", "more slots bigger full"),
            new Page("bettergear", "Better gear in your bank", "Window, for every skill", "equip put on all best wear upgrade outfit found"),
            new Page("bonuses", "Bonuses", "Window, for the skill you look at", "xp speed yield double gear sets why faster"),
            new Page("mastery", "Mastery", "Window, for the skill you look at", "rewards milestones level goals choose bonus title dye level 10 20 25 30 40 50 60 70 75 85 99 next reward goal"),
            new Page("you", "You", "Levels, records, titles and achievements", "profile character me overview"),
            new Page("you.skills", "Skill levels", "On your own page", "total level completion xp progress"),
            new Page("you.items", "Items found", "On your own page", "collection sets records completion"),
            new Page("you.monsters", "Monster book", "On your own page", "kills enemies drops records"),
            new Page("you.pets", "Companions", "On your own page", "pets animals"),
            new Page("you.titles", "Titles", "On your own page", "name rank"),
            new Page("you.achievements", "Achievements", "On your own page", "goals trophies"),
            new Page("you.progress", "Progress charts", "On your own page", "graph bars per day xp gold hours best day history"),
            new Page("you.stats", "Statistics", "On your own page", "time played numbers records totals"),
            new Page("bounties", "Daily bounties", "On the Quest Board", "jobs today"),
            new Page("goals", "Goals", "Window", "pinned next what to do"),
            new Page("soldlately", "Sold lately", "Buy back what you sold", "buy back undo sale mistake return shop bank"),
            new Page("banktabs", "Your own bank tabs", "In the bank", "tab folder sort order group category move drag"),
            new Page("stopafter", "Stop after an amount", "Window, for the work that runs", "goal limit level count end automatically stop at target run again repeat dungeon"),
            new Page("news", "Notifications", "Window", "messages history log"),
            new Page("music", "Music player", "Window", "songs sound shuffle"),
            new Page("help", "Help", "Window", "how explain tips question tutorial"),
            new Page("settings", "Settings", "Window", "options menu"),
            new Page("keys", "Keyboard shortcuts", "Window", "keys controls buttons hotkeys"),
            new Page(Setting + "master-volume", "Volume", "Setting", "sound loud audio mute master"),
            new Page(Setting + "music-volume", "Music volume", "Setting", "sound loud audio mute"),
            new Page(Setting + "sfx-volume", "Sound effects", "Setting", "volume loud audio mute"),
            new Page(MuteBehind, "Mute when the game isn't in front", "Setting", "sound music audio quiet silent background focus minimize alt tab"),
            new Page(Setting + "settings-resolution", "Resolution", "Setting", "screen size display"),
            new Page(Setting + "settings-display-mode", "Full screen or window", "Setting", "fullscreen borderless display mode"),
            new Page(Setting + "settings-frame-rate", "Frame cap", "Setting", "fps speed power"),
            new Page(UiScale, "Text and button size", "Setting", "ui scale bigger smaller everything"),
            new Page(LargerText, "Larger text", "Setting", "font size letters read eyes accessibility bigger"),
            new Page(Setting + "settings-show-everything", "Show everything", "Setting", "calm quiet large cards numbers frames details simple old look"),
            new Page(Setting + "settings-screen-effects", "Screen effects", "Setting", "animations shake motion"),
            new Page(Setting + "settings-action-animation", "Combat animations", "Setting", "fighter swing motion movement"),
            new Page(Setting + "settings-fight-effects", "Fight effects", "Setting", "damage numbers animations"),
            new Page(Setting + "settings-random-events", "Random events", "Setting", "events off"),
            new Page(Setting + "settings-item-notifications", "Item notifications", "Setting", "popups messages boxes"),
            new Page(Setting + "settings-friend-moments", "Friends' big moments", "Setting", "golden messages camp level legendary off"),
            new Page(Setting + "settings-windows-messages", "Windows messages", "Setting", "notification toast popup background alert tell"),
            new Page(Setting + "settings-tutorials", "Tutorials", "Setting", "help tips popups first visit off"),
            new Page(TaskbarLevel, "Level on the taskbar icon", "Setting", "windows ring xp skill number"),
            new Page(Setting + "settings-language", "Language", "Setting", "english translate"),
        };

        /// <summary>False for a page of the story while it is off, and for a setting this computer or phone does not have.</summary>
        public static bool IsHere(Page page) => IsHere(page, OnPhone);

        // A tablet is not laid out as a phone, but has the same settings.
        private static bool OnPhone => UnityEngine.Application.isMobilePlatform || PhoneWords.On;

        /// <summary>The other words that lead to a page. A phone has no "Larger text", so whoever looks for that finds the size of everything.</summary>
        public static string WordsFor(Page page) => page.Id == UiScale && OnPhone ? page.Words + " font letters read eyes" : page.Words;

        internal static bool IsHere(Page page, bool phone) => page.Id switch
        {
            People => StorySwitch.IsOn, TaskbarLevel => !phone && Desk.WindowsDesk.Available, _ => !phone || !NotOnPhones.Contains(page.Id),
        };

        // The window, the keyboard and the letters, which are large on a phone anyway.
        private static readonly string[] NotOnPhones = { "keys", MuteBehind, LargerText, Setting + "settings-resolution", Setting + "settings-display-mode", Setting + "settings-windows-messages", Setting + "settings-show-everything" };

        public static Page Find(string id) => All.FirstOrDefault(p => p.Id == id);
    }
}
