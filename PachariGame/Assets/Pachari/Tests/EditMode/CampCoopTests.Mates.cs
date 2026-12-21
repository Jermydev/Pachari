using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Camp;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The lines of the campmates in "Trade and chat".</summary>
    public partial class CampCoopTests
    {
        [Test]
        public void ANameTakesTheColourOfTheSeatWhenTheHostsListCorrectsIt()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var net = new Net();
            net.Join(50);
            net.Join(30);
            net.Slow = true;
            var late = net.Join(2);

            var holder = new GameObject("screen");
            try
            {
                holder.SetActive(false);
                var screen = holder.AddComponent<MainScreenController>();
                object Call(string name, params object[] with) => typeof(MainScreenController).GetMethod(name, hidden).Invoke(screen, with);
                typeof(MainScreenController).GetField("campLink", hidden).SetValue(screen, late.sync);
                late.sync.Changed += () => Call("OnCampPlayersChanged"); // as the screen does when it opens
                var line = (VisualElement)Call("MateLine", late.lobby.Members.Single(m => m.Id == 30));
                Call("RefreshMates");
                int Seat() => late.sync.Players.Single(p => p.Id == 30).Seat;
                int guess = Seat();
                net.Deliver();
                Assert.AreEqual((2, 1), (guess, Seat()), "a guest guesses the seats until the host's list arrives");
                Assert.AreEqual((Color)CampSeats.Color(Seat()), line.Q<Label>().style.color.value);
            }
            finally { Object.DestroyImmediate(holder); }
        }
    }
}
