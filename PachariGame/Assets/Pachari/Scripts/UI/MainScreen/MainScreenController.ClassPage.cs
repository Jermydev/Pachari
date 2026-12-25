using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Until the first fight the Combat button opens this: the three classes, large, and what each is about. Afterwards the three buttons on top of the
    /// page are enough. A link that names a class goes straight to it.
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly (string id, string text)[] ClassTexts =
        {
            ("melee", "Sword and shield. Strong armor."), ("ranged", "Bow and arrows. Hard to hit."), ("magic", "Staff or wand. A magic barrier."),
        };

        private VisualElement classPage;
        private bool IsClassPageShown => classPage?.panel != null && classPage.parent.ClassListContains("combat-stage--class");

        /// <summary>Nobody has fought yet in this profile. An older save that does not know its last fight has XP from it.</summary>
        private bool IsBeforeFirstFight => combat != null && combat.CurrentEnemy == null && string.IsNullOrEmpty(combat.LastFight.style)
            && CombatSkills.Ids.All(id => currentSession.Skills.GetXp(id) == 0);

        private void ShowClassPage(bool shown)
        {
            if (combatPanel?.ClassStrip.parent is not { } stage) return;
            stage.EnableInClassList("combat-stage--class", shown);
            if (!shown) return;
            stage.Q("class-page")?.RemoveFromHierarchy();
            stage.Add(classPage = Div("class-page"));
            classPage.name = "class-page";
            classPage.Add(Words("Choose your class", "class-page__title"));
            classPage.Add(Words("Your class decides your gear and your level in a fight. You can change it before every fight.", "class-page__text"));
            var cards = Div("class-page__cards");
            string mine = lastClass ?? ArmedStyle;
            foreach (var (id, text) in ClassTexts)
                if (database.Get(id) is { } skill) cards.Add(ClassCard(skill, text, id == mine));
            classPage.Add(cards);
            if (database.Get("defence") is { } defence) classPage.Add(DefenceBoard(defence));
        }

        private Button ClassCard(SkillDefinition skill, string text, bool isMine)
        {
            var card = new Button(() => Select(skill)) { name = "class-card-" + skill.Id };
            card.AddToClassList("class-card");
            card.EnableInClassList("class-card--mine", isMine);
            var place = Still(Div("class-card__place", "class-card__place--" + skill.Id));
            if (skill.Backdrop != null) place.style.backgroundImage = skill.Backdrop;
            var light = new VisualElement { pickingMode = PickingMode.Ignore };
            light.AddToClassList("class-card__light");
            light.generateVisualContent += DrawLightFromBelow;
            place.Add(light);
            place.Add(new Image { image = ClassPicture(skill.Id), scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore });
            place[1].AddToClassList("class-card__figure");
            card.Add(place);
            card.Add(NameAndLevel(skill));
            card.Add(LevelBar(skill));
            card.Add(Still(Words(text, "class-card__text")));

            var weapon = database.FindItem(combat.GetEquippedItemId(skill.Id, EquipmentSlot.Tool));
            var worn = Still(Div("class-card__weapon"));
            var icon = new Image { image = weapon != null ? weapon.Icon : skill.Icon, scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            GearPicture.ShowSmall(icon, weapon?.Icon ?? skill.Icon);
            icon.AddToClassList("class-card__weapon-icon");
            icon.EnableInClassList("class-card__weapon-icon--none", weapon == null);
            worn.Add(icon);
            worn.Add(Still(Words(weapon != null ? weapon.DisplayName : "No weapon yet", "class-card__weapon-name")));
            card.Add(worn);
            // The whole card is the button, so what looks like one is only drawn.
            var go = Still(Words($"{(isMine ? "Go on as" : "Choose")} {skill.DisplayName}", "button", "class-card__go"));
            go.EnableInClassList("button--primary", isMine);
            card.Add(go);
            if (isMine) card.Add(Still(Words("Your class", "class-card__mine")));
            return card;
        }

        // A soft light in the color of the class (its "color" in the style sheet): full at the feet, gone at the edge.
        private static void DrawLightFromBelow(MeshGenerationContext context)
        {
            const int Parts = 40, Rings = 5;
            var element = context.visualElement;
            var size = element.contentRect.size;
            if (!(size.x > 1f && size.y > 1f)) return;
            var full = element.resolvedStyle.color;
            var mesh = context.Allocate(1 + Rings * (Parts + 1), Parts * 3 * (2 * Rings - 1));
            var middle = new UnityEngine.Vector2(size.x * .5f, size.y * .96f);
            mesh.SetNextVertex(new Vertex { position = new UnityEngine.Vector3(middle.x, middle.y, Vertex.nearZ), tint = full });
            // The light falls off softly, so there is no edge to be seen.
            for (int ring = 1; ring <= Rings; ring++)
            {
                float far = ring / (float)Rings, strength = (1f - far) * (1f - far);
                var tint = new UnityEngine.Color(full.r, full.g, full.b, full.a * strength);
                for (int i = 0; i <= Parts; i++)
                {
                    float turn = UnityEngine.Mathf.PI * 2f * i / Parts;
                    mesh.SetNextVertex(new Vertex { position = new UnityEngine.Vector3(middle.x + UnityEngine.Mathf.Cos(turn) * size.x * .74f * far, middle.y + UnityEngine.Mathf.Sin(turn) * size.y * 1.1f * far, Vertex.nearZ), tint = tint });
                }
            }
            void Triangle(int a, int b, int c) { mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)b); mesh.SetNextIndex((ushort)c); }
            for (int i = 1; i <= Parts; i++) Triangle(0, i, i + 1);
            for (int ring = 1; ring < Rings; ring++)
                for (int i = 0; i < Parts; i++)
                {
                    int inner = 1 + (ring - 1) * (Parts + 1) + i, outer = inner + Parts + 1;
                    Triangle(inner, outer, outer + 1);
                    Triangle(inner, outer + 1, inner + 1);
                }
        }

        private Button DefenceBoard(SkillDefinition defence)
        {
            var board = new Button(() => OpenMasteryOf(defence)) { name = "class-card-defence" };
            board.AddToClassList("class-page__defence");
            var icon = new Image { image = defence.Icon, scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("class-page__defence-icon");
            board.Add(icon);
            var words = Still(Div("class-page__defence-words"));
            words.Add(NameAndLevel(defence));
            words.Add(LevelBar(defence));
            words.Add(Still(Words("For all three classes. Every fight trains it. It gives you more health and makes blows weaker.", "class-card__text")));
            board.Add(words);
            return board;
        }

        private VisualElement NameAndLevel(SkillDefinition skill)
        {
            var line = Still(Div("class-card__line"));
            line.Add(Still(Words(skill.DisplayName, "class-card__name")));
            line.Add(Still(Words($"Level {currentSession.Skills.GetLevel(skill.Id)}", "class-card__level")));
            return line;
        }

        private VisualElement LevelBar(SkillDefinition skill)
        {
            var bar = Still(Div("bar", "class-card__bar"));
            var fill = Still(Div("bar__fill"));
            fill.style.width = Length.Percent(XpTable.ProgressInLevel(currentSession.Skills.GetXp(skill.Id)) * 100f);
            bar.Add(fill);
            return bar;
        }
    }
}
