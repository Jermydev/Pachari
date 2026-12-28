using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// The enemies as they stand in a fight: 1024 pixels, 1.4 MB each and more than 110 MB together. So the database only holds small ones
    /// (Art/Monsters, 256 pixels), and one of these comes from Resources when a page shows it large. PictureMemory lets it go again.
    /// </summary>
    public static class LargePictures
    {
        public const string Folder = "Pachari/Frontier/";

        /// <summary>At once, whether it was loaded ahead or not: a page never stands there with an empty place. Null when there is no such file.</summary>
        public static Texture2D Of(string file) => file == null ? null : Resources.Load<Texture2D>(file);

        /// <summary>What these enemies look like, with what they can become in the middle of the fight.</summary>
        internal static IEnumerable<string> FilesOf(IEnumerable<CombatEnemyDefinition> enemies) =>
            enemies.Where(e => e != null).SelectMany(e => new[] { e.PictureFile, SecondForms.Of(e.Id)?.PictureFile }).Where(f => f != null).Distinct();
    }

    /// <summary>
    /// Loads the large pictures that a chosen place can bring, beside the running game, and holds them until another place is chosen or the page is left.
    /// The next wave or floor then stands there without a wait for the disk.
    /// </summary>
    public sealed class PicturesAhead
    {
        private readonly List<Texture2D> held = new();
        private object place;

        public void Ask(DungeonDefinition dungeon) { if (IsNew(dungeon)) Load(dungeon.Waves.Select(w => w?.Enemy)); }
        public void Ask(CombatAreaDefinition area) { if (IsNew(area)) Load(area.Enemies); }
        /// <param name="where">Whatever changes when other enemies come: nothing is asked twice for the same one.</param>
        public void Ask(object where, CombatEnemyDefinition first, CombatEnemyDefinition second) { if (IsNew(where)) Load(new[] { first, second }); }

        /// <summary>The page is left, or the place: what is still shown somewhere stays all the same.</summary>
        public void LetGo()
        {
            place = null;
            held.Clear();
        }

        private bool IsNew(object where)
        {
            if (where == null) LetGo();
            if (ReferenceEquals(place, where)) return false;
            place = where;
            return true;
        }

        private void Load(IEnumerable<CombatEnemyDefinition> enemies)
        {
            held.Clear();
            if (!Application.isPlaying) return;
            object own = place;
            foreach (string file in LargePictures.FilesOf(enemies))
            {
                var request = Resources.LoadAsync<Texture2D>(file);
                // The request itself holds nothing: without this line the picture could go again before the fight begins.
                request.completed += _ => { if (ReferenceEquals(own, place) && request.asset is Texture2D picture) held.Add(picture); };
            }
        }
    }

    /// <summary>
    /// Holds the backgrounds of the pages that are probably opened next, loaded beside the running game. Whatever page was not foreseen loads its own at once
    /// (LargePictures.Of): then the click takes a moment longer, but no page ever stands there without its picture.
    /// </summary>
    public sealed class PagesAhead
    {
        private readonly Dictionary<string, Texture2D> held = new(); // null while it is on its way

        /// <summary>From now on these, and no others. What is still shown somewhere stays all the same.</summary>
        public void Ask(IEnumerable<string> files)
        {
            var wanted = new HashSet<string>(files);
            foreach (string file in held.Keys.Where(f => !wanted.Contains(f)).ToList()) held.Remove(file);
            if (!Application.isPlaying) return;
            foreach (string file in wanted)
            {
                if (!held.TryAdd(file, null)) continue;
                var request = Resources.LoadAsync<Texture2D>(file);
                request.completed += _ => { if (held.ContainsKey(file)) held[file] = request.asset as Texture2D; };
            }
        }
    }

    /// <summary>
    /// Pictures that are loaded by name (enemies, landscapes, maps, stories) stay in memory until Unity is told to look for those that nobody holds
    /// any more. That look costs a moment, so it falls together with a change of the page, and only when a good deal has come since the last one.
    /// </summary>
    public sealed class PictureMemory
    {
        /// <summary>So much has to come first. A few large pictures more or less are not worth the look.</summary>
        internal const long Much = 48L << 20;
        internal const float RestSeconds = 30f;

        private long afterLast = -1;
        private float restUntil;
        private bool changed;

        /// <summary>The player has left a page: what only that page showed can go.</summary>
        public void PageChanged() => changed = true;

        /// <summary>Once in every frame, so the old page has let go of its pictures when the look comes.</summary>
        public void Tick(float now)
        {
            if (!changed) return;
            changed = false;
            if (!IsTime(now, (long)Texture.currentTextureMemory)) return;
            Resources.UnloadUnusedAssets().completed += _ => afterLast = (long)Texture.currentTextureMemory;
        }

        internal bool IsTime(float now, long used)
        {
            // What the game starts with is the measure.
            if (afterLast < 0) afterLast = used;
            if (now < restUntil || used - afterLast < Much) return false;
            restUntil = now + RestSeconds;
            return true;
        }
    }
}
