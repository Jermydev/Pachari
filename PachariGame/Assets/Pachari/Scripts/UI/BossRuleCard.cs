using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The rule of a dungeon boss in a few lines, with its sign, what helps and whether the player has it. The same
    /// card stands on the dungeon's page, beside the fight and on the page for dungeons together.
    /// </summary>
    public sealed class BossRuleCard : VisualElement
    {
        private readonly Image picture = new() { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        private readonly Label title = Words("boss-rule__title"), text = Words("boss-rule__text"), help = Words("boss-rule__help");
        private string shown;

        public BossRuleCard()
        {
            AddToClassList("boss-rule");
            picture.AddToClassList("boss-rule__picture");
            Add(picture);
            var words = new VisualElement();
            words.AddToClassList("boss-rule__words");
            words.Add(title);
            words.Add(text);
            words.Add(help);
            Add(words);
            style.display = DisplayStyle.None;
        }

        private static Label Words(string kind)
        {
            var label = new Label();
            label.AddToClassList(kind);
            return label;
        }

        /// <summary>Shows this rule for a fighter of this style, or nothing when there is none.</summary>
        public void Show(BossRule rule, string fighter, CombatManager combat, SkillDatabase database, bool together = false)
        {
            style.display = rule == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (rule == null) { shown = null; return; }
            bool ready = combat != null && combat.IsReadyFor(rule, fighter);
            bool drunk = combat != null && combat.AnsweredByBrew(rule);
            // Asked for with every redraw of a fight: only what changed is written again.
            string now = $"{rule.BossId}/{fighter}/{ready}/{drunk}/{together}/{StoryNames.IsHidden(rule.BossId)}";
            if (now == shown) return;
            shown = now;
            picture.image = Signs.Of(rule) ?? PictureOf(database, rule.Picture(fighter));
            title.text = StoryNames.IsHidden(rule.BossId) ? "BOSS RULE" : $"BOSS RULE  ·  {rule.Name}";
            text.text = together ? rule.TextTogether : rule.Text;
            var draught = BrewCatalog.Against(rule.BossId) is { } brew ? database?.FindItem(brew.ItemId)?.DisplayName : null;
            help.text = drunk ? $"Your {draught} takes care of it."
                : $"{rule.HelpLine(fighter)} {rule.State(ready)}" + (!ready && draught != null ? $" A {draught} helps as well." : "");
            EnableInClassList("boss-rule--ready", ready);
        }

        /// <summary>The picture behind a name like "item:maple_spear", "slot:Helmet", "skill:defence" or "special:deep_cut".</summary>
        internal static Texture2D PictureOf(SkillDatabase database, string name)
        {
            int at = name.IndexOf(':');
            string id = name[(at + 1)..];
            return name[..at] switch
            {
                "item" => database.FindItem(id)?.Icon,
                "skill" => database.Get(id)?.Icon,
                "slot" => Resources.Load<Texture2D>("Pachari/EquipmentSlots/" + id.ToLowerInvariant()),
                "event" => Resources.Load<Texture2D>("Pachari/Events/" + id),
                "special" => Resources.Load<Texture2D>("Pachari/Specials/" + id),
                "sign" => Signs.Of(id),
                _ => null
            };
        }
    }
}
