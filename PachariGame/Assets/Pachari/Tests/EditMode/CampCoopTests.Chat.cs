using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Online;

namespace Pachari.Tests
{
    /// <summary>Camp chat and reactions: they reach everyone, nobody can speak for someone else, and spam is dropped.</summary>
    public partial class CampCoopTests
    {
        private sealed class Talker
        {
            public FakeLobby Lobby;
            public ChatSync Chat;
            public readonly List<ChatSync.Line> Lines = new();
            public readonly List<(ulong who, string id)> Reactions = new();
            public readonly List<string> Notes = new();
        }

        private static Talker JoinTalker(Net net, ulong id)
        {
            var t = new Talker { Lobby = net.Join(id).lobby };
            t.Chat = new ChatSync(t.Lobby);
            t.Chat.LineReceived += l => t.Lines.Add(l);
            t.Chat.ReactionReceived += (who, r) => t.Reactions.Add((who, r));
            t.Chat.Notice += n => t.Notes.Add(n);
            return t;
        }

        [Test]
        public void ALineFromAnyoneReachesEveryoneWithTheirName()
        {
            var net = new Net();
            Talker host = JoinTalker(net, 1), a = JoinTalker(net, 2), b = JoinTalker(net, 3);
            Assert.IsTrue(a.Chat.Say("  hello   camp  "));
            net.Deliver();
            foreach (var t in new[] { host, a, b })
            {
                Assert.AreEqual(1, t.Lines.Count);
                Assert.AreEqual("hello camp", t.Lines[0].Text);
                Assert.AreEqual(2ul, t.Lines[0].From);
                Assert.AreEqual("Player 2", t.Lines[0].Name);
            }
            host.Chat.Tick(5);
            Assert.IsTrue(host.Chat.Say("hi"));
            net.Deliver();
            Assert.AreEqual(2, b.Lines.Count);
            Assert.AreEqual(1ul, b.Lines[1].From);
        }

        [Test]
        public void TextIsCleanedAndNothingIsSentWhenNothingIsLeft()
        {
            Assert.AreEqual("a b", CampChat.Clean("a|b"[0] + " " + "b"));
            Assert.AreEqual("ab", CampChat.Clean("a|b"));
            Assert.IsNull(CampChat.Clean("   "));
            Assert.IsNull(CampChat.Clean("|||"));
            Assert.IsNull(CampChat.Clean(null));
            Assert.AreEqual(CampChat.MaxLength, CampChat.Clean(new string('x', 500)).Length);
            Assert.AreEqual("hi there", CampChat.Clean("hi\u0007\n\tthere"));
            var net = new Net();
            var a = JoinTalker(net, 1); JoinTalker(net, 2);
            Assert.IsFalse(a.Chat.Say("   "));
            var alone = new Net();
            Assert.IsFalse(JoinTalker(alone, 5).Chat.Say("anyone?"));
        }

        [Test]
        public void NobodyCanSpeakForSomeoneElse()
        {
            var net = new Net();
            Talker host = JoinTalker(net, 1), a = JoinTalker(net, 2), b = JoinTalker(net, 3);
            // A guest sending a relayed line to the host, or the host's verbs to another guest, does nothing.
            host.Lobby.Receive(2, "chat:said|3|I am Player 3");
            b.Lobby.Receive(2, "chat:said|1|I am the host");
            b.Lobby.Receive(2, "chat:emoted|1|cheer");
            net.Deliver();
            Assert.AreEqual(0, host.Lines.Count + a.Lines.Count + b.Lines.Count);
            Assert.AreEqual(0, b.Reactions.Count);
            // A stranger who is not in the camp is ignored by the host.
            host.Lobby.Receive(99, "chat:say|hello");
            net.Deliver();
            Assert.AreEqual(0, a.Lines.Count);
        }

        [Test]
        public void FastLinesAreDroppedAndTheSenderIsToldToSlowDown()
        {
            var net = new Net();
            Talker host = JoinTalker(net, 1), a = JoinTalker(net, 2);
            Assert.IsTrue(a.Chat.Say("one"));
            Assert.IsFalse(a.Chat.Say("two"), "not sent, so the text stays in the box");
            net.Deliver();
            Assert.AreEqual(1, host.Lines.Count);
            Assert.AreEqual("Slow down a little.", a.Notes.Single());
            a.Lobby.SendTo(1, "chat:say|two"); // a modified game
            net.Deliver();
            Assert.AreEqual(1, host.Lines.Count);
            Assert.AreEqual(2, a.Notes.Count);
            // The second line catches up a little on its way: it still counts.
            host.Chat.Tick(CampChat.MinChatSeconds - 0.3f);
            a.Chat.Tick(CampChat.MinChatSeconds + 0.1f);
            Assert.IsTrue(a.Chat.Say("three"));
            net.Deliver();
            Assert.AreEqual(2, host.Lines.Count);
            // The host is held to it too.
            host.Chat.Say("a"); host.Chat.Say("b");
            Assert.AreEqual(1, host.Notes.Count);
        }

