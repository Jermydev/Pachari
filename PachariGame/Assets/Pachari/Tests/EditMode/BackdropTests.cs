using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The picture behind a skill's page is loaded when the page opens or will probably be opened next, and is there at once.</summary>
    public class BackdropTests : PageTests
    {
        private static readonly string[] Fine = { "melee", "ranged", "magic", "runecarving" };
        private const string Skills = "Assets/Pachari/Resources/Pachari/Backdrops/", Others = "Assets/Pachari/Art/SkillBackdrops/";

        private Texture2D Shown => root.Q("skill-backdrop").resolvedStyle.backgroundImage.texture;
        private string[] Ahead => screen.BackdropsAhead().Select(f => f.Split('/').Last()).ToArray();
        private SkillDefinition Open(string id) { var skill = database.Get(id); Call("Select", skill); return skill; }

        private static void Mouse<T>(VisualElement on) where T : PointerEventBase<T>, new()
        {
            using var move = PointerEventBase<T>.GetPooled();
            move.target = on;
            on.SendEvent(move);
        }

        [Test]
        public void EverySkillFindsItsPictureByItsNameAndItLooksAsBefore()
        {
            foreach (var skill in database.Skills)
            {
                var picture = skill.Backdrop;
                Assert.AreEqual(Skills + skill.Id + ".png", AssetDatabase.GetAssetPath(picture), skill.Id);
                // Painted finely, without coarse pixels: drawn larger with hard pixels its edges would be jagged ("smooth flat" in PixelArtImporter).
                bool fine = Fine.Contains(skill.Id);
                Assert.AreEqual((fine ? FilterMode.Bilinear : FilterMode.Point, 1), (picture.filterMode, picture.mipmapCount), skill.Id);
                Assert.GreaterOrEqual(picture.width, 1536, skill.Id);
            }
            // The page that has no skill keeps its picture in the style sheet. A new picture for a skill belongs in the other folder, or nobody sees it.
            CollectionAssert.AreEquivalent(new[] { "contracts", "vault" }, Directory.GetFiles(Others, "*.png").Select(Path.GetFileNameWithoutExtension));
        }

        [Test]
        public void ThePictureOfThePageIsThereAtOnceAndTheMovingOneOfTheLastPageIsGone()
        {
            Play(50, true);
            var life = (SceneLife)Get("pageLife");
            var moving = typeof(SceneLife).GetField("picture", Hidden);
            foreach (var skill in database.Skills.Where(s => s.Id != "defence"))
            {
                Open(skill.Id);
                Assert.IsNotNull(Shown, skill.Id);
                if (skill.Id != "fishing") Assert.AreEqual(skill.Backdrop, Shown, skill.Id);
                Assert.AreEqual(Shown, moving.GetValue(life), skill.Id);
            }
        }

        [Test]
        public void FishingShowsItsWaterAndNeverItsOwnPicture()
        {
            Play(50, true);
            var fishing = Open("fishing");
            Assert.IsTrue(fishing.Actions.Any(a => a.AreaScene == Shown.name), Shown.name);
            string water = Shown.name;
            Open("mining");
            CollectionAssert.AreEqual(new[] { water }, Ahead);
        }

        [Test]
        public void TheWorkThePageBeforeAndTheOneUnderTheMouseAreLoadedAhead()
        {
            var session = Play(50, true);
            Open("mining");
            Open("smithing");
            CollectionAssert.AreEqual(new[] { "mining" }, Ahead);
            Call("ShowTown");
            Open("smithing"); // back to the same page: the one before it stays the one before it
            CollectionAssert.AreEqual(new[] { "mining" }, Ahead);
            var wood = database.Get("woodcutting");
            Assert.IsTrue(session.Runner.TryStart(wood.Actions[0]), "it can be worked on");
            CollectionAssert.AreEqual(new[] { "woodcutting", "mining" }, Ahead);

            var row = root.Query<VisualElement>(className: "skill-row").ToList().First(r => r.Q<Label>(className: "skill-row__name")?.text == database.Get("herbalism").DisplayName);
            Mouse<PointerEnterEvent>(row);
            Due(20);
            Mouse<PointerLeaveEvent>(row);
            Due(500);
            CollectionAssert.DoesNotContain(Ahead, "herbalism", "the mouse only passed by");
            Mouse<PointerEnterEvent>(row);
            Due(100);
            CollectionAssert.AreEqual(new[] { "woodcutting", "mining", "herbalism" }, Ahead);
            Open("herbalism");
            CollectionAssert.AreEqual(new[] { "woodcutting", "smithing" }, Ahead);
        }

        [Test]
        public void BeforeTheFirstFightTheCombatButtonLoadsAllThreeClasses()
        {
            Play(1, false);
            foreach (string id in new[] { "melee", "ranged", "magic", "defence" }) ((PlayerSkills)Get("playerSkills")).SetXp(id, 0);
            Open("mining");
            CollectionAssert.IsNotSubsetOf(new[] { "ranged", "magic" }, Ahead);
            Mouse<PointerEnterEvent>(root.Q("nav-combat"));
            Due(100);
            CollectionAssert.IsSubsetOf(new[] { "melee", "ranged", "magic" }, Ahead);
        }
    }
}
