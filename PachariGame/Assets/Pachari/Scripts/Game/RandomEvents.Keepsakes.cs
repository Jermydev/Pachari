using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    public enum KeepsakeKind { MapPiece, StoryPage, Dye }

    /// <summary>Something to keep that lay beside a random event: a piece of a treasure map, a story page or a dye.</summary>
    public sealed class Keepsake
    {
        public KeepsakeKind Kind;
        public StoryPage Page;
        public LookItem Dye;

        /// <summary>What the player reads about it.</summary>
        public string Text => Kind switch
        {
            KeepsakeKind.StoryPage => $"You also found an old page of \"{Page.Story.Name}\". It is in your journal now.",
            KeepsakeKind.Dye => $"You also found a dye: {Dye.Name}. Put it on in the Shop, under Outfits.",
            _ => "You also found a piece of a treasure map. It is in your journal now.",
        };
    }

    /// <summary>
    /// One random event in ten has something to keep, on top of the usual and whatever the answer is, also when a risky one
    /// goes wrong. The card says so, and it waits until it is answered. An hour of training with the game open has 1.33
    /// events, so a keepsake comes about every seven and a half hours of that. A third of them are map pieces: a whole map takes
    /// 6.5 hours instead of 7 for somebody who never closes the game, and 7 as before for work done while away.
    /// </summary>
    public sealed partial class RandomEvents
    {
        public const int KeepsakePercent = 10;
        /// <summary>The dearest dyes stay something to save up for. The found one is always one of the cheapest that are missing.</summary>
        public const long DearestDye = 7_000_000;
        private const int DyesToPickFrom = 3;

        /// <summary>Decides whether an event has a keepsake; tests can give it known dice.</summary>
        public Func<double> KeepsakeRoll { get; set; }
        /// <summary>The event that waits has something to keep.</summary>
        public bool HasKeepsake => Waiting != null && keepsakeLot > 0;
        /// <summary>What the last answer brought to keep, or null.</summary>
        public Keepsake LastKeepsake { get; private set; }

        // Drawn when the event appears and saved with it: a third of the numbers for each kind, the rest picks the page or the dye. 0: none.
        private int keepsakeLot;
        private const int Lots = 3000;

        private int DrawKeepsake()
        {
            if ((KeepsakeRoll?.Invoke() ?? Random.NextDouble()) * 100 >= KeepsakePercent) return 0;
            int lot = 1 + Random.Next(Lots);
            return KeepsakeOf(lot) == null ? 0 : lot;
        }

        /// <summary>What a lot stands for now. A player with every page and dye gets no more map pieces for that: then it is null.</summary>
        private Keepsake KeepsakeOf(int lot)
        {
            int kind = (lot - 1) % 3, pick = (lot - 1) / 3;
            if (kind == 0) return new Keepsake { Kind = KeepsakeKind.MapPiece };
            return kind == 1 ? PageToKeep(pick) ?? DyeToKeep(pick) : DyeToKeep(pick) ?? PageToKeep(pick);
        }

        // The next page of a story, never its last one: how a story ends has to be earned where the book says.
        private Keepsake PageToKeep(int pick)
        {
            var next = Stories.All.Select(s => s.Pages.Take(s.Pages.Count - 1).FirstOrDefault(p => !session.Stories.Has(p))).Where(p => p != null).ToList();
            return next.Count == 0 ? null : new Keepsake { Kind = KeepsakeKind.StoryPage, Page = next[pick % next.Count] };
        }

        private Keepsake DyeToKeep(int pick)
        {
            List<LookItem> missing = Wardrobe.Items.Where(i => i.IsDye && i.GoldCost <= DearestDye && !session.Wardrobe.Owns(i.Id)).OrderBy(i => i.GoldCost).Take(DyesToPickFrom).ToList();
            return missing.Count == 0 ? null : new Keepsake { Kind = KeepsakeKind.Dye, Dye = missing[pick % missing.Count] };
        }

        private void GiveKeepsake()
        {
            LastKeepsake = null;
            if (keepsakeLot <= 0) return;
            // Bought or found in the meantime: then it is a map piece after all, for the card has promised something.
            var found = LastKeepsake = KeepsakeOf(keepsakeLot) ?? new Keepsake { Kind = KeepsakeKind.MapPiece };
            switch (found.Kind)
            {
                case KeepsakeKind.StoryPage: session.Stories.Find(found.Page); break;
                case KeepsakeKind.Dye: session.Wardrobe.Add(found.Dye.Id); break;
                default: session.Maps.AddPiece(); break;
            }
        }
    }
}