        [Test]
        public void ReactionsReachEveryoneAndUnknownOnesDoNot()
        {
            var net = new Net();
            Talker host = JoinTalker(net, 1), a = JoinTalker(net, 2);
            Assert.IsTrue(a.Chat.React("cheer"));
            Assert.IsFalse(a.Chat.React("not a reaction"));
            a.Lobby.SendTo(1, "chat:emote|rude"); // a modified game
            net.Deliver();
            Assert.AreEqual(new[] { (2ul, "cheer") }, host.Reactions.ToArray());
            Assert.AreEqual(new[] { (2ul, "cheer") }, a.Reactions.ToArray());
            foreach (var r in CampChat.Reactions)
            {
                Assert.IsNotEmpty(CampChat.LabelOf(r.id));
                Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>("Pachari/Reactions/" + r.id), r.id);
            }
        }

        [Test]
        public void AMutedPlayerIsHiddenOnlyForTheOneWhoMutedThemAndMutesEndWithTheCamp()
        {
            var net = new Net();
            Talker host = JoinTalker(net, 1), a = JoinTalker(net, 2), b = JoinTalker(net, 3);
            b.Chat.SetMuted(2, true);
            Assert.IsTrue(b.Chat.IsMuted(2));
            a.Chat.Say("hello");
            a.Chat.React("wave");
            net.Deliver();
            Assert.AreEqual(1, host.Lines.Count);
            Assert.AreEqual(0, b.Lines.Count);
            Assert.AreEqual(0, b.Reactions.Count);
            Assert.AreEqual(1, host.Reactions.Count);
            b.Chat.SetMuted(2, false);
            host.Chat.Tick(5); a.Chat.Tick(5); a.Chat.Say("again");
            net.Deliver();
            Assert.AreEqual(1, b.Lines.Count);
            Assert.AreEqual(1, b.Chat.History.Count);

            b.Chat.SetMuted(2, true);
            Assert.AreEqual(0, b.Chat.History.Count, "their earlier lines go too");
            net.Leave(a.Lobby);
            net.Leave(host.Lobby); // b is alone for a moment
            Assert.IsTrue(b.Chat.IsMuted(2));
            a = JoinTalker(net, 2);
            Assert.IsTrue(b.Chat.IsMuted(2), "leaving and coming back does not end it");
            a.Chat.Say("me again");
            net.Deliver();
            Assert.AreEqual(0, b.Chat.History.Count);
            net.Leave(b.Lobby);
            Assert.IsFalse(b.Chat.IsMuted(2), "it ends with the camp");
        }

        [Test]
        public void ALineHidesNothingAndCoversNothing()
        {
            Assert.IsNull(CampChat.Clean("\u200B\u200D\u2060\uFEFF\u00AD"), "only invisible characters");
            Assert.IsNull(CampChat.Clean("\u3164\u2800 \u115F"));
            Assert.IsNull(CampChat.Clean("\u0301\u0302"), "accents on nothing");
            Assert.AreEqual("abc", CampChat.Clean("a\u202Eb\u2066c"), "nothing turns the writing direction");
            Assert.AreEqual("a\u0301\u0301b\u0301", CampChat.Clean("a" + new string('\u0301', 30) + "b\u0301"));
            string emoji = char.ConvertFromUtf32(0x1F600);
            Assert.AreEqual("hi " + emoji, CampChat.Clean("hi " + emoji));
            Assert.AreEqual("ab", CampChat.Clean("a" + emoji[0] + "b" + emoji[1]), "halves of a character");
            Assert.AreEqual(new string('x', 99), CampChat.Clean(new string('x', 99) + emoji), "never cut in half");
            foreach (string text in new[] { "caf\u00E9", "\u0417\u0434\u0440\u0430\u0432\u0441\u0442\u0432\u0443\u0439", "\u3053\u3093\u306B\u3061\u306F", "\u0633\u0644\u0627\u0645", "\u0E17\u0E35\u0E48" })
                Assert.AreEqual(text, CampChat.Clean(text));
            string odd = "x\u0301\u0301\u0301 \u200B" + emoji + "\u0301 y";
            Assert.AreEqual(CampChat.Clean(odd), CampChat.Clean(CampChat.Clean(odd)), "cleaning twice changes nothing");
        }

        [Test]
        public void TheHistoryKeepsTheLastLinesOnly()
        {
            var net = new Net();
            Talker host = JoinTalker(net, 1), a = JoinTalker(net, 2);
            for (int i = 0; i < CampChat.HistoryLines + 10; i++)
            {
                host.Chat.Tick(2f);
                a.Chat.Tick(2f);
                a.Chat.Say("line " + i);
                net.Deliver();
            }
            Assert.AreEqual(CampChat.HistoryLines, host.Chat.History.Count);
            Assert.AreEqual("line " + (CampChat.HistoryLines + 9), host.Chat.History.Last().Text);
        }
    }
}
