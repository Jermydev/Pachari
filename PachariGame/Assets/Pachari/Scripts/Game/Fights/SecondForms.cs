using System;
using System.Collections.Generic;
using Pachari.Localization;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// What becomes of a boss in the middle of its fight: another picture, another name and other moves. Never another strength: it has no health
    /// of its own, and its moves are of the same kinds in the same order as the first ones (SecondFormTests). So the forecast, "safe" and the time away
    /// are true for both forms without knowing of them.
    /// </summary>
    public sealed class SecondForm
    {
        private readonly string name, untilNamed, picture;

        public string BossId { get; }
        public IReadOnlyList<BossMove> Moves { get; }
        /// <summary>Where the change begins on the first picture, from its left and its top, as parts of its size.</summary>
        public Vector2 CrackAt { get; }
        private readonly string cry, cryUntilNamed, note;

        internal SecondForm(string bossId, string name, string untilNamed, string picture, Vector2 crackAt, string cry, string cryUntilNamed, string note, params BossMove[] moves)
        {
            BossId = bossId; this.name = name; this.untilNamed = untilNamed; this.picture = picture; CrackAt = crackAt;
            this.cry = cry; this.cryUntilNamed = cryUntilNamed; this.note = note; Moves = moves;
        }

        /// <summary>The name as this player may read it, by the same rule as the name of the boss (StoryNames).</summary>
        public string Name => StoryNames.IsNamed(BossId) ? PachariLocalization.Get($"form.{BossId}", name) : PachariLocalization.Get($"form.{BossId}.hidden", untilNamed);
        public Texture2D Picture => Resources.Load<Texture2D>(picture);
        internal string PictureFile => picture;
        /// <summary>What is said at the moment of the change, large over the fight.</summary>
        public string Cry => StoryNames.IsNamed(BossId) ? PachariLocalization.Get($"form.{BossId}.cry", cry) : PachariLocalization.Get($"form.{BossId}.cry.hidden", cryUntilNamed);
        /// <summary>The line in the log of the fight.</summary>
        public string Note => PachariLocalization.Get($"form.{BossId}.note", note);
    }

    /// <summary>The bosses that change at half of their health.</summary>
    public static class SecondForms
    {
        /// <summary>The part of the health at which it happens.</summary>
        public const double At = .5;
        /// <summary>So long nobody hits and nobody is hit when the change is shown. Both sides wait, so nothing about the fight is different after it.</summary>
        public const float ShowSeconds = 1.8f;

        private static readonly Dictionary<string, SecondForm> All = new(StringComparer.Ordinal)
        {
            // Her pictures: the queen is the icon of the enemy (BossPicture in Act4ContentGenerator), the monster is named here. The crack begins at the brooch on the
            // queen's collar, so its place belongs to her picture.
            ["hollow_sovereign"] = new SecondForm("hollow_sovereign", "Veyra, the Eclipse", "What Is Under the Collar", "Pachari/Frontier/veyra_monster", new Vector2(.505f, .173f),
                "“Oh,” says Veyra. “Now you have made me untidy.”", "“Oh,” she says. “Now you have made me untidy.”", "The top button holds. Everything else does not.",
                BossMoves.Move("The Great Claw", MoveKind.Crush, MoveLook.Night), BossMoves.Move("Rain of Splinters", MoveKind.Flurry, MoveLook.Stars),
                BossMoves.Move("Ten Winters", MoveKind.Daze, MoveLook.Night)),
        };

        public static IEnumerable<string> Bosses => All.Keys;
        /// <summary>What this boss can become, or null.</summary>
        public static SecondForm Of(string enemyId) => enemyId != null && All.TryGetValue(enemyId, out var form) ? form : null;
        /// <summary>The form it has with this part of its health left: null for the first one, and for all that never change.</summary>
        public static SecondForm With(string enemyId, double healthLeft) => healthLeft <= At ? Of(enemyId) : null;
    }
}
