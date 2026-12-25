using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Pachari.Tests
{
    /// <summary>Hundreds of rules hang on <see cref="Cases"/>: it may hide no fault and leave out no case.</summary>
    public class CasesTests
    {
        private readonly List<string> ran = new();
        private int setUps, tearDowns;

        [SetUp] public void SetUp() => setUps++;
        [TearDown] public void TearDown() => tearDowns++;

        private (string, Action) Case(string name, Action test = null) => (name, () => { ran.Add(name); test?.Invoke(); });

        [Test]
        public void AFaultHidesNoLaterCaseAndNoCasesAreAFaultToo()
        {
            ran.Clear();
            var fault = Assert.Throws<AssertionException>(() => Cases.Run(new[]
                { Case("first"), Case("wrong", () => Assert.AreEqual(1, 2, "the numbers")), Case("thrown", () => throw new InvalidOperationException("broken")), Case("last") }));
            CollectionAssert.AreEqual(new[] { "first", "wrong", "thrown", "last" }, ran);
            StringAssert.Contains("2 faults in 4 of 4 cases", fault.Message);
            StringAssert.Contains("wrong: ", fault.Message);
            StringAssert.Contains("the numbers", fault.Message);
            StringAssert.Contains("thrown: System.InvalidOperationException: broken", fault.Message);
            Assert.Throws<AssertionException>(() => Cases.Run(new (string, Action)[0]));
        }

        [Test]
        public void EachCaseHasASetUpOfItsOwn()
        {
            ran.Clear();
            int before = setUps, after = tearDowns;
            Cases.Run(this);
            CollectionAssert.AreEqual(new[] { "a 1", "a 2", "b 1", "b 2" }, ran);
            Assert.AreEqual((before + 3, after + 3), (setUps, tearDowns), "the first and the last one are those of the test");
        }
        private void EachCaseHasASetUpOfItsOwn([Values("a", "b")] string word, [Values(1, 2)] int number) => ran.Add($"{word} {number}");

        [Test]
        public void OneCaseRunsAlone()
        {
            ran.Clear();
            string was = Environment.GetEnvironmentVariable(Cases.Only);
            try
            {
                Environment.SetEnvironmentVariable(Cases.Only, "sec");
                Assert.Throws<InconclusiveException>(() => Cases.Run(new[] { Case("first"), Case("second") }), "a part is never green");
            }
            finally { Environment.SetEnvironmentVariable(Cases.Only, was); }
            CollectionAssert.AreEqual(new[] { "second" }, ran);
        }
    }
}
