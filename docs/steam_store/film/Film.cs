// Test copy only. The camera crew: sets up a stage with text commands and records the real game, frame by frame,
// with the game's own clock, pictures and sounds in step. The kept copy is docs/steam_store/film/Film.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

public static partial class Film
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    const int W = 1920, H = 1080, Fps = 60;
    public static string Out = "";
    internal static GameManager GM => Object.FindAnyObjectByType<GameManager>();
    internal static MainScreenController UI => Object.FindAnyObjectByType<MainScreenController>();
    internal static GameSession S => GM.Current;
    internal static SkillDatabase Db => GM.Database;
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- finding and clicking
    static IEnumerable<VisualElement> Roots() => Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude).Where(d => d.rootVisualElement != null).OrderByDescending(d => d.sortingOrder).Select(d => d.rootVisualElement);
    static bool Shown(VisualElement e) { if (e.worldBound.width < 1 || e.worldBound.height < 1) return false; for (var x = e; x != null; x = x.parent) if (x.resolvedStyle.display == DisplayStyle.None || x.resolvedStyle.visibility == Visibility.Hidden || x.resolvedStyle.opacity < .02f) return false; return true; }
    static string TextOf(VisualElement e) => e is TextElement t && !string.IsNullOrWhiteSpace(t.text) ? t.text.Replace("\n", " / ") : "";
    static bool Visible(VisualElement e) { if (!Shown(e)) return false; var p = e.panel?.Pick(e.worldBound.center); return p != null && (p == e || e.Contains(p) || p.Contains(e)); }
    /// "name", "text", ".class", "name>.class" (inside), and "#2" at the end for the second one.
    internal static VisualElement Find(string q)
    {
        int nth = 0, hash = q.LastIndexOf('#'); if (hash > 0 && int.TryParse(q.Substring(hash + 1), out nth)) { nth--; q = q.Substring(0, hash); } else nth = 0;
        foreach (var root in Roots())
        {
            IEnumerable<VisualElement> from = new[] { root };
            foreach (var raw in q.Split('>'))
            {
                var part = raw.Trim(); var all = from.SelectMany(r => r.Query<VisualElement>().ToList()).Distinct().ToList();
                List<VisualElement> hit;
                if (part.StartsWith(".")) hit = all.Where(e => e.ClassListContains(part.Substring(1)) && Shown(e)).ToList();
                else
                {
                    hit = all.Where(e => e.name == part && Shown(e)).ToList();
                    if (hit.Count == 0) hit = all.Where(e => TextOf(e).Equals(part, StringComparison.OrdinalIgnoreCase) && Shown(e)).OrderByDescending(Visible).ToList();
                    if (hit.Count == 0) hit = all.Where(e => TextOf(e).IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0 && Shown(e)).OrderByDescending(Visible).ToList();
                }
                from = hit; if (hit.Count == 0) break;
            }
            var list = from.ToList(); if (list.Count > nth) return list[nth];
        }
        return null;
    }
    static string Label(VisualElement e) => $"{e.GetType().Name} '{e.name}' .{string.Join(".", e.GetClasses().Take(3))} \"{(TextOf(e).Length > 60 ? TextOf(e).Substring(0, 60) : TextOf(e))}\" {e.worldBound.x:0},{e.worldBound.y:0} {e.worldBound.width:0}x{e.worldBound.height:0}";
    static VisualElement touched;
    /// The mouse goes off everything, so no tooltip stays.
    static void Leave()
    {
        for (var x = touched; x != null; x = x.parent) using (var l = PointerLeaveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = new Vector2(-50, -50) })) { l.target = x; x.SendEvent(l); }
        touched = null;
    }
    static string ClickAt(IPanel panel, Vector2 pos, bool hoverOnly)
    {
        var hit = panel.Pick(pos); if (hit == null) return "nothing there";
        using (var m = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = pos })) { m.target = hit; hit.SendEvent(m); }
        if (hoverOnly) { for (var x = hit; x != null; x = x.parent) using (var en = PointerEnterEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = pos })) { en.target = x; x.SendEvent(en); } touched = hit; return "hover " + Label(hit); }
        using (var d = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = pos, button = 0, clickCount = 1 })) { d.target = hit; hit.SendEvent(d); }
        using (var u = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = pos, button = 0, clickCount = 1 })) { u.target = hit; hit.SendEvent(u); }
        string said = "click " + Label(hit); touched = hit; Leave(); return said;
    }

    // ---------------------------------------------------------------- the clock of the screens
    static double uiMs = -1; static Delegate uiFunc; static FieldInfo uiField; static readonly List<(object panel, object old)> uiOld = new();
    static long UiNow() => (long)uiMs;
    static double UiNowSeconds() => uiMs / 1000.0;
    /// While recording, transitions and timed work of UI Toolkit follow the recorded time and not the wall clock.
    static string HoldUiClock(bool on)
    {
        var panelType = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.BaseVisualElementPanel");
        var notes = new StringBuilder();
        var props = new List<(object target, PropertyInfo p)>();
        foreach (var panel in Roots().Select(r => (object)r.panel).Distinct())
            for (var t = panel.GetType(); t != null; t = t.BaseType)
                foreach (var p in t.GetProperties(All | BindingFlags.DeclaredOnly)) if (p.Name.Contains("TimeSinceStartup") && p.CanWrite && typeof(Delegate).IsAssignableFrom(p.PropertyType)) props.Add((p.GetSetMethod(true).IsStatic ? null : panel, p));
        foreach (var (target, p) in props.Distinct())
        {
            if (on)
            {
                var old = p.CanRead ? p.GetValue(target) : null; uiOld.Add((p, old));
                var ret = p.PropertyType.GetMethod("Invoke").ReturnType;
                if (uiMs < 0) uiMs = old is Delegate d ? Convert.ToDouble(d.DynamicInvoke()) * (ret == typeof(long) ? 1 : 1000) : Time.realtimeSinceStartupAsDouble * 1000;
                p.SetValue(target, Delegate.CreateDelegate(p.PropertyType, typeof(Film).GetMethod(ret == typeof(long) ? nameof(UiNow) : nameof(UiNowSeconds), All)));
            }
            else p.SetValue(target, uiOld.FirstOrDefault(x => ReferenceEquals(x.panel, p) || Equals(x.panel, p)).old);
            notes.Append($"{p.DeclaringType.Name}.{p.Name}:{p.PropertyType.Name} ");
        }
        if (!on) { uiOld.Clear(); uiMs = -1; }
        return notes.ToString();
    }

    // ---------------------------------------------------------------- camera and pointer
    struct View { public float X, Y, Zoom; }
    static View camFrom = new() { X = 960, Y = 540, Zoom = 1 }, camTo = camFrom; static double camStart, camLength; static string camEase = "smooth";
    static View Cam(double t)
    {
        float k = camLength <= 0 ? 1 : Mathf.Clamp01((float)((t - camStart) / camLength)); if (camEase == "smooth") k = k * k * (3 - 2 * k); else if (camEase == "out") k = 1 - (1 - k) * (1 - k) * (1 - k);
        float z = Mathf.Exp(Mathf.Lerp(Mathf.Log(camFrom.Zoom), Mathf.Log(camTo.Zoom), k));
        // Moving the middle in step with the zoom keeps the target still on the screen.
        float m = Mathf.Approximately(camFrom.Zoom, camTo.Zoom) ? k : (1 / camFrom.Zoom - 1 / z) / (1 / camFrom.Zoom - 1 / camTo.Zoom);
        var v = new View { X = Mathf.Lerp(camFrom.X, camTo.X, m), Y = Mathf.Lerp(camFrom.Y, camTo.Y, m), Zoom = z };
        float hw = 960 / z, hh = 540 / z; v.X = Mathf.Clamp(v.X, hw, 1920 - hw); v.Y = Mathf.Clamp(v.Y, hh, 1080 - hh); return v;
    }
    static VisualElement arrow; static Vector2 arrowFrom, arrowTo; static double arrowStart, arrowLength, arrowTap = -9; static bool arrowOn;
    static void PlaceArrow(double t)
    {
        if (!arrowOn) { if (arrow != null) arrow.style.display = DisplayStyle.None; return; }
        var top = Roots().First().panel.visualTree;
        if (arrow == null || arrow.panel == null)
        {
            arrow = new VisualElement { name = "film-arrow", pickingMode = PickingMode.Ignore }; arrow.style.position = Position.Absolute; arrow.style.width = 30; arrow.style.height = 42; arrow.style.transformOrigin = new TransformOrigin(0, 0);
            arrow.generateVisualContent += c =>
            {
                var p = c.painter2D; void Shape() { p.BeginPath(); p.MoveTo(new Vector2(2, 2)); p.LineTo(new Vector2(2, 32)); p.LineTo(new Vector2(9.5f, 25.5f)); p.LineTo(new Vector2(14.5f, 37)); p.LineTo(new Vector2(20, 34.5f)); p.LineTo(new Vector2(15, 23.5f)); p.LineTo(new Vector2(25, 23)); p.ClosePath(); }
                Shape(); p.fillColor = new Color(1f, .97f, .88f); p.Fill(); Shape(); p.strokeColor = new Color(.12f, .07f, .04f); p.lineWidth = 2.4f; p.lineJoin = LineJoin.Round; p.Stroke();
            };
            top.Add(arrow);
        }
        arrow.BringToFront(); arrow.style.display = DisplayStyle.Flex;
        float k = arrowLength <= 0 ? 1 : Mathf.Clamp01((float)((t - arrowStart) / arrowLength)); k = k * k * (3 - 2 * k);
        var at = Vector2.Lerp(arrowFrom, arrowTo, k); arrow.style.left = at.x; arrow.style.top = at.y;
        float since = (float)(t - arrowTap); arrow.style.scale = new Scale(Vector2.one * (since >= 0 && since < .22f ? 1 - .18f * Mathf.Sin(since / .22f * Mathf.PI) : 1));
    }

    // ---------------------------------------------------------------- what never belongs in a picture
    static readonly HashSet<string> hidden = new() { "debug-button", "debug-skills-button", "debug-skills-panel", "camp-debug-fill", "party-raids-test", "debug-test-party", "debug-start-skill-event", "clock-time", "clock-date", "song-line" };
    static void HideBackstage()
    {
        foreach (var r in Roots()) foreach (var q in hidden)
            foreach (var e in q.StartsWith(".") ? r.Query<VisualElement>(className: q.Substring(1)).ToList() : r.Query<VisualElement>(q).ToList()) { e.style.display = DisplayStyle.None; e.style.visibility = Visibility.Hidden; } // a page that refreshes itself only brings the first one back
    }
    /// Words that must never be seen, in what is on the screen now.
    static string Forbidden()
    {
        var bad = new List<string>();
        foreach (var r in Roots()) foreach (var t in r.Query<TextElement>().ToList())
            if (Shown(t) && t.text is { Length: > 0 } x && new[] { "TEMP", "test player", "Testing with", "Debug", "made-up", "for testing", "Developer" }.Any(w => x.IndexOf(w, w == "TEMP" ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) >= 0)) bad.Add(Label(t));
        return bad.Count == 0 ? "" : "FORBIDDEN WORDS ON SCREEN: " + string.Join(" | ", bad);
    }

    // ---------------------------------------------------------------- commands
    static double now; // seconds in the clip
    public static bool Rolling;

    static object Root(string n) => n switch { "s" => S, "gm" => GM, "ui" => UI, "db" => Db, "settings" => typeof(GameSettings), _ => null };
    static object Member(object o, string n)
    {
        var type = o as Type ?? o.GetType(); var target = o is Type ? null : o;
        for (var t = type; t != null; t = t.BaseType) { var f = t.GetField(n, All); if (f != null) return f.GetValue(target); var p = t.GetProperty(n, All); if (p != null) return p.GetValue(target); }
        throw new Exception($"{type.Name} has no {n}");
    }
    static object Convert_(string v, Type t)
    {
        if (v == "null") return null; if (t == typeof(string)) return v.Replace('_', ' ').Trim('\''); if (t.IsEnum) return Enum.Parse(t, v, true); t = Nullable.GetUnderlyingType(t) ?? t;
        if (typeof(VisualElement).IsAssignableFrom(t)) return Find(v);
        if (t == typeof(ItemDefinition)) return Db.FindItem(v); if (t == typeof(SkillAction)) return Db.FindAction(v); if (t == typeof(SkillDefinition)) return Db.Get(v); if (t == typeof(SkillDatabase)) return Db;
        return Convert.ChangeType(v, t, CultureInfo.InvariantCulture);
    }
    static void Set(string path, string value)
    {
        var parts = path.Split('.'); object o = Root(parts[0]); for (int i = 1; i < parts.Length - 1; i++) o = Member(o, parts[i]); var n = parts[^1];
        for (var t = o as Type ?? o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, All); if (f != null) { f.SetValue(o is Type ? null : o, Convert_(value, f.FieldType)); return; } var p = t.GetProperty(n, All); if (p?.GetSetMethod(true) != null) { p.SetValue(o is Type ? null : o, Convert_(value, p.PropertyType)); return; } }
        throw new Exception("no " + path);
    }
    static string Call(string path, string[] args)
    {
        var parts = path.Split('.'); object o = Root(parts[0]); for (int i = 1; i < parts.Length - 1; i++) o = Member(o, parts[i]);
        for (var t = o as Type ?? o.GetType(); t != null; t = t.BaseType)
            foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly).Where(m => m.Name == parts[^1]))
            {
                var ps = m.GetParameters(); if (ps.Length < args.Length || ps.Skip(args.Length).Any(p => !p.HasDefaultValue && p.ParameterType != typeof(SkillDatabase))) continue;
                object[] v; try { v = ps.Select((p, i) => i < args.Length ? Convert_(args[i], p.ParameterType) : p.HasDefaultValue ? p.DefaultValue : Db).ToArray(); } catch { continue; }
                return $"{path} -> {m.Invoke(m.IsStatic ? null : o, v)}";
            }
        throw new Exception("no method " + path + " for these values");
    }

    static string Do(string line)
    {
        int sp = line.IndexOf(' '); string op = sp < 0 ? line : line.Substring(0, sp), arg = sp < 0 ? "" : line.Substring(sp + 1).Trim(); var a = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (op)
        {
            case "click": case "hover":
            {
                var xy = arg.Split(','); if (xy.Length == 2 && float.TryParse(xy[0], out var px) && float.TryParse(xy[1], out var py)) return ClickAt(Roots().Select(r => r.panel).First(p => p.Pick(new Vector2(px, py)) != null), new Vector2(px, py), op == "hover");
                var e = Find(arg); if (e == null) return "NOT FOUND " + arg; arrowTap = now;
                return ClickAt(e.panel, e.worldBound.center, op == "hover");
            }
            case "press": { var e = Find(arg) as Button; if (e == null) return "NOT FOUND " + arg; using var n = NavigationSubmitEvent.GetPooled(); n.target = e; e.SendEvent(n); return "press " + Label(e); }
            case "show": { var e = Find(arg); var sv = e?.GetFirstAncestorOfType<ScrollView>(); if (sv == null) return "NOT FOUND " + arg; sv.ScrollTo(e); return "ok"; }
            case "scroll": { var e = Find(a[0]); var sv = e as ScrollView ?? e?.Q<ScrollView>() ?? e?.GetFirstAncestorOfType<ScrollView>(); if (sv == null) return "NOT FOUND " + arg; sv.scrollOffset = new Vector2(0, F(a[1])); return "ok"; }
            case "type": { var f = Find(a[0]) as TextField; if (f == null) return "NOT FOUND " + arg; f.value = arg.Substring(a[0].Length + 1); return "ok"; }
            case "find": { var e = Find(arg); return e == null ? "NOT FOUND " + arg : Label(e) + (Visible(e) ? "" : " (covered)"); }
            case "tree": { var e = Find(a[0]); if (e == null) return "NOT FOUND " + arg; int deep = a.Length > 1 ? int.Parse(a[1]) : 3; var o = new StringBuilder(); void Walk(VisualElement x, int d) { if (!Shown(x)) return; o.AppendLine(new string(' ', d) + Label(x)); if (d < deep) foreach (var c in x.Children()) Walk(c, d + 1); } Walk(e, 0); return o.ToString(); }
            case "words": return string.Join(" | ", Roots().SelectMany(r => r.Query<TextElement>().ToList()).Where(Visible).Select(TextOf).Where(x => x != ""));
            case "hide": hidden.Add(arg); HideBackstage(); return "ok";
            case "unhide": { hidden.Remove(arg); foreach (var r in Roots()) foreach (var e in arg.StartsWith(".") ? r.Query<VisualElement>(className: arg.Substring(1)).ToList() : r.Query<VisualElement>(arg).ToList()) { e.style.display = StyleKeyword.Null; e.style.visibility = StyleKeyword.Null; } return "ok"; }
            case "cam": // cam <x> <y> <zoom> [seconds [smooth|even|out]]: middle of the picture in a 1920x1080 screen
            {
                camFrom = Cam(now); camTo = new View { X = F(a[0]), Y = F(a[1]), Zoom = F(a[2]) }; camStart = now; camLength = a.Length > 3 ? F(a[3]) : 0; camEase = a.Length > 4 ? a[4] : "smooth"; if (camLength <= 0) camFrom = camTo; return "ok";
            }
            case "camto": // camto <zoom> <seconds> <element>: the middle of an element
            { var e = Find(string.Join(" ", a.Skip(2))); if (e == null) return "NOT FOUND " + arg; for (var x = e; x != null; x = x.parent) if (x.GetClasses().Any(c => c == "action-card" || c == "modal__panel" || c.EndsWith("__card") && !c.Contains("action"))) { e = x; break; } var m = e.worldBound.center; return Do(string.Format(CultureInfo.InvariantCulture, "cam {0} {1} {2} {3}", m.x, m.y, a[0], a[1])) + " " + Label(e); }
            case "arrow": // arrow off | arrow <x> <y> | arrow to <element or x,y> <seconds>
            {
                if (arg == "off") { arrowOn = false; return "ok"; }
                if (a[0] == "to") { var q = string.Join(" ", a.Skip(1).Take(a.Length - 2)); var xy = q.Split(','); Vector2 to; if (xy.Length == 2 && float.TryParse(xy[0], out var ax)) to = new Vector2(ax, F(xy[1])); else { var e = Find(q); if (e == null) return "NOT FOUND " + q; to = e.worldBound.center; } arrowFrom = arrowTo; arrowTo = to; arrowStart = now; arrowLength = F(a[^1]); arrowOn = true; return "ok"; }
                arrowFrom = arrowTo = new Vector2(F(a[0]), F(a[1])); arrowLength = 0; arrowOn = true; return "ok";
            }
            case "set": Set(a[0], string.Join(" ", a.Skip(1))); return "ok";
            case "get": { object o = Root(a[0].Split('.')[0]); foreach (var p in a[0].Split('.').Skip(1)) o = Member(o, p); return $"{a[0]} = {(o is System.Collections.IEnumerable en && o is not string ? string.Join(", ", en.Cast<object>().Take(60)) : o)}"; }
            case "call": return Call(a[0], a.Skip(1).ToArray());
            case "give": S.Inventory.Set(a[0], long.Parse(a[1])); return "ok";
            case "level": S.Skills.SetXp(a[0], XpTable.XpForLevel(int.Parse(a[1])) + (a.Length > 2 ? (long)(F(a[2]) * (XpTable.XpForLevel(int.Parse(a[1]) + 1) - XpTable.XpForLevel(int.Parse(a[1])))) : 0)); return "ok";
            case "wear": { bool ok = S.Equipment.Restore(a[0], (EquipmentSlot)Enum.Parse(typeof(EquipmentSlot), a[1], true), a[2], Db, 99); return "wear " + a[2] + " " + ok; }
            case "pets": // pets <hours each was at work> <id or all> ...
            {
                var ids = a.Length > 1 && a[1] != "all" ? a.Skip(1).ToList() : CompanionCatalog.All.Select(p => p.Id).ToList(); var grown = (Dictionary<string, double>)Member(S.Companions, "growth"); var have = (ICollection<string>)Member(S.Companions, "found");
                foreach (var id in ids) { grown[id] = F(a[0]) * 3600; if (!have.Contains(id)) S.Companions.Add(CompanionCatalog.Find(id)); } return string.Join(", ", have);
            }
            case "trophies": { int n = 0; return string.Join(", ", a.Select(id => id + " " + S.Trophies.Put(n++, S.Trophies.Catalog.Find(id)))); }
            case "raidtrophy": ((ICollection<string>)Member(S.Raids, "trophies")).Add(a[0]); return "ok";
            case "town": if (a[0] == "all") { foreach (var b in TownCatalog.Buildings) S.Town.SetLevel(b.Id, int.Parse(a[1])); } else S.Town.SetLevel(a[0], int.Parse(a[1])); return "ok";
            case "start": return "started " + S.Runner.TryStart(Db.FindAction(a[0]));
            case "elapsed": { var f = typeof(ActionRunner).GetProperty("Elapsed", All); f.SetValue(S.Runner, S.Runner.CurrentDuration * double.Parse(a[0], CultureInfo.InvariantCulture)); return "ok"; }
            case "fight": { var area = Db.CombatAreas.First(x => x.Id == a[0] || x.DisplayName == a[0]); var en = area.Enemies.First(x => x.Id == a[1]); return "fight " + S.Combat.StartAreaCombat(area, en, a[2]) + " " + S.Combat.LastMessage; }
            case "dungeon": { var d = Db.Dungeons.First(x => x.Id == a[0]); bool ok = S.Combat.StartDungeon(d, a[1]); return "dungeon " + ok + " " + S.Combat.LastMessage; }
            case "wave": { var c = S.Combat; int w = a[0] == "last" ? c.DungeonWaveCount - 1 : int.Parse(a[0]) - 1; Set("s.Combat.waveIndex", w.ToString()); var d = Db.Dungeons.First(x => x.Id == c.ActiveDungeonId); typeof(CombatManager).GetProperty("CurrentEnemy").SetValue(c, d.Waves[w].Enemy); Set("s.Combat.enemiesLeftInWave", d.Waves[w].Count.ToString()); Set("s.Combat.enemyHealth", c.EnemyMaximumHealth.ToString()); return c.CurrentEnemy.DisplayName + " " + c.EnemyMaximumHealth; }
            case "foehp": Set("s.Combat.enemyHealth", ((int)Math.Max(1, S.Combat.EnemyMaximumHealth * F(a[0]) / 100)).ToString()); return S.Combat.EnemyHealth + "/" + S.Combat.EnemyMaximumHealth;
            case "charge": // charge <first 0-1> <second 0-1>: how full the two special attacks are
            {
                var f = S.Raids.Fighter; var spf = (SpecialFight)(f != null ? Member(f, "special") : S.Combat.Special); string style = f != null ? f.Style : S.Combat.ActiveSkillId; var (one, two) = spf.Pair(style, S.Skills.GetLevel(style)); var full = (Dictionary<string, double>)Member(spf, "charge");
                if (one != null) full[one.Id] = F(a[0]); if (two != null && a.Length > 1) full[two.Id] = F(a[1]); return one?.Name + " + " + two?.Name;
            }
            case "move": // the boss makes its n-th move with its next blow but one
            {
                object clock = S.Raids.Fighter != null ? S.Raids.Fighter.Moves : Member(S.Combat, "Moves"); int first = (int)Member(clock, "first"), every = (int)Member(clock, "every"), n = a.Length > 0 ? int.Parse(a[0]) : 0;
                var fb = clock.GetType().GetField("blow", All); fb.SetValue(clock, first + n * every - 2); return "ok";
            }
            case "style": S.Raids.UseStyle(a[0]); return "ok";
            case "myhp": Set("s.Combat.playerHealth", ((int)(S.Combat.PlayerMaximumHealth * F(a[0]) / 100)).ToString()); return "ok";
            case "quiet": // how the game is set for the pictures: every effect on, its own music off (the trailer has its own), no surprise cards
                Pachari.Audio.MusicPlayer.Volume = 0; GameSettings.RandomEvents = false; GameSettings.ScreenEffects = GameSettings.FightEffects = GameSettings.BackgroundMotion = GameSettings.ActionAnimations = GameSettings.ItemNotifications = true; GameSettings.FriendMoments = false; GameSettings.SkillListCollapsed = false; HelpSeen.OpensByItself = false; return "ok";
            case "away": Leave(); return "ok";
            case "size": PlayModeWindow.SetCustomRenderingResolution(uint.Parse(a[0]), uint.Parse(a[1]), "film" + a[0]); return "ok";
            case "sets": return TakeSets();
            case "gold": Set("s.Gold", (long.Parse(a[0]) - 1).ToString()); S.AddTestGold(1); return S.Gold + " gold"; // the last coin tells the screen
            case "next": return string.Join(" | ", NextSteps.For(S, Db).Select(x => x.Title));
            case "hero": return Hero(a);
            case "mates": return Mates.Do(arg);
            case "sleep": return Sleep(F(a[0]));
            case "list": return ListOf(a);
            default: return "UNKNOWN COMMAND " + op;
        }
    }

    /// Runs a shot file: one command a line. "rec <name> <seconds>" records; the lines after it start with the second they happen at, until "end".
    public static async Task<string> Run(string file)
    {
        if (!Application.isPlaying) return "the game is not running";
        var log = new StringBuilder(); now = 0; arrowOn = false; camFrom = camTo = new View { X = 960, Y = 540, Zoom = 1 }; hidden.RemoveWhere(x => x.StartsWith("~"));
        var lines = File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '/' && l[0] != '#').ToList();
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            try
            {
                if (line.StartsWith("wait ")) { var end = Time.realtimeSinceStartup + F(line.Substring(5)); while (Time.realtimeSinceStartup < end) await Awaitable.NextFrameAsync(); continue; }
                if (line.StartsWith("pic ")) { log.AppendLine(await Picture(line.Substring(4).Trim())); continue; }
                if (line.StartsWith("rec "))
                {
                    var a = line.Split(' ', StringSplitOptions.RemoveEmptyEntries); var plan = new List<(double at, string what)>(); i++;
                    for (; i < lines.Count && lines[i] != "end"; i++) { int k = lines[i].IndexOf(' '); plan.Add((double.Parse(lines[i].Substring(0, k), CultureInfo.InvariantCulture), lines[i].Substring(k + 1).Trim())); }
                    log.AppendLine(await Record(a[1], F(a[2]), plan.OrderBy(p => p.at).ToList())); continue;
                }
                log.AppendLine("> " + line + " : " + Do(line));
            }
            catch (Exception e) { var x = e is TargetInvocationException { InnerException: not null } ? e.InnerException : e; log.AppendLine("> " + line + " : ERROR " + x.GetType().Name + " " + x.Message + " " + (x.StackTrace ?? "").Split('\n').FirstOrDefault()); }
            await Awaitable.NextFrameAsync();
        }
        return log.ToString();
    }

    static async Task<string> Picture(string name)
    {
        HideBackstage(); await Awaitable.NextFrameAsync(); HideBackstage(); await Awaitable.NextFrameAsync(); await Awaitable.EndOfFrameAsync();
        var (w, h) = (Screen.width, Screen.height); var big = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default); ScreenCapture.CaptureScreenshotIntoRenderTexture(big);
        var small = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default); Shoot(big, small, Cam(now));
        var t = new Texture2D(W, H, TextureFormat.RGB24, false); var old = RenderTexture.active; RenderTexture.active = small; t.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = old;
        string p = Path.Combine(Out, "pics", name + ".png"); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); RenderTexture.ReleaseTemporary(big); RenderTexture.ReleaseTemporary(small);
        return $"picture {p} from {w}x{h} {Forbidden()}";
    }

    /// Cuts the camera's part out of the big picture. The screenshot is upside down on DirectX, which the negative height undoes.
    static void Shoot(RenderTexture big, RenderTexture small, View v)
    {
        big.filterMode = FilterMode.Bilinear; float w = 1 / v.Zoom, h = 1 / v.Zoom, x = v.X / 1920 - w / 2, y = v.Y / 1080 - h / 2;
        if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(big, small, new Vector2(w, -h), new Vector2(x, y + h)); else Graphics.Blit(big, small, new Vector2(w, h), new Vector2(x, 1 - y - h));
    }

    static async Task<string> Record(string name, float seconds, List<(double at, string what)> plan)
    {
        var watch = Stopwatch.StartNew(); var log = new StringBuilder(); string dir = Path.Combine(Out, "clips"); Directory.CreateDirectory(dir);
        string video = Path.Combine(dir, name + ".mp4"), sound = Path.Combine(dir, name + ".wav");
        var ff = Process.Start(new ProcessStartInfo("ffmpeg", $"-y -hide_banner -loglevel error -f rawvideo -pix_fmt rgba -s {W}x{H} -r {Fps} -i - -vf vflip -c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv444p \"{video}\"") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true });
        int wide = Screen.width, high = Screen.height; var big = new RenderTexture(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default); var small = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        var bytes = new byte[W * H * 4]; var pcm = new List<float>(); int step = 0, frames = Mathf.RoundToInt(seconds * Fps); string bad = ""; float realDelta = 0;
        int oldCapture = Time.captureFramerate; bool muted = EditorUtility.audioMasterMute; string clock = ""; now = 0; var view = camTo; camFrom = camTo; camLength = 0; arrowStart = -99;
        try
        {
            Time.captureFramerate = Fps; clock = HoldUiClock(true); Rolling = true; Mates.ByHand = true; Pachari.Time.Hold(true); bool audio = AudioRenderer.Start(); if (audio) EditorUtility.audioMasterMute = false;
            for (int frame = -2; frame < frames; frame++)
            {
                await Awaitable.NextFrameAsync(); now = Math.Max(0, frame) / (double)Fps; uiMs += 1000.0 / Fps; Pachari.Time.Seconds += 1.0 / Fps; realDelta = Pachari.Time.unscaledDeltaTime; Mates.Step(1f / Fps);
                if (frame >= 0) while (step < plan.Count && plan[step].at <= now + 1e-6) { string r; try { r = Do(plan[step].what); } catch (Exception e) { r = "ERROR " + (e.InnerException ?? e).Message; } log.AppendLine($"  {now:0.00} {plan[step].what} : {r}"); step++; }
                HideBackstage(); PlaceArrow(now); await Awaitable.EndOfFrameAsync();
                int count = audio ? AudioRenderer.GetSampleCountForCaptureFrame() : 0; int channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                if (audio) { using var buffer = new NativeArray<float>(Math.Max(1, count * channels), Allocator.Temp); AudioRenderer.Render(buffer); if (frame >= 0) for (int k = 0; k < count * channels; k++) pcm.Add(buffer[k]); }
                if (frame < 0) continue;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(big); Shoot(big, small, Cam(now));
                var request = UnityEngine.Rendering.AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32); request.WaitForCompletion(); request.GetData<byte>().CopyTo(bytes); ff.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                if (frame % 15 == 0 && Forbidden() is { Length: > 0 } f) bad = $"at {now:0.00}: {f}";
            }
        }
        finally
        {
            EditorUtility.audioMasterMute = true; AudioRenderer.Stop(); Time.captureFramerate = oldCapture; HoldUiClock(false); Rolling = false; Mates.ByHand = false; Pachari.Time.Hold(false); arrowOn = false; PlaceArrow(0); ff.StandardInput.Close(); big.Release(); small.Release();
        }
        string err = ff.StandardError.ReadToEnd(); ff.WaitForExit(); Wav(sound, pcm, AudioSettings.outputSampleRate, AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
        return $"clip {video} {frames} frames from {wide}x{high} in {watch.Elapsed.TotalSeconds:0} s, sound {pcm.Count} samples peak {(pcm.Count > 0 ? pcm.Max(Math.Abs) : 0):0.00}, unscaled delta {realDelta:0.0000}, clock [{clock}] {err} {bad}\n{log}";
    }

    static void Wav(string path, List<float> s, int rate, int channels)
    {
        using var w = new BinaryWriter(File.Create(path)); int size = s.Count * 2; w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + size); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(size); foreach (var x in s) w.Write((short)(Mathf.Clamp(x, -1, 1) * 32767));
    }

    static string ListOf(string[] a) => a[0] switch
    {
        "areas" => string.Join("\n", Db.CombatAreas.Select(x => $"{x.Id} ({x.RequiredLevel}): {string.Join(", ", x.Enemies.Select(e => $"{e.Id} {e.Level}"))}")),
        "dungeons" => string.Join("\n", Db.Dungeons.Select(x => $"{x.Id} \"{x.DisplayName}\" {x.RecommendedLevel}: {string.Join(", ", x.Waves.Select(e => $"{e.Enemy.Id} x{e.Count}"))} chest {x.Chest?.Id}")),
        "actions" => string.Join("\n", Db.Get(a[1]).Actions.Select(x => $"{x.Id} lv{x.RequiredLevel} {x.Duration}s [{x.Category}] {x.Item?.Id} {x.Item?.GearRarity}")),
        "looks" => string.Join(", ", Wardrobe.Items.Select(x => x.Id)),
        "titles" => string.Join(", ", TitleCatalog.For(Db).All.Select(x => x.Id)),
        "town" => string.Join(", ", TownCatalog.Buildings.Select(x => $"{x.Id} {S.Town.GetLevel(x.Id)}")),
        "rare" => string.Join(", ", AllItems().Where(i => i.GearRarity.ToString() == a[1]).Select(i => $"{i.Id}({i.RequiredSkillLevel})")),
        "worn" => string.Join(", ", S.Equipment.All.Select(e => $"{e.skillId}/{e.slot}={e.itemId}")),
        _ => "?"
    };
}
