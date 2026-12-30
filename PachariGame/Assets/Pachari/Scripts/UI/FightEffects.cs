using System;
using System.Collections.Generic;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>What a number over a fighter is about; each has its own colour in Lively.uss.</summary>
    public enum FightNumber { Hit, Blow, Blocked, Heal, Friend, Dodged, Barrier, Special, FoeHeal, Miss }

    /// <summary>
    /// The numbers that jump out of a fighter and fade, the small shake when a boss lands a blow and the short flash
    /// on the player when they are hit. One of these lies over a fight's picture and takes no clicks. The labels are
    /// made once and used again, so a raid with many hits shows the newest <see cref="MostNumbers"/> and no more, and
    /// nothing runs between two blows. "Fight effects" in the settings switches it off.
    /// </summary>
    public sealed class FightEffects
    {
        public const int MostNumbers = 6;
        private const long RiseAfterMs = 40, GoneAfterMs = 850, ShakeStepMs = 45;
        private const float FlashSeconds = .2f;
        /// <summary>A hit that takes this part of the target's whole health is a big one, or at least a middling one.</summary>
        public const double BigShare = .25, MiddlingShare = .08;
        private static readonly float[] ShakeSteps = { 5f, -4f, 2f, 0f };
        private static readonly string[] Sizes = { "", "fight-number--middling", "fight-number--big" };

        private sealed class Number
        {
            public Label Label;
            public string Kind, Size;
            public IVisualElementScheduledItem Rise, Hide;
        }

        private readonly VisualElement layer, shaken;
        private readonly Number[] numbers = new Number[MostNumbers];
        private readonly IVisualElementScheduledItem shakeTimer;
        private readonly Dictionary<string, double> friendDamage = new();
        private int next, shakeStep;
        private float flashLeft;
        private RaidFighter watched;
        private int friendFight = -1;

        /// <summary>For a raid, dungeon or tower floor: how the last hit and blow should be shown.</summary>
        public Func<double> FoeHealth;
        public Func<bool> FoeIsBoss, FoeIsWeak;
        /// <summary>What the player hits with now. The element of a mage colors the numbers, and squares of its colors fly off the enemy.</summary>
        public Func<Pachari.Skills.CombatDamageType> OwnType;
        private readonly ElementSparks sparks;
        /// <summary>Where the numbers about the player start, in percent of the scene. A raid boss fills the middle, so there they keep to the edge.</summary>
        public float OwnSide = 14f;

        /// <param name="scene">The fight's picture area; the numbers lie over it.</param>
        /// <param name="shaken">What shakes when a boss lands a blow.</param>
        public FightEffects(VisualElement scene, VisualElement shaken)
        {
            this.shaken = shaken;
            layer = new VisualElement { name = "fight-numbers", pickingMode = PickingMode.Ignore };
            layer.AddToClassList("fight-numbers");
            for (int i = 0; i < numbers.Length; i++)
            {
                var number = new Number { Label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false } };
                number.Label.AddToClassList("fight-number");
                number.Label.style.display = DisplayStyle.None;
                number.Rise = Timer(() => number.Label.AddToClassList("fight-number--rise"));
                number.Hide = Timer(() => number.Label.style.display = DisplayStyle.None);
                number.Label.RegisterCallback<GeometryChangedEvent>(_ => KeepInside(number.Label));
                layer.Add(number.Label);
                numbers[i] = number;
            }
            sparks = new ElementSparks(layer);
            shakeTimer = layer.schedule.Execute(Shake).Every(ShakeStepMs); // a one-off timer can't start itself again
            shakeTimer.Pause();
            scene.Add(layer);
        }

        /// <summary>The name of a special attack is long: it moves to the left until all of it is inside the picture.</summary>
        private void KeepInside(Label label)
        {
            if (LeftInside(label.layout.x, label.layout.width, layer.layout.width) is { } left) label.style.left = left;
        }

        private const float Edge = 8f;
        /// <summary>Where a text of this width has to begin, or null when it lies inside already.</summary>
        internal static float? LeftInside(float x, float width, float room) =>
            !(width > 0f) || !(room > 0f) || x + width <= room - Edge + .5f ? null : Mathf.Max(0f, room - Edge - width) is var left && Mathf.Abs(left - x) > .5f ? left : (float?)null;

        private IVisualElementScheduledItem Timer(Action action)
        {
            var timer = layer.schedule.Execute(action);
            timer.Pause();
            return timer;
        }

        private bool Wanted => GameSettings.FightEffects && LivelyTouches.IsShown(layer);

        /// <summary>0 for a small hit, 1 for a middling one, 2 for a big one.</summary>
        public static int SizeOf(double amount, double targetHealth) =>
            targetHealth <= 0 || amount < targetHealth * MiddlingShare ? 0 : amount < targetHealth * BigShare ? 1 : 2;

        public static string TextOf(FightNumber kind, long amount) =>
            kind == FightNumber.Miss ? "Miss" : kind == FightNumber.Blocked ? "Blocked" : kind == FightNumber.Dodged ? "Dodged!" : kind == FightNumber.Barrier ? $"-{amount:N0}" : kind is FightNumber.Heal or FightNumber.FoeHeal ? $"+{amount:N0}" : kind == FightNumber.Blow ? $"-{amount:N0}" : amount.ToString("N0");

        /// <summary>The numbers on screen now.</summary>
        public int Shown
        {
            get { int shown = 0; foreach (var number in numbers) if (number.Label.style.display != DisplayStyle.None) shown++; return shown; }
        }

        /// <summary>A number jumps out: of the enemy for the group's hits, of the player for everything else.</summary>
        /// <param name="words">Said instead of the number alone.</param>
        public void Say(FightNumber kind, long amount, int size = 0, string words = null)
        {
            if (!Wanted) return;
            int slot = next;
            next = (next + 1) % MostNumbers; // the oldest makes room
            var number = numbers[slot];
            var label = number.Label;
            if (number.Kind != null) label.RemoveFromClassList(number.Kind);
            if (!string.IsNullOrEmpty(number.Size)) label.RemoveFromClassList(number.Size);
            label.RemoveFromClassList("fight-number--rise");
            number.Kind = kind switch
            {
                FightNumber.Hit => "fight-number--hit", FightNumber.Blow => "fight-number--blow", FightNumber.Blocked => "fight-number--blocked",
                FightNumber.Heal or FightNumber.FoeHeal => "fight-number--heal", FightNumber.Dodged => "fight-number--dodged", FightNumber.Barrier => "fight-number--barrier", FightNumber.Special => "fight-number--special", FightNumber.Miss => "fight-number--miss", _ => "fight-number--friend"
            };
            number.Size = Sizes[Mathf.Clamp(size, 0, 2)];
            label.AddToClassList(number.Kind);
            if (number.Size.Length > 0) label.AddToClassList(number.Size);
            label.text = words ?? TextOf(kind, amount);
            label.style.color = StyleKeyword.Null;
            if (kind == FightNumber.Hit && OwnType?.Invoke() is { } type && Pachari.Skills.DamageTypes.IsElement(type))
            {
                label.style.color = DamageColours.ForWords(type);
                sparks.Fly(type);
            }
            // Each slot has its own place, so numbers that come quickly after each other don't cover one another.
            bool onFoe = kind is FightNumber.Hit or FightNumber.Friend or FightNumber.Special or FightNumber.FoeHeal or FightNumber.Miss;
            label.style.left = Length.Percent((onFoe ? 62f : OwnSide) + slot * 7 % 5 * 4f);
            label.style.top = Length.Percent((onFoe ? 34f : 44f) + slot * 5 % 3 * 5f);
            label.style.display = DisplayStyle.Flex;
            number.Rise.ExecuteLater(RiseAfterMs); // after it has been drawn once, so it moves from there
            number.Hide.ExecuteLater(GoneAfterMs);
        }

        /// <summary>The enemy's blow got through: a number, a flash, and a shake when it is a boss or a crushing blow.</summary>
        public void Blow(long amount, double maximumHealth, bool byBoss, bool crushing = false)
        {
            if (!Wanted) return;
            Say(FightNumber.Blow, amount, SizeOf(amount, maximumHealth), crushing ? $"Crushing blow {amount:N0}" : null);
            flashLeft = FlashSeconds;
            if (!byBoss && !crushing || shaken == null) return;
            shakeStep = 0;
            shakeTimer.Resume();
        }

        private void Shake()
        {
            float offset = ShakeSteps[shakeStep++];
            if (shakeStep < ShakeSteps.Length) { shaken.style.translate = new Translate(offset, 0); return; }
            shaken.style.translate = StyleKeyword.Null;
            shakeTimer.Pause();
        }

        /// <summary>The fighter's colour while they were just hit. Called from a loop that draws the fight anyway.</summary>
        public Color Flash(Color usual, float deltaSeconds)
        {
            if (flashLeft <= 0f) return usual;
            float part = flashLeft / FlashSeconds;
            flashLeft = Mathf.Max(0f, flashLeft - deltaSeconds);
            return Color.Lerp(usual, new Color(1f, .42f, .34f), part * part);
        }

        private const long BetweenQuickHitsMs = 90;

        /// <summary>A special attack went off: its name with its damage, and for the quick ones a number for every hit.</summary>
        public void Special(SpecialAttack attack, long damage)
        {
            SoundEffects.PlayCue(Cue.Special);
            if (!Wanted) return;
            long each = damage / attack.Hits;
            Say(FightNumber.Special, each, 1, damage <= 0 ? attack.Name : $"{attack.Name} {each:N0}");
            for (int i = 1; i < attack.Hits; i++) layer.schedule.Execute(() => Say(FightNumber.Special, each)).StartingIn(i * BetweenQuickHitsMs);
        }

        /// <summary>A heavy blow was withstood; with a number when the player struck back.</summary>
        public void Withstand(long struckBack)
        {
            Say(FightNumber.Dodged, 0, 1, GuardRules.Shout(struckBack > 0));
            if (struckBack > 0) Say(FightNumber.Hit, struckBack, 1);
            Moves?.Withstood(struckBack > 0);
        }

        /// <summary>The warning and the pictures of a boss's moves, where this fight shows them.</summary>
        public BossMoveFx Moves;
        /// <summary>The two special attacks beside the fight.</summary>
        public SpecialBar Specials;

        // Raids, dungeons together and the tower ------------------------------------------------------

        /// <summary>Follows this fighter's blows; null when there is none.</summary>
        public void Watch(RaidFighter fighter)
        {
            if (watched == fighter) return;
            if (watched != null) { watched.Struck -= OnStruck; watched.HeavyBlowHit -= OnHeavyBlow; }
            watched = fighter;
            if (watched != null) { watched.Struck += OnStruck; watched.HeavyBlowHit += OnHeavyBlow; }
            else Moves?.Stop();
        }

        private void OnHeavyBlow(BossMove move) => Moves?.Alert();

        /// <summary>What has to be drawn anew while this fighter fights.</summary>
        public void ShowFighter(string style, int styleLevel)
        {
            if (watched == null) return;
            Moves?.Warn();
            Specials?.Show(watched.Special.Pair(style, styleLevel), watched.SpecialCharge);
        }

        private void OnStruck(RaidStrike strike, int amount)
        {
            if (!LivelyTouches.IsShown(layer)) return;
            if (strike == RaidStrike.Special) { Specials?.Flash(watched.LastSpecial); Special(watched.LastSpecial, amount); }
            else if (strike == RaidStrike.Wound) Say(FightNumber.Special, amount);
            else if (strike == RaidStrike.Move) Moves?.Land(watched.LastMove, watched.Boss.Id);
            else if (strike == RaidStrike.Cloud) Blow(amount, watched.MaximumHealth, false);
            else if (strike == RaidStrike.Hit)
            {
                SoundEffects.PlayCue(Cue.Hit);
                Say(FightNumber.Hit, amount, FoeIsWeak?.Invoke() == true ? 2 : Math.Max(1, SizeOf(amount, FoeHealth?.Invoke() ?? 0)));
            }
            else if (strike == RaidStrike.Blow) { SoundEffects.PlayCue(Cue.Hit); Blow(amount, watched.MaximumHealth, FoeIsBoss?.Invoke() == true, watched.WasCrushed); }
            else if (strike == RaidStrike.Blocked) { SoundEffects.PlayCue(Cue.Block); Say(FightNumber.Blocked, 0); }
            else if (strike == RaidStrike.Dodged) { SoundEffects.PlayCue(Cue.Block); Say(FightNumber.Dodged, 0); }
            else if (strike == RaidStrike.Missed) Say(FightNumber.Miss, 0);
            else if (strike == RaidStrike.Barrier) Say(FightNumber.Barrier, amount);
            else if (strike is RaidStrike.Withstood or RaidStrike.StruckBack) Withstand(amount);
            else Say(FightNumber.Heal, amount);
        }

        /// <summary>The damage of everyone else in the group, as the host tells it: what they did since the last time.</summary>
        public void WatchFriends(RaidFightLine fight, string ownKey)
        {
            bool known = friendFight == fight.id;
            if (!known) { friendDamage.Clear(); friendFight = fight.id; }
            foreach (var fighter in fight.fighters)
            {
                if (fighter.player == null || fighter.player == ownKey) continue;
                bool seen = friendDamage.TryGetValue(fighter.player, out double before);
                if (seen && fighter.damage == before) continue;
                friendDamage[fighter.player] = fighter.damage;
                if (seen && fighter.damage - before >= 1) Say(FightNumber.Friend, (long)(fighter.damage - before));
            }
        }
    }
}
