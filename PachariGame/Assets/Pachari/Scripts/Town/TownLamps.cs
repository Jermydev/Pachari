using System;
using System.Collections.Generic;

namespace Pachari.Town
{
    /// <summary>What shines in the painted houses.</summary>
    public enum TownLampKind { Lantern, Window, Fire, Violet, Green, Chimney }

    public readonly struct TownLamp
    {
        public readonly TownLampKind Kind;
        /// <summary>Where it is in the picture of its house, in thousandths from the top left.</summary>
        public readonly int X, Y;
        public TownLamp(TownLampKind kind, int x, int y) { Kind = kind; X = x; Y = y; }
    }

    /// <summary>
    /// Where the lanterns, windows, fires and chimneys are in the pictures of the houses (town_[house]_[level]). Measured on the pictures; somebody who paints a house
    /// anew measures it anew. L lantern or candle, W window, F fire, V violet glass, G green glass, C chimney. Rubble has none.
    /// </summary>
    public static class TownLamps
    {
        private static readonly Dictionary<string, string> Measured = new(StringComparer.Ordinal)
        {
            ["apothecary_1"] = "L197,536 F236,795",
            ["apothecary_2"] = "L477,578 V722,717",
            ["apothecary_3"] = "G382,377 L122,637 V786,750",
            ["apothecary_4"] = "G379,347 L87,616 V788,733",
            ["apothecary_5"] = "G343,455 L70,658 V733,700 L102,273",
            ["blacksmith_1"] = "L161,531",
            ["blacksmith_2"] = "F496,612 L174,554 C490,56",
            ["blacksmith_3"] = "F505,655 L198,566 L783,565 C503,55",
            ["blacksmith_4"] = "F442,680 L178,595 L644,600 W771,403 C467,47",
            ["blacksmith_5"] = "F440,681 F631,681 L533,560 L835,578 L886,577 C517,45",
            ["inn_1"] = "L183,505",
            ["inn_2"] = "W674,675 C690,229",
            ["inn_3"] = "W299,488 W423,489 W637,485 W740,483 W301,706 W638,686 W739,684 C697,38",
            ["inn_4"] = "W282,446 W382,446 W565,441 W649,441 W312,309 W594,286 W584,693 W674,682 W838,654 L285,702 L489,714 L207,794 L658,797 C617,30",
            ["inn_5"] = "W448,405 W311,285 W528,277 W318,517 W705,280 W787,273 W700,513 W780,513 W288,695 W711,680 W770,677 L359,687 L543,691 L890,788 L908,520 C610,29",
            ["market_1"] = "L789,353",
            ["market_2"] = "L79,468",
            ["market_3"] = "L62,475 L189,448 L267,469 L377,468 L431,435 L783,527",
            ["market_4"] = "L334,544 L461,549 L542,548 L144,610 L144,610",
            ["market_5"] = "L68,543 L194,544 L492,463 L548,472 L695,471 L801,544 L895,531",
            ["town_hall_1"] = "L251,490",
            ["town_hall_2"] = "W260,555 L475,274",
            ["town_hall_3"] = "W235,568 W743,567 F334,682 F692,681 L503,230",
            ["town_hall_4"] = "W196,627 W293,399 W717,398 W739,625 W813,627 F339,699 F670,702 L497,211",
            ["town_hall_5"] = "W180,384 W223,391 W771,383 W813,392 W177,594 W219,594 W774,592 W813,588 L413,605 L576,605 F325,716 F670,716 F806,762 L494,191",
            ["bakery_1"] = "L186,525 F511,717",
            ["bakery_2"] = "F477,714 C507,47",
            ["bakery_3"] = "F477,738 W253,589 W723,585 C503,38",
            ["bakery_4"] = "F439,741 W233,609 W832,630 C490,35",
            ["bakery_5"] = "F353,663 F522,735 L93,513 L904,614 W769,650 C460,35",
            ["chapel_1"] = "L157,572",
            ["chapel_2"] = "W457,572 L346,780",
            ["chapel_3"] = "W444,556 W245,714 W658,714 L294,776 L588,808",
            ["chapel_4"] = "W447,524 W190,717 W714,721 L328,740 L564,740",
            ["chapel_5"] = "W475,539 W245,710 W723,710 L397,739 L593,755",
            ["library_1"] = "L225,582",
            ["library_2"] = "V500,389",
            ["library_3"] = "V490,391 L317,661 L656,661",
            ["library_4"] = "V387,410 L254,698 L516,700 W723,590 W807,606",
            ["library_5"] = "V387,300 W386,527 L208,707 L271,697 L523,692 L588,701 W736,634 W868,619",
            ["tavern_1"] = "L203,370",
            ["tavern_2"] = "W456,297",
            ["tavern_3"] = "W431,340 L315,560 L545,560 W173,630 W740,636 W859,636",
            ["tavern_4"] = "W462,310 L341,535 L580,535 W163,573 W225,574 W704,571 W766,570 W862,572 L223,743 L711,763",
            ["tavern_5"] = "L323,550 L533,552 W137,571 W221,572 W750,713 L166,165 L320,148 L642,190 L811,167 L184,787 L618,794 W431,300",
            ["watchtower_1"] = "L740,159",
            ["watchtower_2"] = "L551,247",
            ["watchtower_3"] = "L547,279 W545,559 L418,762 L644,766",
            ["watchtower_4"] = "L497,334 L771,362 W494,609 L399,827 L595,829",
            ["watchtower_5"] = "F556,246 L216,264 L856,272 W577,460 W591,584 W593,700 L477,836 L672,835",
        };

        private static readonly Dictionary<string, TownLamp[]> Read = new(StringComparer.Ordinal);

        public static IReadOnlyList<TownLamp> In(string house, int level)
        {
            string key = $"{house}_{level}";
            if (Read.TryGetValue(key, out var lamps)) return lamps;
            return Read[key] = Measured.TryGetValue(key, out string words) ? Array.ConvertAll(words.Split(' '), One) : Array.Empty<TownLamp>();
        }

        private static TownLamp One(string word)
        {
            int comma = word.IndexOf(',');
            return new TownLamp((TownLampKind)"LWFVGC".IndexOf(word[0]), int.Parse(word.Substring(1, comma - 1)), int.Parse(word.Substring(comma + 1)));
        }
    }
}
