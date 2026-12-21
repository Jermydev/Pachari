using Pachari.Game;

namespace Pachari.Tests
{
    public static class TestPets
    {
        /// <summary>
        /// Companions join by unseeded luck and then help by themselves, with more XP and speed. A test that compares long runs
        /// or measures one must not have that happen half way: here the dice never find one. Only for a session without companions.
        /// </summary>
        public static GameSession WithoutPetLuck(this GameSession session)
        {
            NUnit.Framework.Assert.AreEqual(0, session.Companions.FoundCount, "the companions of this session would be lost");
            session.Companions = new Companions(session.Skills, () => 1.0);
            return session;
        }
    }
}
