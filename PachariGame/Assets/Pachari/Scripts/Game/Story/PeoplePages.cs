using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// What the journal tells about the people of the story: one paragraph a row, in the order they are read. A person has as many rows as
    /// wanted; a row opens when its act is finished (0: from the start), and until then nothing says that it is missing.
    /// The portrait is the name of a picture in Faces, or "none".
    /// </summary>
    public static class PeoplePages
    {
        public const string NoPortrait = "none";

        public static IReadOnlyList<(string id, string name, string portrait, int afterAct, string text)> All { get; } = new[]
        {
            ("wren", "Wren", "wren", 0, "Wren sat in the dark by the ring of stones when you lit the fire. She has quick hands and a scar on her cheek."),
            ("wren", "Wren", "wren", 1, "She walks ahead of the others and is always back before the soup is ready."),
            ("bram", "Bram Oakes", NoPortrait, 1, "Bram Oakes is a carpenter. He talks to the wood first, and then he cuts it."),
        };
    }
}
