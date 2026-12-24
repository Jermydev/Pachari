using NUnit.Framework;
using Pachari.Game;

namespace Pachari.Tests
{
    /// <summary>The story can rest behind one switch (StorySwitch), and its tests keep it whole meanwhile: all tests run with it, but for StorySwitchTests.</summary>
    [SetUpFixture]
    public sealed class StorySwitchSetUp
    {
        private bool before;
        [OneTimeSetUp] public void On() { before = StorySwitch.IsOn; StorySwitch.IsOn = true; }
        [OneTimeTearDown] public void Back() => StorySwitch.IsOn = before;
    }
}
