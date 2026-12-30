using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>What a choice in a random event gives.</summary>
    public enum EventGift { Gold, Xp, Items }

    /// <summary>One answer to a random event. {0} in the texts is what the player gets.</summary>
    public sealed class EventChoice
    {
        public readonly string Text, Done, Failed;
        public readonly EventGift Gift;
        /// <summary>A risky answer gives more, but only sometimes (see <see cref="RandomEvents.RiskyPercent"/>).</summary>
        public bool IsRisky => Failed != null;

        public EventChoice(EventGift gift, string text, string done, string failed = null)
        {
            Gift = gift; Text = text; Done = done; Failed = failed;
        }
    }

    /// <summary>A small thing that can happen while training: a picture, two lines of text and two or three answers.</summary>
    public sealed class RandomEvent
    {
        public readonly string Id, Title, Story;
        /// <summary>The skills it can happen in.</summary>
        public readonly string[] Skills;
        public readonly EventChoice[] Choices;

        public RandomEvent(string id, string title, string story, string[] skills, params EventChoice[] choices)
        {
            Id = id; Title = title; Story = story; Skills = skills; Choices = choices;
        }
    }

    /// <summary>Every random event. How much a choice gives is worked out in <see cref="RandomEvents"/>, the same way for all of them.</summary>
    public static class RandomEventCatalog
    {
        private static readonly string[] Gathering = { "woodcutting", "mining", "fishing", "herbalism", "hunting" };
        private static readonly string[] Crafting = { "smithing", "cooking", "woodworking", "alchemy", "leatherworking", "weaving", "runecarving" };
        private static readonly string[] Any = Join(Gathering, Crafting);

        private static EventChoice Gold(string text, string done, string failed = null) => new(EventGift.Gold, text, done, failed);
        private static EventChoice Xp(string text, string done, string failed = null) => new(EventGift.Xp, text, done, failed);
        private static EventChoice Items(string text, string done, string failed = null) => new(EventGift.Items, text, done, failed);

        public static readonly RandomEvent[] All =
        {
            new("lost_traveller", "A lost traveler", "A traveler with a very big hat asks you the way to town.", Any,
                Gold("Show them the way", "They thank you and give you {0}."),
                Xp("Talk about your work", "Explaining it teaches you something too: {0}."),
                Items("Ask what is in the bag", "It is full of things you can use: {0}.", "It is full of old socks. Nothing for you.")),
            new("shiny_crow", "A crow with something shiny", "A crow lands next to you with something bright in its beak.", Any,
                Gold("Swap it for some bread", "The crow takes the deal. You get {0}."),
                Gold("Follow the crow", "You find its nest, and in it {0}.", "It flies off over the trees and is gone.")),
            new("old_master", "An old master", "Somebody who's done this work all their life has stopped to watch you.", Any,
                Xp("Ask for advice", "A small trick that helps: {0}."),
                Xp("Show what you can do", "The master is impressed and tells you a secret: {0}.", "You drop your tools. The master laughs and walks on.")),
            new("lost_chest", "A lost chest", "A small chest lies half buried in the ground. Its lock is rusty.", Gathering,
                Gold("Take it to its owner", "The owner is glad and gives you {0}."),
                Gold("Force the lock", "It opens with a crack. Inside is {0}.", "It is empty. Somebody was here before you.")),
            new("after_the_rain", "After the rain", "The rain has washed the ground clean. Something sticks out of the mud.", Gathering,
                Items("Pull it out", "You find {0}."),
                Gold("Dig deeper", "Below it is a purse with {0}.", "There is only more mud.")),
            new("bees", "A swarm of bees", "Bees have moved in right where you work, and they look busy.", new[] { "woodcutting", "herbalism" },
                Xp("Wait until they calm down", "You watch how they work and learn something: {0}."),
                Items("Work around them", "Nobody has worked behind the hive yet. You get {0}."),
                Gold("Reach for the honey", "You sell the honey for {0}.", "They don't like that at all. You run.")),
            new("fallen_tree", "A fallen tree", "A big tree has fallen over all by itself. There is a hole in its trunk.", new[] { "woodcutting" },
                Items("Clear it up", "Easy work for once: {0}."),
                Gold("Look into the hole", "A squirrel kept coins in it: {0}.", "There are only old leaves.")),
            new("hollow_wall", "A hollow sound", "Your last hit sounded hollow. There must be a space behind the wall.", new[] { "mining" },
                Xp("Study the layers", "Now you have a better idea where to look: {0}."),
                Items("Open it slowly", "Behind it you find {0}."),
                Items("Hit it as hard as you can", "The whole wall comes down: {0}.", "It falls in, and all you get is dust.")),
            new("strange_fish", "A strange fish", "A fish with golden eyes looks up at you from the water.", new[] { "fishing" },
                Xp("Watch how it swims", "You learn something about fish: {0}."),
                Gold("Throw it some bread", "It spits out a ring. You sell it for {0}."),
                Items("Follow it", "It leads you to a good spot: {0}.", "It dives and doesn't come back.")),
            new("unknown_plant", "A plant you don't know", "It wasn't here yesterday, and it isn't in any of your books.", new[] { "herbalism", "alchemy" },
                Xp("Draw it in your notebook", "The drawing teaches you something: {0}."),
                Items("Look around it", "Next to it you find {0}."),
                Xp("Smell it", "Your head is clearer than ever: {0}.", "You can't stop sneezing for a while.")),
            new("fresh_tracks", "Fresh tracks", "Something big walked past here just a moment ago.", new[] { "hunting" },
                Xp("Follow them slowly", "You read every step: {0}."),
                Items("Run after them", "You are faster this time: {0}.", "You trip over a root, and the tracks are gone.")),
            new("broken_cart", "A broken cart", "A cart with three wheels stands on the road. Its driver looks at you.", new[] { "smithing", "woodworking", "leatherworking", "weaving", "runecarving" },
                Xp("Help with the repair", "You learn how carts are made: {0}."),
                Gold("Sell the driver a spare part", "The driver pays you {0}."),
                Gold("Promise to make it like new", "It drives better than before. You get {0}.", "Now it has two wheels. No pay for that.")),
            new("hungry_guests", "Hungry guests", "Three people followed the smell and are now sitting at your table.", new[] { "cooking" },
                Xp("Cook together", "They know a good trick: {0}."),
                Gold("Sell them a plate", "They pay you {0}."),
                Gold("Try a brand new dish on them", "They want more and leave {0}.", "They go very quiet, and then they go home.")),
            new("humming_bottle", "A humming bottle", "One of your bottles has started to hum a song.", new[] { "alchemy" },
                Xp("Write down what it does", "Your notes are worth something: {0}."),
                Gold("Sell it as it is", "Somebody likes the song and pays {0}."),
                Xp("Shake it", "It sings louder, and you understand why: {0}.", "It stops. You'll never know why.")),
            new("leftover_stock", "Leftover stock", "A trader is packing up and can't carry everything home.", Crafting,
                Items("Help with the boxes", "You get to keep {0}."),
                Items("Offer to take it all", "The trader is tired and says yes: {0}.", "The trader finds room for it after all.")),
        };

        public static RandomEvent Find(string id)
        {
            foreach (var e in All) if (e.Id == id) return e;
            return null;
        }

        private static string[] Join(string[] a, string[] b)
        {
            var all = new List<string>(a);
            all.AddRange(b);
            return all.ToArray();
        }

        /// <summary>The events that can happen in this skill, without the one that happened last.</summary>
        public static List<RandomEvent> For(string skillId, string notThisOne = null)
        {
            var list = new List<RandomEvent>();
            foreach (var e in All) if (e.Id != notThisOne && Array.IndexOf(e.Skills, skillId) >= 0) list.Add(e);
            return list;
        }
    }
}
