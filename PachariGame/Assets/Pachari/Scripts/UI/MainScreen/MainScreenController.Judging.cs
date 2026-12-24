using System;
using System.Collections.Generic;

namespace Pachari.UI
{
    /// <summary>
    /// Some answers take a while to work out (how safe a dungeon is). The page that asks shows at once and says so, and is told when
    /// the answer is there: a few milliseconds of every picture go into it.
    /// </summary>
    public partial class MainScreenController
    {
        private readonly List<(string page, Func<bool> isKnown, Action then)> judging = new();

        /// <summary>True when it is known already. If not, <paramref name="then"/> is called once it is.</summary>
        private bool IsKnownOr(string page, Func<bool> isKnown, Action then)
        {
            judging.RemoveAll(j => j.page == page);
            if (isKnown()) return true;
            judging.Add((page, isKnown, then));
            return false;
        }

        // One at a time, so a picture never waits for two.
        private void TickJudging()
        {
            if (judging.Count == 0 || !judging[0].isKnown()) return;
            var then = judging[0].then;
            judging.RemoveAt(0);
            then();
        }
    }
}
