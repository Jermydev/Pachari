using System;
using System.Collections.Generic;

namespace Pachari.Online
{
    /// <summary>
    /// Makes sure that everyone in the camp speaks the same language: each game tells the others the number of the
    /// messages it knows ("ver:2"). While someone has another number, trading, raids and dungeons together are closed, because goods could
    /// get lost between two games that understand each other only in part. (The request board has its own number, see RequestSync.)
    /// Everything else goes on.
    /// Games from before this number existed say nothing: after a while everything is closed with them too. But a line that
    /// does not work sounds just the same, so nobody is called older for being silent.
    /// </summary>
    public sealed class VersionSync : IDisposable
    {
        /// <summary>Raise this whenever a trade or raid message changes its meaning or its parts.</summary>
        public const int Current = 19; // 4: special attacks, boss moves and three more dungeons. 5: gifts ask before they are handed over. 6: two more raid bosses, boss rules and roles. 7: other supplies for the late bosses. 8: other rewards of the raids, and blows by the age of the armour. 9: strong potions cost a friend gold who cannot brew them. 10: withstood blows are struck back in raids. 11: a knight hits a little less hard and a mage a little harder. 12: raid bosses have less health and raid weapons are stronger 13: kinds of damage and six elements. 14: a second weapon or shield of most raid bosses and in the chests. 15: mauls. And the goods of the new animals, and an Inn that asks for blankets. 16: stone arrows add nothing, better ones up to 20%, and without any a bow does half the damage. 17: boots, legs and helmets can be worn up to three levels before the body of their set. 18: everybody in the camp needs the level of a raid or a dungeon, by the class they bring, and a win pays everyone the same. 19: a mage's spells take runes, and without any they do half the damage.
        public const float SilentSeconds = 12f;
        private const float RepeatSeconds = 4f;
        private const string Prefix = "ver:";

        private sealed class Member { public string Name; public int Version; public float Age, AnsweredAt = float.NegativeInfinity; }

        private readonly int version;
        private readonly Dictionary<ulong, Member> others = new();
        private ILobbyService lobby;
        private float sinceSaid, clock;
        private string problem = "";

        /// <summary>Why trading, raids and dungeons together are closed, in plain words; empty while everyone has the same version.</summary>
        public string Problem => problem;

        public VersionSync(ILobbyService lobby, int version = Current)
        {
            this.version = version;
            Bind(lobby);
        }

        public void Bind(ILobbyService service)
        {
            Unbind();
            lobby = service;
            if (lobby == null) return;
            lobby.Changed += OnLobbyChanged;
            lobby.MessageReceived += OnMessage;
            OnLobbyChanged();
        }

        public void Dispose() => Unbind();

        private void Unbind()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            lobby = null;
            others.Clear();
            Judge();
        }

        private void OnLobbyChanged()
        {
            var here = new HashSet<ulong>();
            bool someoneNew = false;
            if (lobby.State == LobbyState.InLobby)
                foreach (var member in lobby.Members)
                {
                    if (member.IsLocal) continue;
                    here.Add(member.Id);
                    if (!others.TryGetValue(member.Id, out var known)) { others[member.Id] = known = new Member(); someoneNew = true; }
                    known.Name = member.Name;
                }
            foreach (ulong id in new List<ulong>(others.Keys)) if (!here.Contains(id)) others.Remove(id);
            if (someoneNew) Say();
            Judge();
        }

        private void Say()
        {
            sinceSaid = 0f;
            lobby.SendToAll(Prefix + version);
        }

        private void OnMessage(ulong from, string text)
        {
            if (text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) || !others.TryGetValue(from, out var member)) return;
            if (!int.TryParse(text.Substring(Prefix.Length), out int said) || said <= 0) return;
            // Whoever says it may not know this game's number: they have just joined, or their game died and came back before
            // anyone saw them go. The pause keeps two games from answering each other for ever.
            if (member.Version == 0 || clock - member.AnsweredAt >= RepeatSeconds / 2)
            {
                member.AnsweredAt = clock;
                lobby.SendTo(from, Prefix + version);
            }
            member.Version = said;
            Judge();
        }

        public void Tick(float deltaSeconds)
        {
            clock += deltaSeconds;
            if (lobby == null || others.Count == 0) return;
            bool waiting = false;
            foreach (var member in others.Values)
                if (member.Version == 0) { member.Age += deltaSeconds; waiting = true; }
            if (!waiting) return;
            if ((sinceSaid += deltaSeconds) >= RepeatSeconds) Say();
            Judge();
        }

        private void Judge()
        {
            problem = "";
            const string closed = " Trading, gifts, raids and dungeons together are closed until ", same = closed + "everyone has the same one.";
            foreach (var member in others.Values)
            {
                if (member.Version == version) continue;
                if (member.Version > version) { problem = $"You have an older version of Pachari than {member.Name}." + same; break; }
                if (member.Version > 0) problem = $"{member.Name} has an older version of Pachari." + same;
                else if (member.Age >= SilentSeconds) problem = $"{member.Name}'s game does not answer. It may be an older version of Pachari, or the connection between you is bad." + closed + "it answers.";
                else if (problem.Length == 0) problem = $"Checking that {member.Name} has the same version of Pachari.";
            }
        }
    }
}
