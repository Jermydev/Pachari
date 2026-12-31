using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Camp;
using Pachari.Localization;
using Pachari.Save;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The wood and gold look: its letters, frames, folding panels, the full-screen camp, and saves and players from before it.</summary>
    public class WoodLookTests
    {
        private const string Ui = "Assets/Pachari/UI/";

        [Test] public void OnlyLanguagesTheLettersCoverUseThem() => Cases.Run(this);
        [Case("en", true)]
        [Case("de", true)]
        [Case("pl", false)]
        [Case("ru", false)]
        [Case("ja", false)]
        private void OnlyLanguagesTheLettersCoverUseThem(string language, bool own) =>
            Assert.AreEqual(own, PachariLocalization.UsesGameFonts(language));

        [Test] public void TheLettersHoldEveryLetterOfTheirLanguages() => Cases.Run(this);
        [Case("Merriweather-Bold")]
        [Case("AlegreyaSansEvenDigits-Medium")]
        [Case("AlegreyaSansEvenDigits-Bold")]
        private void TheLettersHoldEveryLetterOfTheirLanguages(string name)
        {
            var font = AssetDatabase.LoadAssetAtPath<FontAsset>(Ui + "Fonts/" + name + ".asset");
            Assert.IsNotNull(font);
            foreach (char letter in "ABCXYZabcxyz0123456789.,:;!?%+-/()'&ÄÖÜäöüßÀÂÇÉÈÊËÎÏÔŒÙÛàâçéèêëîïôœùûñÑ¿¡áíóúãõ·×–€")
                Assert.IsTrue(font.HasCharacter(letter), $"{name} has no '{letter}'");
        }

        [Test]
        public void NumbersAreEquallyWideSoListsLineUp()
        {
            var font = AssetDatabase.LoadAssetAtPath<FontAsset>(Ui + "Fonts/AlegreyaSansEvenDigits-Medium.asset");
            var widths = "0123456789".Select(d =>
            {
                Assert.IsTrue(font.TryGetGlyphIndex(d, out uint glyph));
                Assert.IsTrue(font.TryGetGlyphMetrics(glyph, out var metrics));
                return Mathf.RoundToInt(metrics.horizontalAdvance);
            }).Distinct().ToList();
            Assert.AreEqual(1, widths.Count);
        }

        [Test]
        public void EveryPictureAndLetterTheThemeNamesExists()
        {
            foreach (Match named in Regex.Matches(File.ReadAllText(Ui + "WoodTheme.uss"), "url\\(\"([^\"]+)\"\\)"))
                Assert.IsTrue(File.Exists(Path.Combine(Ui, named.Groups[1].Value)), named.Value);
        }

        [Test]
        public void AFoldedPanelStaysFoldedNextTime()
        {
            const string key = "test-panel";
            PlayerPrefs.DeleteKey("Pachari.Folded." + key);
            try
            {
                var panel = new FoldPanel(key, "Test");
                Assert.IsFalse(panel.Folded);
                panel.Folded = true;
                Assert.AreEqual(DisplayStyle.None, panel.Body.style.display.value);
                Assert.IsTrue(new FoldPanel(key, "Test").Folded);
                panel.Folded = false;
                Assert.IsFalse(new FoldPanel(key, "Test").Folded);
            }
            finally { PlayerPrefs.DeleteKey("Pachari.Folded." + key); }
        }

        [Test] public void TheCampPictureAlwaysCoversItsArea() => Cases.Run(this);
        [Case(1600f, 950f)]
        [Case(1300f, 780f)]
        [Case(2400f, 900f)]
        [Case(700f, 900f)]
        private void TheCampPictureAlwaysCoversItsArea(float width, float height)
        {
            float scale = CampView.CoverScale(width, height, 480f, 270f);
            Assert.GreaterOrEqual(480f * scale, width - .01f);
            Assert.GreaterOrEqual(270f * scale, height - .01f);
            Assert.IsTrue(Mathf.Approximately(480f * scale, width) || Mathf.Approximately(270f * scale, height), "no larger than needed");
        }

        [Test]
        public void ASignKeepsClearOfThePanel()
        {
            Assert.AreEqual(400f, CampView.SignMiddle(400f, 200f, 0f), "nothing in the way");
            Assert.AreEqual(450f, CampView.SignMiddle(400f, 200f, 350f), "its left end beside the panel");
            Assert.AreEqual(700f, CampView.SignMiddle(700f, 200f, 350f), "far enough already");
        }

        [Test]
        public void ASignAtTheBackKeepsClearOfTheCampPanel()
        {
            Assert.AreEqual(900f, CampView.SignMiddle(1000f, 200f, 0f, 1000f), "its right end where the panel begins");
            Assert.AreEqual(800f, CampView.SignMiddle(800f, 200f, 0f, 1000f), "far enough already");
            Assert.AreEqual(450f, CampView.SignMiddle(400f, 200f, 350f, 1400f), "the left panel still counts");
        }

        [Test]
        public void ASignAtTheBackStaysBelowTheNameOfThePage()
        {
            var name = new UnityEngine.Rect(400f, 8f, 200f, 30f);
            var sign = new UnityEngine.Vector2(150f, 60f);
            Assert.AreEqual(90f, CampView.SignEnd(90f, 200f, sign, name), "beside it");
            Assert.AreEqual(102f, CampView.SignEnd(90f, 380f, sign, name), "under it");
            Assert.AreEqual(130f, CampView.SignEnd(130f, 380f, sign, name), "low enough already");
            Assert.AreEqual(90f, CampView.SignEnd(90f, 380f, sign, default), "nothing there");
        }

        [Test]
        public void ASignInFrontKeepsItsLastLineInThePicture()
        {
            Assert.AreEqual(700f, CampView.SignTop(700f, 80f, 900f), "enough room below");
            Assert.AreEqual(816f, CampView.SignTop(850f, 80f, 900f), "higher, so that all of it is seen");
            Assert.AreEqual(850f, CampView.SignTop(850f, float.NaN, 900f), "not measured yet");
        }

        [Test]
        public void TheLargeCampHasTheSeatsOfTheSmallOne()
        {
            CampLayout Load(string file) => CampLayout.Parse(AssetDatabase.LoadAssetAtPath<UnityEngine.TextAsset>("Assets/Pachari/Art/Camp/" + file).text);
            CampLayout small = Load("camp_layout.json"), large = Load("camp_large_layout.json");
            CollectionAssert.AreEqual(small.seats.SelectMany(s => s.pos), large.seats.SelectMany(s => s.pos));
            CollectionAssert.AreEqual(small.fire, large.fire);
            Assert.AreEqual(4, large.front.Length);
        }

        [Test] public void TheLargeCampPicturesAreCompressed() => Cases.Run(this);
        [Case("camp_large_moon")]
        [Case("camp_large_light_left")]
        [Case("camp_large_light_center")]
        [Case("camp_large_light_right")]
        private void TheLargeCampPicturesAreCompressed(string name) =>
            Assert.AreEqual(TextureFormat.BC7, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pachari/Art/Camp/" + name + ".png").format);

        [Test]
        public void TheFineFlameHasTheShapeOfTheCoarseOne()
        {
            using var coarse = new PixelFire(seed: 5);
            using var fine = new PixelFire(seed: 5, fine: true);
            Assert.AreEqual(coarse.Texture.width * 2, fine.Texture.width);
            Assert.AreEqual(coarse.FlameTop(), fine.FlameTop());
            float Filled(PixelFire fire) => fire.Texture.GetPixels32().Count(p => p.a > 0) / (float)(fire.Texture.width * fire.Texture.height);
            Assert.AreEqual(Filled(coarse), Filled(fine), .03f);
        }

        [Test]
        public void ASaveWithTheOldScoreboardStillLoads()
        {
            string folder = Path.Combine(Path.GetTempPath(), "pachari-look-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var saves = new SaveSystem(folder);
                saves.Save(0, new SaveData { profileName = "Wren", gold = 77 });
                string file = saves.PathFor(0);
                string json = File.ReadAllText(file);
                File.WriteAllText(file, json.Insert(json.IndexOf('{') + 1,
                    "\"campScoreWeek\":740000,\"campScoreOwn\":[{\"id\":\"a\",\"name\":\"Wren\",\"done\":[1,2,3,4]}],\"campScoreHelpers\":[{\"id\":\"b\",\"name\":\"Ash\",\"done\":[5]}],"));
                var read = saves.Load(0);
                Assert.IsNotNull(read);
                Assert.AreEqual("Wren", read.profileName);
                Assert.AreEqual(77, read.gold);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }
    }
}
