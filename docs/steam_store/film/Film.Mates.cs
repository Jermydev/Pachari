// Test copy only. The pretend friends (see Film.Cast.cs). The kept copy is docs/steam_store/film/Film.Mates.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class Film
{
public static class Mates
{
    /// While recording, the camera gives them their time: one picture at a time, like the game.
    public static bool ByHand;
    public static void Step(float dt) { if (Net.Count == 0) return; foreach (var m in mates) m.Tick(dt); Deliver(); }
    class Lobby : ILobbyService
    {
        public ulong Id; public string Name_; public bool In;
        public LobbyState State => In ? LobbyState.InLobby : LobbyState.Idle;
        public string PlatformName => Name_; public string Status => In ? (IsHost ? "Hosting. Friends can join through Steam." : $"In {Net[0].Name_}'s camp.") : "Host a camp to play with Steam friends.";
        public bool IsHost => In && Net[0] == this;
        public IReadOnlyList<LobbyMember> Members => In ? Net.Select(l => new LobbyMember(l.Id, l.Name_, l == Net[0], l == this)).ToList() : new List<LobbyMember>();
        public event Action Changed; public event Action<ulong, string> MessageReceived;
        public void Host(string n) { } public void SetProfileName(string n) { if (n != Name_ && !string.IsNullOrEmpty(n)) { Name_ = n; RaiseAll(); } }
        public void Leave() { if (Id == 1 && In) Mates.Leave(); } public void OpenInviteDialog() { }
        public void SendToAll(string m) { foreach (var l in Net) if (l != this) Mail.Enqueue((Id, l.Id, m)); }
        public void SendTo(ulong id, string m) => Mail.Enqueue((Id, id, m));
        public void Raise() => Changed?.Invoke(); public void Get(ulong from, string m) => MessageReceived?.Invoke(from, m);
    }
    class Mate
    {
        public Lobby Lobby; public GameSession S; public CampSync Camp; public CampGoalSync Goals; public TownShareSync Town; public RaidSync Raid; public TradeSync Trade; public ChatSync Chat; public VersionSync Version; public RequestSync Requests;
        public bool AutoStyle = true; public string Skill = "woodcutting", Look = "", Title = "";
        public void Tick(float dt)
        {
            Camp.SetLocalTraining(Skill, Skill == "" ? 0 : S.Skills.GetLevel(Skill), S.CampStyle, S.Skills.GetLevel(S.CampStyle)); Camp.SetLocalLook(Look); Camp.SetLocalTitle(Title); Camp.Tick(dt);
            Goals.SetGoals(S.Goals); Goals.Tick(dt); Town.SetTown(S.Town); Town.Tick(dt); Version.Tick(dt);
            S.Raids.SaveNow ??= () => true; Raid.SetRaids(S.Raids); S.Raids.Tick(dt); Raid.Tick(dt); Trade.SetSession(S, Db); Trade.Tick(dt); Chat.Tick(dt); S.Requests.SaveNow ??= () => true; Requests.SetSession(S, Db); Requests.Tick(dt);
            if (AutoStyle && S.Raids.Fighter is { } f && S.Raids.FindBoss(S.Raids.Board.fight.boss)?.WeakStyle(S.Raids.Board.fight.phase) is { } weak && f.Style != weak) S.Raids.UseStyle(weak);
        }
    }
    static readonly List<Lobby> Net = new(); static readonly List<Mate> mates = new(); static readonly Queue<(ulong from, ulong to, string text)> Mail = new(); static double last;
    static GameManager GM => UnityEngine.Object.FindAnyObjectByType<GameManager>();
    static SkillDatabase Db => GM.Database;
    static void RaiseAll() { foreach (var l in Net.ToList()) l.Raise(); }
    static GameSession Friend(string name, string style, int level)
    {
        var s = GameSession.CreateNew(-1, name, DateTime.UtcNow, Db); int at = 0; int Level(string id) => id == style ? level : CombatSkills.Ids.Contains(id) ? System.Math.Max(1, level - 4) : System.Math.Max(5, level - 3 - (id.Length * 5 + level) % 14);
        foreach (var k in Db.Skills) if (k != null) s.Skills.SetXp(k.Id, XpTable.XpForLevel(Level(k.Id)) + 40 * at++);
        Dress(s, Level); foreach (var i in s.Inventory.Slots.ToList()) s.Inventory.Set(i, 100000);
        foreach (var area in Db.CombatAreas) foreach (var e in area.Enemies) if (e != null) RecordsOf(s)[e.Id] = 50; foreach (var d in Db.Dungeons) RecordsOf(s)[d.Id] = 50; s.Combat.Note("summit_map"); s.Combat.Note(LastAct.DungeonOpenRecord);
        s.Raids.UseStyle(style); return s;
    }
    public static void Leave() { foreach (var l in Net.ToList()) l.In = false; var all = Net.ToList(); Net.Clear(); foreach (var l in all) l.Raise(); mates.Clear(); Mail.Clear(); EditorApplication.update -= Tick; }
    static void Tick() { if (ByHand) { last = EditorApplication.timeSinceStartup; return; } if (!Application.isPlaying) { EditorApplication.update -= Tick; return; } float dt = (float)Math.Min(1, EditorApplication.timeSinceStartup - last); last = EditorApplication.timeSinceStartup; foreach (var m in mates) m.Tick(dt); Deliver(); }
    static void Deliver() { for (int i = 0; i < 500 && Mail.Count > 0; i++) { var (f, t, x) = Mail.Dequeue(); Net.FirstOrDefault(l => l.Id == t)?.Get(f, x); } }
    static object Field(object o, string n) => o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public)?.GetValue(o);
    static MainScreenController UI => UnityEngine.Object.FindAnyObjectByType<MainScreenController>();

    public static string Key(string text)
    {
        var tree = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude).OrderByDescending(d => d.sortingOrder).First(d => d.rootVisualElement != null).rootVisualElement.panel.visualTree;
        var m = EventModifiers.None; if (text.StartsWith("ctrl+")) { m = EventModifiers.Control; text = text.Substring(5); } if (text.StartsWith("shift+")) { m = EventModifiers.Shift; text = text.Substring(6); }
        var code = (KeyCode)Enum.Parse(typeof(KeyCode), text, true);
        var target = tree.focusController.focusedElement as VisualElement ?? tree;
        using (var e = KeyDownEvent.GetPooled('\0', code, m)) { e.target = target; target.SendEvent(e); }
        target = tree.focusController.focusedElement as VisualElement ?? tree;
        using (var e = KeyUpEvent.GetPooled('\0', code, m)) { e.target = target; target.SendEvent(e); }
        return "pressed " + code;
    }
    public static string Pad(string text)
    {
        var ui = UI; var nav = Field(ui, "pad"); nav.GetType().GetMethod("SetActive").Invoke(nav, new object[] { text != "off" }); if (text == "off" || text == "on") return "pad " + text;
        if (text == "a") { var cur = nav.GetType().GetProperty("Current").GetValue(nav) as VisualElement; if (cur != null) nav.GetType().GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).First(x => x.Name == "Click").Invoke(null, new object[] { cur }); return "A on " + cur?.name; }
        var t = typeof(PadNavigator).Assembly.GetTypes().First(x => x.Name == "PadAction");
        ui.GetType().GetMethod("DoPadAction", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, new[] { Enum.Parse(t, text, true) }); return "pad " + text;
    }
    /// Lets this many seconds pass in every raid at once.
    static void Pass(double seconds)
    {
        var mine = (RaidSync)Field(GM, "raidLink"); const float step = .25f;
        for (double t = 0; t < seconds; t += step) { GM.Current.Raids.Tick(step); mine.Tick(step); foreach (var m in mates) m.Tick(step); Deliver(); }
    }
    public static string Do(string line)
    {
        var a = line.Split(' '); var s = GM.Current; Mate M(int i = 1) => mates[a.Length > i && int.TryParse(a[i], out int n) && n <= mates.Count ? n - 1 : 0]; string Rest(int n) => string.Join(" ", a.Skip(n));
        switch (a[0])
        {
            case "join": // join <host|guest> <name:style:level:skill[:look[:title]]> ...
            {
                Leave(); int n = a.Length - 2; var me = new Lobby { Id = 1, Name_ = s.ProfileName, In = true };
                for (int i = 0; i < n; i++) { var w = a[i + 2].Split((char)58); var l = new Lobby { Id = (ulong)(i + 2), Name_ = w[0], In = true }; mates.Add(new Mate { Lobby = l, S = Friend(w[0], w[1], int.Parse(w[2])), Skill = w.Length > 3 ? w[3] : "", Look = w.Length > 4 ? w[4].Replace((char)43, (char)58) : "", Title = w.Length > 5 ? w[5] : "" }); Net.Add(l); }
                Net.Insert(a[1] == "host" ? 0 : 1, me);
                foreach (var m in mates) { var l = m.Lobby; m.Camp = new CampSync(l, id => Db.Get(id) != null); m.Goals = new CampGoalSync(l); m.Town = new TownShareSync(l); m.Raid = new RaidSync(l); m.Trade = new TradeSync(l) { SaveNow = () => true }; m.Chat = new ChatSync(l); m.Version = new VersionSync(l); m.Requests = new RequestSync(l); }
                last = EditorApplication.timeSinceStartup; EditorApplication.update -= Tick; EditorApplication.update += Tick;
                OnlineServices.Register(me); RaiseAll(); return $"camp of {n + 1}, you are the {a[1]}";
            }
            case "leave": { if (a.Length > 1) { var m = M(); Net.Remove(m.Lobby); m.Lobby.In = false; m.Lobby.Raise(); mates.Remove(m); RaiseAll(); return "one left"; } Leave(); return "left"; }
            case "skill": M().Skill = a.Length > 2 ? a[2] : ""; return "ok";
            case "look": M().Look = a.Length > 2 ? a[2] : ""; return "ok";
            case "title": M().Title = a.Length > 2 ? a[2] : ""; return "ok";
            case "say": return "said: " + M().Chat.Say(Rest(2));
            case "want": { bool ok = M().S.Requests.Ask(a[2], int.Parse(a[3])); return "asked: " + ok + " " + M().S.Requests.WhyNotAsk(a[2], int.Parse(a[3])); }
            case "open": return string.Join(" ", ((RequestSync)Field(GM, "requests")).Open().Select(o => $"{o.id} {o.name} {o.request.item} {o.request.got}/{o.request.want}"));
            case "tasks": // tasks <me a,b,c> <first friend a,b,c> ...: what each did for the camp tasks of today
            {
                var all = mates.Select(m => m.S).Prepend(s).ToList(); for (int i = 1; i < a.Length; i++) { var own = (Array)Field(all[i - 1].Goals, "own"); var v = a[i].Split((char)44); for (int k = 0; k < own.Length; k++) own.SetValue(Convert.ChangeType(v[k], own.GetType().GetElementType()), k); } return "ok";
            }
            case "react": return "reacted: " + M().Chat.React(a[2]);
            case "stock": { var b = s.Raids.Chosen; if (a.Length > 1 && a[1] == "giant") b = RaidCatalog.Giant; foreach (var x in b.Supplies) s.Inventory.Add(x.ItemId, x.PerPlayer * 4); return "gave the player supplies"; }
            case "mategive": { var r = M().S; var b = r.Raids.Chosen; foreach (var x in b.Supplies) { r.Inventory.Add(x.ItemId, x.PerPlayer); r.Raids.Give(b, x.ItemId, x.PerPlayer, true); Pass(1); } return "given"; }
            case "role": M().S.Raids.UseRole(a[2]); return M().S.Raids.Role;
            case "choose": M().S.Raids.Choose(a[2]); return M().S.Raids.Chosen.Id;
            case "ready" when a.Length > 1: return mates[int.Parse(a[1]) - 1].S.Raids.SetReady(true) ? "ready" : "not ready";
            case "ready": return string.Join(", ", mates.Select(m => m.S.Raids.SetReady(true) ? "ready" : m.S.Raids.WhyNotReady(m.S.Raids.Chosen)));
            case "dready": return string.Join(", ", mates.Select(m => m.S.Raids.SetReadyForDungeon(true) ? "ready" : m.S.Raids.WhyNotDungeon(m.S.Raids.ChosenDungeon)));
            case "start": return M().S.Raids.StartRaid() + " " + M().S.Raids.WhyNotStart();
            case "dstart": return M().S.Raids.StartDungeon() + " " + M().S.Raids.WhyNotStartDungeon();
            case "giant": return string.Join(", ", mates.Select(m => m.S.Raids.JoinGiant() + m.S.Raids.WhyNotGiant()));
            case "stop": foreach (var m in mates) m.S.Raids.LeaveFight(); return "mates stopped";
            case "test": foreach (var m in mates) m.S.Raids.OpenForTesting = true; s.Raids.OpenForTesting = true; return "open";
            case "pass": Pass(double.Parse(a[1])); return State();
            case "until": // until <percent>: the fight runs on, by its own rules, until the boss has this much health left
            { int n = 0; while (s.Raids.IsFightOn && n++ < 2000 && s.Raids.Board.fight.health * 100 > s.Raids.Board.fight.maximum * double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)) Pass(.5); return State(); }
            case "untilover": { int n = 0; while (s.Raids.IsFightOn && n++ < 3000) Pass(1); return n + " s, " + State(); }
            case "hurt": { if (s.Raids.Fighter?.Boss.IsGiant == true) { var hr = mates.Select(m => m.S.Raids).Append(s.Raids).First(r => r.IsHost); foreach (var p in (List<RaidGiantPart>)Field(hr, "giantParts")) p.damage = p.pool * (1 - double.Parse(a[1]) / 100); foreach (var r in mates.Select(m => m.S.Raids).Append(s.Raids)) foreach (var g in (System.Collections.IEnumerable)Field(r, "foughtGiants")) g.GetType().GetField("damage").SetValue(g, 400000.0); return "giant hurt"; } var h = mates.Select(m => m.S.Raids).Append(s.Raids).First(r => r.IsHost); var b = Field(h, "battle"); b.GetType().GetProperty("Health").SetValue(b, (double)b.GetType().GetProperty("MaximumHealth").GetValue(b) * double.Parse(a[1]) / 100); return "boss at " + a[1] + "%"; }
            case "fall": { var f = a[1] == "me" ? s.Raids.Fighter : M().S.Raids.Fighter; f.GetType().GetProperty("Health").SetValue(f, 1); s.Inventory.Set(s.Equipment.GetItemId("combat", EquipmentSlot.Potion), a[1] == "me" ? 0 : 100); return "1 health left"; }
            case "noauto": foreach (var m in mates) m.AutoStyle = false; return "ok";
            case "trade": // trade ask | yes | no | item <id> <n> | gold <n> | accept | back | cancel | state
            {
                var t = M(9).Trade; bool ok = true;
                switch (a[1]) { case "ask": ok = t.Ask(1); break; case "yes": t.Reply(true); break; case "no": t.Reply(false); break; case "item": M(9).S.Inventory.Add(a[2], long.Parse(a[3])); ok = t.SetItem(a[2], long.Parse(a[3])); break; case "gold": M(9).S.AddTestGold(long.Parse(a[2])); ok = t.SetGold(long.Parse(a[2])); break; case "accept": ok = t.Accept(); break; case "back": t.Unaccept(); break; case "cancel": t.Cancel(); break; }
                Deliver(); return $"{ok} mate {t.Stage} mine {t.Mine} theirs {t.Theirs} why {t.WhyNotAccept()}";
            }
            case "money": M(9).S.AddTestGold(long.Parse(a[1])); return "mate gold " + M(9).S.Gold;
            case "has": return $"mate gold {M(9).S.Gold}, {string.Join(", ", a.Skip(1).Select(i => i + " " + M(9).S.Inventory.Count(i)))} | you gold {s.Gold}, {string.Join(", ", a.Skip(1).Select(i => i + " " + s.Inventory.Count(i)))}";
            case "state": return State();
            case "event": return s.Events.Appear(Db.Skills.First(k => k.Id == "woodcutting").Actions[0]).ToString();
            case "savefail": // the save folder is a file: no save can work
            {
                var dir = SaveSystem.DefaultDirectory; if (a[1] == "on") { System.IO.Directory.Move(dir, dir + "_away"); System.IO.File.WriteAllText(dir, "x"); } else { System.IO.File.Delete(dir); System.IO.Directory.Move(dir + "_away", dir); } return "save failing " + a[1];
            }
            case "wear": s.BuyLook(a[1]); s.Wardrobe.Wear(a[1]); return s.Wardrobe.Look;
        }
        return "unknown mate command";
    }
    static string State()
    {
        var r = GM.Current.Raids; var f = r.Board.fight;
        return $"board boss {r.Board.boss} ready {string.Join("/", r.Board.ready)} fight {f.State} {f.boss} phase {f.phase} {f.health:0}/{f.maximum:0} t {r.FightElapsed:0} " + string.Join(", ", f.fighters.Select(x => $"{x.name} {x.style} {x.health}/{x.maximum} {x.damage:0}{(x.gone ? " gone" : "")}")) + $" result {(r.Result == null ? "none" : r.Result.Won ? "won" : "lost")} trade {GM.Trade.Stage}";
    }
}
}
