using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// Every word of the main story in one place: how the acts begin and end, and the title and text of each quest by its id. What a
    /// quest asks for and pays stands in StoryPartOne to Three, so these texts can be changed without touching the game.
    /// </summary>
    internal static class StoryTexts
    {
        public static readonly Dictionary<int, (string title, string opening, string ending)> Acts = new()
        {
            [1] = ("The Greenwood Promise",
                "Seventy years ago a star stood over this valley, and nobody here was afraid of the dark. Then the sky went black, and the people packed their carts. Tonight three strangers have come down three different roads, to the place where a splinter of the star fell. They sit in the rain around a ring of stones and have nothing in common but the cold: Wren, thin and quick, who watches the road; Bramble, as wide as a door, whom the others try not to look at; and Ashe, who sits up straight even now and keeps her wet cloak over one shoulder.\n\n"
                + "An old man holds up a lamp for them. “Nothing burns in this place,” he says kindly. “I have tried.”\n\n"
                + "You kneel down in the wet grass all the same and strike a light for the three of them. It catches at once. The old man takes a step back. Bramble gets up without a word and sits down where the wind comes from, and after that the fire burns better.\n\n"
                + "“Who are you people?” asks Wren.\n\n"
                + "“Nobody,” says Ashe.\n\n"
                + "“Good,” says Wren. “Me too.”",
                "Ghelbak sits down in the grass and laughs until he coughs. Under the loud voice he is thin, and so is everybody behind him. His people have asked for a toll for seventy years. In all that time only nine carts ever offered them supper.\n\n"
                + "“The road is yours,” he says. Then he sniffs the air. “Who made that soup?”\n\n"
                + "“My grandmother, in a way,” says Tobin, and fills a bowl for him. “She left this valley with those carts, and with a goose. Soup for six, she always said, and one bowl more.”\n\n"
                + "Ansel looks along the open road. “Five seals,” he says. “Whoever opens them brings the star home. That is how the story goes.”\n\n"
                + "“Then that is what we do,” says Ashe.\n\n"
                + "“We?” asks Wren. But she stays at the fire."),
            [2] = ("The Man with the Lantern",
                "East of the forest the road goes down into an old mine, and the mine is full of water. Bandits sit along the way. Sergeant Hale knows the tin badge that they wear on the inside of their coats, because her father had one. It is the badge of the king’s road guard. He stood beside a toll gate where nobody came through any more, year after year, and polished it every evening.\n\n"
                + "“Why did he not just go home?” asks Wren.\n\n"
                + "“Nobody told him to,” says Hale, and pulls her boot tight. “A good guard does not ask.” Ashe looks at her for a moment, and then at the floor.\n\n"
                + "“There is a man with a lantern down there,” says Wren. “He sends everybody back. He waved at me. Kindly.”",
                "The Warden looks past you, at Ansel, and lifts his lantern as one greets a master. Then it goes out. In his pocket is a small book with a line for everybody he ever brought through. The last two lines are empty.\n\n"
                + "“Every lamplighter learned from him,” says Ansel, and takes off his hat. “Me too.”\n\n"
                + "For a moment there is only the sound of dripping. Far below, something begins to pour. The Warden was not keeping people out. He was keeping the sea in.\n\n"
                + "Bramble puts his ear to the wall. “That is not a river,” he says."),
            [3] = ("Ash and Water",
                "The river has come up over the lower field. Wells taste of salt, and at night bells ring where there is no tower. Ysolde Fenn, the healer, goes from house to house and counts. She has done this before, in a village in the marsh, in a winter of fever. There were twelve beds and eleven bottles. The twelfth bed was her teacher’s, and he told her to go on counting.\n\n"
                + "“How many today?” asks Marla.\n\n"
                + "“Nineteen,” says Ysolde. “They must boil the water, and the sea puts out every stove.”\n\n"
                + "“Water does not kill every fire,” says Marla.\n\n"
                + "Bramble carries water up from the last clean well, four buckets at a time. On the way down people step aside for him. On the way back they hold the doors open.",
                "Karn’s hammer slips out of his hand. On the wall behind him hangs a fine blade with a ribbon around it. He made it for a friend, long ago, and never gave it to him.\n\n"
                + "“Did he send you?” asks Karn.\n\n"
                + "“Who?” asks Ashe.\n\n"
                + "Karn looks at his hands as if they had just come home. “Never mind,” he says. “It is over, and I am glad. I could not put it down, you know.”\n\n"
                + "“The first of five,” says Ansel. He asks for a little of the ember, for the lamps, against the dark evenings. That night the bells ring under the river again, and this time it sounds as if they were calling somebody."),
            [4] = ("The Drowned Bells",
                "Things with crowns of shell walk up the river at night. They call people by name, and some people go. Out in the bay, under the water, there is a court with its lights still on. Bram Oakes is building five boats. Bramble grew up on this bay. His father mended nets here, until a hard winter took the father, and a man with a purse took the son along to the fighting pits.\n\n"
                + "“Who taught you that knot?” asks Wren.\n\n"
                + "“My father,” says Bramble, and pulls it tight. “It holds.”\n\n"
                + "“And if it does not?”\n\n"
                + "Bramble thinks about it. “Then I do,” he says.",
                "A name is cast into the great bell: MARIS. When you say it, she puts down her arms and looks as if somebody had opened a window. Then the sea lets go, and the storm comes. It calls Bramble with Wren’s voice, though she sits beside him. For one moment the line runs through his hands, and Wren goes under. Ashe throws off her armor, crest and all, and jumps. Bramble has the line again. His father’s knot holds, and so does he, all night long.\n\n"
                + "In the morning there are five boats on the beach and three people in one blanket. The light is gone from the bell, and none of you took it.\n\n"
                + "“Your soup is getting cold,” says Bramble, very quietly.\n\n"
                + "Nobody else says a word, until Ansel comes over the sand with dry blankets. “All three,” he says, and his knees shake, but he does not sit down. “Good. Good.” His lamp is very bright this morning."),
            [5] = ("The Clock That Ran Backwards",
                "The water is gone. But the sun goes down a little earlier each day, and black riders have been seen on the north road. Tobin fills one bowl more every evening, for whoever comes in from the dark. Only to you, over the dishes, he says the rest: his brother Perrin walked down this road ten years ago, after a quarrel about salt, and Tobin let him go without supper.\n\n"
                + "“I never asked you to jump,” says Wren to Ashe.\n\n"
                + "“No,” says Ashe.\n\n"
                + "“I would have got out by myself.”\n\n"
                + "“Of course,” says Ashe, and holds out the bread.\n\n"
                + "Wren looks at it for a while. Then she takes it, and sits one place closer.",
                "The spring breaks, and every clock in the valley stops at the same minute. Old Tock looks relieved. A king once asked him for a clock that shows when a star will set. Stars like that one never set, said Tock, and built it all the same. Then one evening the hand moved, and he locked the door and has been afraid of it ever since.\n\n"
                + "“It never showed the time,” he says. “It counted down the star.”\n\n"
                + "“How much is left?” asks Ashe.\n\n"
                + "“That much,” says Tock, and holds up two fingers with a gap between them. It is not a big gap.\n\n"
                + "Somebody comes down the cellar stairs, slowly, one hand on the wall. She was nine years old when he locked that door. “Supper, Father,” says the old woman."),
            [6] = ("The White Stag",
                "Leaves fall in Spiritwood, green ones. Veyra’s soldiers stand in a ring around the wood. Bram Oakes puts his hand on a tree, tells it something and is embarrassed that you heard. His grandfather talked to trees, too. He went up the mountain with his tools, to build something for the king, and every spring he wrote home that it was nearly finished. One spring there was no letter.\n\n"
                + "“What did he build?” asks Wren.\n\n"
                + "“He never said,” says Bram. “Good work is good work. You do not ask where it goes.”\n\n"
                + "“We should have asked,” says Ashe. She is not talking to him. She is looking at the soldiers.",
                "The stag kneels, and the light runs out of it like milk. Far off somebody whistles a hunter’s song. A hundred soldiers in black take off their helmets. You had thought they were hunting it. They were guarding it.\n\n"
                + "One of them is hardly older than Wren. He salutes Ashe before he can stop himself. “We held on as long as we could, Commander,” he says.\n\n"
                + "“Against whom?” asks Ashe.\n\n"
                + "“They never told us,” says the soldier. “Do they ever?”\n\n"
                + "That evening the goblins plant acorns along the edge of the wood, one for each of them. “Takes a hundred years,” says Ghelbak, very pleased. “Good. We stay.” In the morning there is snow on the acorns, and it is June."),
            [7] = ("Winter in June",
                "It snows on the wheat. Ghelbak’s goblins have never seen snow and put it in the soup. North of here a dead king lies across the only pass to Veyra’s land. Marla forges day and night and lets nobody pay. Years ago her husband Joss went out to guard a road, in a helmet of copper, because the iron had been sold to richer people. She keeps seven hammers, and that helmet.\n\n"
                + "“Thin at the ear,” she says, and takes the helmet out of Ashe’s hands.\n\n"
                + "“We have worn it for ten years,” says Ashe.\n\n"
                + "“Thin,” says Marla. In the morning it is not thin any more.",
                "Hroth lies down again, slowly, like a man after a long day. When he was a boy he had a little brother who was afraid of the dark, and he held his hand on the stairs. When both of them were kings he said no to him, once. It was the right answer, and it cost him every summer he had.\n\n"
                + "He smells the soup on your coat and almost smiles. “I know the house that comes from,” he says. “Six sat at that table.” Then he sleeps, and there is only the wind.\n\n"
                + "Ashe stands on the pass and looks at the tracks in the snow. “One winter a family knocked at our gate,” she says. “Nobody passes, that was the order. In the morning there were footprints, going away.”\n\n"
                + "“Where to?” asks Wren.\n\n"
                + "“We never asked,” says Ashe. And after a while: “I never asked.”"),
            [8] = ("The Black Sun",
                "There is no more daylight. It is always the hour before a storm. Everyone who can walk marches north: farmers, old soldiers, forty goblins with one drum. Ashe walks in front, between Wren and Bramble, and needs no map. She was eighteen when she first came up this road. On that day the queen opened the last of the old king’s dungeons and threw the keys into the moat, and Ashe swore to follow her anywhere. That was before the walls grew.\n\n"
                + "“The kitchen door is on the left,” says Wren. “It sticks.”\n\n"
                + "“The gate is faster,” says Ashe, and takes a key out of her boot.\n\n"
                + "Wren stares at it. “You kept the key?”\n\n"
                + "“We forgot to give it back,” says Ashe.\n\n"
                + "“No,” says Bramble.",
                "Veyra kneels, and Wren stands over her with a dagger. “Stop,” says Wren, to everybody and to herself.\n\n"
                + "Veyra sees her own star on Wren’s cheek. “It was not you,” she says. “I knew it a day later, and I was too proud to send for you. I was found on the road myself, in the snow. I of all people told you where you belong.” She looks past her, at the old lamplighter. “He took it. Every one you beat was a lock, to keep the last light from him. Father. Please.”\n\n"
                + "Ansel Wick, who was King Anselm, takes the light out of her hands. Only now do Wren and Ashe recognize his lamp. One winter night it was taken from the queen’s room, and Wren was called a thief. The same night Ashe opened her gate for a freezing old man, and for that she was sent away.\n\n"
                + "“You taught me to read,” says Wren.\n\n"
                + "“You were the best of them,” says Ansel to Wren, Bramble and Ashe, and it sounds true. “One light stays on. Look after it.”\n\n"
                + "Then he is gone, and every lamp in the camp is dark."),
            [9] = ("The King’s Tower",
                "Wren, Bramble and Ashe sit at the fire, for the first time in the same row. The old man who told you all your stories was the king in them. The seals would never open for his own hand, so he lit your lamps, sat up with your sick, and waited until you had opened them for him.\n\n"
                + "“He never sat in his chair,” says Bramble.\n\n"
                + "“He asked me every night if I was warm enough,” says Wren. “I said yes. I want to take it back.”\n\n"
                + "“There is one seal left, and he needs it,” says Ashe. “We have to know what for.”\n\n"
                + "“And then?” asks Tobin.\n\n"
                + "“Then we are there first,” says Ashe. And then somebody knocks at the gate, very politely.",
                "Behind the door stands a round table for six. Here the king ate every evening with a smith, a lady of the sea, a hunter, his old nurse, and a girl he had found in the snow. They were friends first, and keepers later. On the last evening they asked him for something, and he said: one more winter. Five plates are clean. On the sixth the soup has been dry for seventy years.\n\n"
                + "The plan of a gate hangs on the wall, as big as a hill, and beside it the camp’s book, in Ansel’s fine hand. It is everything you ever gave away.\n\n"
                + "Bram Oakes finds his own beams on the plan, with his own pencil marks. He takes the pencil from behind his ear and lays it on the table. “My grandfather wrote that it was nearly finished,” he says. “I finished it for him.”"),
            [10] = ("The Golden Morning",
                "You built his gate. Bram Oakes has not touched a tool since the tower. Up on the summit the king waits for the last light, and starlight burns whoever holds it. But once there was a queen who had herself covered in gold, to be the sun. Her gold is what you need.\n\n"
                + "“Then we build something better,” says Marla.\n\n"
                + "“Gold carries light and does not hold it,” says Pell, and his ears go red. For thirty years he read about the desert by the ends of the queen’s candles. “It is in all the books.”\n\n"
                + "“Have you ever been anywhere?” asks Wren.\n\n"
                + "“To the gate,” says Pell. “On the inside.”\n\n"
                + "Wren throws him a pair of boots. They are the right size.",
                "Wren sits down beside Neferis, because somebody has to. “The morning did not come,” she says. “I am sorry.”\n\n"
                + "The queen thinks about it. “A sun that does not set burns the field,” she says. “I was going to be careful. Was he?”\n\n"
                + "And then you all understand the old story. In a hungry winter, when children froze in their beds, a king of nineteen climbed the hill with his lamp and sang to a star. It stayed. Nobody froze for sixty years. But the star did not stay because it loved the valley. It wanted to go on, like every other star, and he held it. It was slowly going out, and he told nobody.\n\n"
                + "“Then we do not bring it home,” says Ashe. “We let it go.”\n\n"
                + "“He will not like that,” says Bramble.\n\n"
                + "“No,” says Wren. “But he asked if I was warm.”"),
            [11] = ("The Last Seal",
                "The last seal lies on the summit, and something with many heads sleeps around it. If you stay away, he will wake it. If you go, you may break the lock yourself. Idda has told you why she never trusted his song. As a girl she carried wool through the old court, and behind one door the king’s nurse sang it to the end. She told nobody. A wool girl does not talk about what she hears.\n\n"
                + "“I am eighty-two now,” says Idda. “I have finished with that.”\n\n"
                + "Everybody waits for an order. “No,” says Ashe. “We have had enough orders, all of us. This time we ask. Who goes?” All hands go up, even Ghelbak’s both.",
                "Goblins, farmers and old soldiers go up like one army, and Ashe commands them. Bramble holds the great rope, alone, with half a mountain on it. Idda pulls her knot. Bram Oakes knocks out the one peg that he was proudest of, and the king’s gate opens. Ashe stands in it with her shield and holds it until everyone is through. Wren should have been on the other side long ago. She stands in the gate and counts.\n\n"
                + "“Thirty-nine goblins, forty,” she says. “Pell. Bramble. Me.” She takes hold of a sleeve. “And Ashe.” She has never said it aloud before.\n\n"
                + "Once Ashe was sent away for an open gate. This time it is right. Behind them the gate falls into the snow. But the last head has fallen too, and the seal cracks like ice in spring. The king was only one step faster.\n\n"
                + "“Thank you,” says Ansel, and he means it. Then the light goes up to the throne.\n\n"
                + "Idda kneels down at the rock, where the nurse scratched her last verse, and reads it with her fingers. “So that is how it ends,” she says."),
            [12] = ("The Hollow Throne",
                "It is bright on the summit now, day and night, and very quiet. In the camp nobody can sleep. They sit at the fire and say what they will do when the sky is free, and try to sound sure. Marla wants to make plows out of the king’s gate. Hale has a list of all the guards whom nobody ever sent home. Ysolde wants to sleep. Bramble’s boat is finished. It has two names on it, and neither is his.\n\n"
                + "“No room for a third,” he says, when somebody asks.\n\n"
                + "“There are three oars,” says Wren.\n\n"
                + "“One more supper,” says Tobin. “Then we go up and get him.” Nobody asks what he means by get.",
                "The crowns fall, and there is an old man in a coat that is too big. Ashe puts down the chair that Bram made for him.\n\n"
                + "“I let you in once,” she says. “I would do it again.”\n\n"
                + "He sits, for the first time in seventy years. “How did you light the fire?” he asks. “I tried every night.”\n\n"
                + "“It was for us,” says Bramble.\n\n"
                + "Ansel thinks about that for a long time. He only ever wanted to keep it. Then they sing him the end of his song: “Go now, for the lamp burns low, go now, for the night is done.” He lets go, and the star rises, and moves, like all the others.\n\n"
                + "“Tell them the sky is free again,” says Ansel.\n\n"
                + "In the morning the chair is empty, and his lamp is filled. That evening Tobin puts one bowl more on the table. Bramble sits down where the wind comes from. Wren counts everybody at the fire, and nobody is left out. Then she puts out the lamp and says good night. Nobody ever knew how many stars there are."),
        };

        public static readonly Dictionary<string, (string title, string text)> Quests = new()
        {
            // Act 1
            ["quest.woodcutting.first-chips"] = ("A Trail Through the Timber",
                "Under the stones of the fire lie burnt matches, very old and very many. Ashe sweeps them away. She was a knight commander until she was sent into exile. “First a wall,” she says. Bram Oakes, the carpenter, asks the trees if they mind. Cut wood 20 times, so the camp gets walls."),
            ["quest.mining.first-vein"] = ("The First Vein",
                "Wren is twenty. She was a street thief once, and now she is the camp’s scout. A small star is burnt into her cheek. “Ask me about it, and I count your teeth,” she says and climbs into a hole. “It goes on!” she calls up. Marla Flint, the smith, counts her hammers and only says: “Ore.” Dig 25 times for them."),
            ["quest.act1.first-fight"] = ("Something in the Grass",
                "Something giggles in the high grass and throws a pine cone at Wren. She throws it back. “Goblins,” says Sergeant Hale. “Small ones. A good day to learn.” Take your weapon and beat 5 Goblin Scouts."),
            ["quest.fishing.cast-and-catch"] = ("Food for the Road",
                "Bramble sits by the creek, huge and full of scars. Strangers go silent and step aside. He used to fight in the pits. Now he fishes, because it hurts nobody. “Sit,” he says quietly, and makes room. When he thinks you are not listening, he says sorry to a fish. Make 25 catches, so that Tobin has something for the pot."),
            ["quest.herbalism.first-bundle"] = ("The Healer's Satchel",
                "Ysolde Fenn, the healer, counts her jars twice and gets the same bad number. Gather 20 times for her. Keep the plants whole and the roots clean."),
            ["quest.farming.first-harvest"] = ("A Plot Worth Keeping",
                "“A camp eats what it finds. A town eats what it grows,” says Tobin. Plant wheat and bring him 3. The field works while you do something else."),
            ["quest.cooking.first-supper"] = ("Supper for the Scouts",
                "Tobin the cook gives you his second best spoon, which is an honor. Cook 18 meals. Afterwards Ansel, the lamplighter, tells how a star once loved this valley so much that it stood still, until a greedy king wanted it for himself. Five keepers broke its light into five seals, and the sky went dark."),
            ["quest.act1.scout-hoods"] = ("Hoods for the Scouts",
                "Wren runs ahead of everybody, even when it rains. “It drips down my neck,” she says. At night she counts aloud who is at the fire. On the street nobody ever counted her. Then she sees the scratched crest on Ashe’s armor and moves to the other side of the fire. Sew leather hoods for the scouts, and bring cotton to line them and feathers for the pillows."),
            ["quest.smithing.first-shift"] = ("Copper for the Gate",
                "Marla wants to hang a gate, and a gate wants hinges. “Copper will do. For now.” Bring her bars, and two helmets for the people who stand beside it."),
            ["quest.act1.bows-for-the-wall"] = ("Bows for the Wall",
                "Idda, the weaver, can hardly see, but she heard steps outside the fence. Bram Oakes bends your first bow, says nothing and hands you a better knife. The night watch needs spears and bows, and linen for the grips."),
            ["quest.act1.medics-shelf"] = ("The Medic's Shelf",
                "Ysolde expects bruises. “People who build fences get hit by people who hate fences.” Fill her shelf with potions, and put fish fillets beside them."),
            ["quest.combat.goblins-at-the-gate"] = ("Goblins at the Gate",
                "Sergeant Hale taught half the valley to hold a shield. “Now you,” she says. Then Ashe walks past, and Hale jumps to her feet. “I served under her once,” she says. “My knees remember it.” Drive off 20 of the things that sniff around the camp. Keep a potion where you can reach it."),
            ["quest.act1.three-ways"] = ("Three Ways to Fight",
                "Hale has seen good swords fail against thick hides. Show her that you can win with a blade, a bow and a spell, and that you know how to take a blow."),
            ["quest.act1.last-stand"] = ("The Toll on the Road",
                "Hobgoblins have closed the only road east, and their chief wants a toll nobody can pay. “Take him some soup,” says Tobin. Fight through Ghelbak’s Camp and beat Ghelbak. He roars: “Nobody passes Ghelbak for free!”"),
            // Act 2
            ["quest.act2.deep-veins"] = ("Below the Old Road",
                "“Old shafts,” says Marla, and it sounds almost like joy. “Crooked shafts,” says Bram Oakes, and straightens the props while he complains. Dig 40 times along the road and find out which walls still hold."),
            ["quest.act2.fertile-ground"] = ("The Frontier's First Field",
                "Tobin wants a second kitchen at the outpost. “Soldiers forgive anything but a bad stew.” Bring him 10 carrots from your plots."),
            ["quest.act2.clear-the-highway"] = ("Clear the High Road",
                "Bandits stop the wagons. They were guards of the king once, says Hale, and nobody ever told them that it is over. Beat 20 Bandit Scouts on the Bandit Trail."),
            ["quest.act2.palisade"] = ("Stakes and Rope",
                "Something walks around the outpost at night and tests the fence. “Nobody passes,” says Ashe to the guards, and then she looks as if the words taste bad. Bram Oakes needs birch, and Idda needs flax to twist into rope. “Tie it tight,” says Idda. “It is heavier than a wolf.”"),
            ["quest.act2.winter-coats"] = ("Coats Before the Frost",
                "The first frost came early, and the outpost has summer clothes. Wren has only her green scarf, one end longer than the other. For once she did not steal it. At the fire she counts everybody but Ashe. Ashe hears it and says nothing. Sew hoods for both watches. Marla lends you her tools, so make the two awls yourself."),
            ["quest.act2.marsh-wings"] = ("Wings over the Marsh",
                "The road crosses the marsh, and the marsh has teeth. Hale lost two mules there. Bramble sat with the third one for an hour, until it stopped shaking. “It was tired,” he says. Beat 20 Bloodwings, so the wagons can pass before dark."),
            ["quest.act2.potions-for-the-watch"] = ("Bottles Before Battle",
                "“Twelve would be polite,” says Ysolde. “Twenty would let me sleep.” Brew small health potions for the watch. The chamomile is for her."),
            ["quest.act2.hot-meal"] = ("A Hot Meal at the Outpost",
                "Tobin came all the way out here to cook, and Ansel came for the lamps. He hums while he fills them: “Stay a while, the lamp is warm, stay a while, the night is long.” Idda puts down her needle. “That was not the end of it,” she says. Ashe moves over. She never has her back to the lamps."),
            ["quest.act2.dam-wolves"] = ("Wolves on the Dam",
                "The only dry way to the mine is an old dam, and Marsh Wolves sleep on it. Bramble’s basket was full this morning. Now it is empty, and the wolves smell of trout. “Lost it,” he says. It did not help. Beat 15 of them."),
            ["quest.act2.stormglass-finale"] = ("The Man with the Lantern",
                "He stands in black water to his knees, and his lantern never shakes. “Go home,” he says. “I will keep the light on until everyone is through.” The outpost needs the road. Defeat The Lantern Warden in the Sunken Mine."),
            // Act 3
            ["quest.act2.watch-bows"] = ("Eyes on the River",
                "“The river is coming up,” says Bramble. He says it so quietly that nobody listens, until Ashe wakes with wet feet. Somebody has put her boots on a dry stone. Nobody asks who. Bring rods to test the depth, bows and arrows for what comes out of it, and hides against the wet."),
            ["quest.act2.road-kits"] = ("Kits for the Road",
                "Families from the lower farms stand at the gate with wet shoes. Ansel writes every name into the camp’s book. Bram Oakes has made him a chair for his bad back. Ansel thanks him very much and stays on his feet. He gives the warmest blanket to Ashe. She holds it out to Wren, and Wren puts it on a mule. Bring tools, potions and warm things."),
            ["quest.act2.ridge-watch"] = ("Bow and Spell on the Ridge",
                "What lives on the ridge has learned to stay out of reach of a sword. “Then do not bring one,” says Hale. Go up with a bow, then with a spell. Enemies below level 8 do not count."),
            ["quest.act2.forge-armor"] = ("A Suit of Iron",
                "Marla hits the first iron bar of the year and nods. Copper is for hinges. Iron is for people you want back. Bring iron, and boots of it for the ones who stand in the water."),
            ["quest.act2.before-the-mine"] = ("Salt in the Wells",
                "You cannot cook with salt water. Tobin tries anyway and makes a face for the children. Bring pies and cabbage, and hemp for the long ropes to the last clean well."),
            ["quest.act2.reed-lurkers"] = ("Lurkers in the Reeds",
                "Wren draws a map of the wet mine and marks every place where something moved. The Bog Lurkers used to live down by the sea. She thinks they are running from something. Beat 25 of them all the same."),
            ["quest.act3.ash-cloaks"] = ("Cloaks Against the Ash",
                "There is one fire that water cannot kill. “Karn has it,” says Ansel. Hale looks up. Nobody had ever told her that name. Behind the gate the air burns, so bring hoods, hides and staves to test the ground."),
            ["quest.act2.cave-stingers"] = ("Stones in the Dark",
                "The way to the crater goes through the Ancient Caves. Wren sits down on a big crystal to draw her map, and the crystal gets up. Beat 20 Crystal Golems."),
            ["quest.act3.kiln_king"] = ("Karn, King of Cinders",
                "He was a smith, and no king, and his hands have burned for longer than anyone remembers. “Take it,” he says, “if you can hold it. I made tongs once.” Defeat Karn in the Ashen Sanctum."),
            // Act 4
            ["quest.act2.steel-and-silk"] = ("Planks and Nails",
                "“We go to them, before they come to us,” says Ashe. Hale is on her feet before the sentence is over. Bram Oakes has never built a boat. He draws one on the table in one night, and it is right. Bring planks, iron for the nails, hemp for the seams, and rods for Bramble."),
            ["quest.act3.crater-camp"] = ("The Names on the List",
                "Eleven people walked into the river this week. Ansel writes them all into the camp’s book, and Wren reads the names aloud, because he has taught her to read. Ysolde sits at the bank with a rope and waits for the twelfth. Bring her potions, thyme against the smell, and supper."),
            ["quest.act3.crater-wings"] = ("Drakes over the Ash",
                "Karn’s fire is out, and what lived in its warmth is hungry. The Ash Drakes come down as far as the farms. Beat 30 of them."),
            ["quest.act3.silk-road"] = ("A Line to Hold",
                "Idda spins silk for the safety lines. “Whoever goes down there must feel that somebody holds the other end.” Bramble will hold Wren’s. At night, when he thinks he is alone, he practices the knot until his fingers are sore. Bring steel for the anchor, too."),
            ["quest.act3.living-ash"] = ("What Karn Left Behind",
                "In the crater the ash itself has got up and walks. “It is looking for its smith,” says Marla. Beat 35 Ash Elementals before they find the road."),
            ["quest.act3.tidal-boat"] = ("A Boat for the Tidal Court",
                "Wren will steer the fifth boat, because she asked first and loudest. “You wore the queen’s crest,” she says to Ashe, and touches the star on her cheek. “She did this herself, with her own hand.” “I wore it,” says Ashe. “I am sorry.” “So were they all,” says Wren. Bramble points at the boat. “Three oars,” he says. Bring yew for the masts and boots that do not slip."),
            ["quest.act3.deep-provisions"] = ("Provisions for Deep Water",
                "Nobody dives hungry. Tobin works all night and packs a pie with each name on it. “Ansel went down to the water alone,” Wren tells you. “I think he was crying. He says it was the wind.”"),
            ["quest.act3.harpy-cliff"] = ("The Cliff Above the Bay",
                "The boats have to be carried over the cliff, and the Pyre Harpies nest there. “We go first,” says Ashe, and puts on her helmet. When she says we, she means herself. Beat 35 of them, before she does it alone."),
            ["quest.act3.drowned_crown"] = ("The Drowned Crown",
                "She swore to guard a light, and the sea came to look at it and never left. “Is it evening?” she asks. “I am always late. Have you come to ring the bells?” Defeat The Drowned Crown in the Tidal Court."),
            // Act 5
            ["quest.act3.water-through-fire"] = ("Six Empty Chairs",
                "Six families of the bay lost somebody to the sea. Marla makes a steel plate with each name on it and will not take money. She makes new armor for Ashe, too. But a fisherman has the old shoulder piece in his net, scratched crest and all, and Ashe keeps it. Bring what the living need: warm hoods, a hot supper, and steel for the names."),
            ["quest.act3.reef-watch"] = ("Low Tide",
                "Bramble goes out to the reef every morning and looks at the water. Today Wren sits down beside him. “I let go of the line,” he says at last. “One moment.” “I know,” says Wren. “And then you did not.” Go with them and beat 30 Bell Tower Crabs."),
            ["quest.act5.long-weave"] = ("A Hundred Ells of Silk",
                "The camp’s book says that the north needs silk against the cold, a great deal of it. Idda weaves until her fingers shake. In one corner she ties a strange little knot. “Old eyes,” she says, when you ask. She is not looking at the cloth."),
            ["quest.act5.cold-ford"] = ("Cold and Wet at the Ford",
                "Two hundred people wait at the ford with wet blankets. Ysolde moves from one to the next. “You will live. You will live. You, sit down.” Brew her the large potions, and bring rosemary for the tea."),
            ["quest.act5.black-riders"] = ("The Bridges Are Burning",
                "Veyra’s riders burn every bridge to the north, but before Ashe they lower their lances. “Do not ask,” she says. Something in the water waits for the people at the ford. Bramble has not been in a boat since the bay. He looks at the river, takes off his shoes and gets in without a word. Beat 35 Tide Serpents."),
            ["quest.act3.springs-and-oil"] = ("Springs, Cogs and Oil",
                "The clockmaker’s daughter is an old woman now and wants her father’s cellar back. She needs silver for the cogs, and helmets for whoever stands under the pendulum. Ansel seals her letter with his ring. She looks at the seal for a long time."),
            ["quest.act5.short-days"] = ("Lamps at Four o'Clock",
                "A storm comes down at four in the afternoon and blows out every lamp in the camp. The fire does not even flicker, and Ashe sleeps well for the first time in weeks. “I do lamps,” says Ansel. “Fires are for young people.” Bring wood for the fire, and boar ribs and corn for everyone who sits there."),
            ["quest.act3.clock_king"] = ("The Clock That Would Not Stop",
                "“I built it with one hand that never moved,” says Old Tock, and winds himself up again. “Then it moved. Please. I cannot stop it alone.” Defeat him 3 times in The Clockmaker’s Cellar, until the spring breaks."),
            // Act 6
            ["quest.act3.hollow-lanterns"] = ("Lanterns in the Hollow",
                "No flame burns for long in Spiritwood. Idda weaves frostlace so thin that light can live in it. The frames are silver. “Hang them low,” she says. “Somebody may be walking home.”"),
            ["quest.act6.thorns"] = ("Thorns That Walk",
                "The trees at the edge of the wood have pulled up their roots. Bram Oakes asks you to be quick about it. “They were good trees,” he says. Beat 40 Thorn Treants."),
            ["quest.act6.goblin-guests"] = ("Guests with Green Ears",
                "Ghelbak stands at the gate with forty goblins, his hat in his hands. The dark has eaten their forest. “I opened a gate once,” says Ashe. “Let them in,” she and Wren say at the same moment. “We pay,” says Ghelbak, and puts a very old spoon into the bowl that waits for strangers. The goblins are afraid of Bramble. He teaches them all to fish, and by evening the small ones sit on his boots. Bring pies, pike, boots and rods."),
            ["quest.act6.black-line"] = ("The Ring Around the Wood",
                "Rangers of the White Stag shoot at everyone who comes close to the stag. Every arrow lands in front of your feet. “Nobody misses that well,” says Ashe under her helmet. “Those are orders.” Beat 40 of them and find a way through."),
            ["quest.act3.winter-store"] = ("The Rangers' Winter Store",
                "Bram Oakes builds huts for the rangers. Ansel’s list asks for more beams than that, for bridges in the north, and all of one odd length. Bram takes the pencil from behind his ear and makes a note. The goblins carry everything and do not drop a single log."),
            ["quest.act6.light-in-jars"] = ("Something Against the Pain",
                "Ysolde wants to help the stag, not hunt it. She boils lavender by the basket and hopes. Ansel holds the lamp for her. In the glass one small light moves by itself. “Against the dark evenings,” he says, and turns it away."),
            ["quest.act6.moonlit-herd"] = ("The Herd Without a Leader",
                "The herd of the white stag runs through the wood at night and tramples everything. Ghelbak’s goblins sit in the trees and will not come down. “Too many feet,” he says. “And nobody in front,” says Wren on the next branch. Beat 30 Moonlit Stags."),
            ["quest.act3.antler_saint"] = ("The Hollow Hart",
                "Edmer Thorn gave his seal to a white stag, because a stag wants no throne. He played the flute for it every night until he was gone. The light has eaten it from the inside. It lowers its head and waits. Defeat The Hollow Hart in Spiritwood Hollow."),
            // Act 7
            ["quest.act3.lowland-winter"] = ("Warmth for the Lowlands",
                "The lowland farms have no wood stacked and no winter coats. “Bad joke by sky,” says Ghelbak. Send trousers of fox and frostlace, hawk hides for the roofs, and hot hawk with herbs from Tobin’s stove."),
            ["quest.act7.black-glass"] = ("Feet of Stone",
                "The mountain road is guarded by golems of black glass. Somebody built them to keep people away from the pass. Hale is starting to ask why. “Nobody ever tells the guards,” says Ashe, and puts on her helmet. Beat 40 Obsidian Golems."),
            ["quest.act7.ash-road"] = ("A Road of Ash",
                "The snow on the pass is as high as a house. Bram Oakes wants to lay a road on top of it, plank by plank. He has asked Ansel about the odd beams. The old man had a good answer, and now Bram is ashamed that he asked. Bring ash, and shields against the wind."),
            ["quest.act7.fever"] = ("Ysolde Does Not Sleep",
                "Half the camp has the winter fever, and Ysolde has it too, but will not say so. Tobin sits with her at night. “Go to bed, both of you,” says Ansel. “I am awake.” He always is. Brew what she needs, before she falls over."),
            ["quest.act7.last-camp"] = ("The Last Fire Before the Pass",
                "“Why did you stay with the queen so long?” asks Wren. Ashe tells her everything but one night at her gate. Bramble puts more wood on the fire, so that nobody has to stop. Bring bear for the pot, and hides and reed for the beds, because after this there is only ice."),
            ["quest.act7.gargoyles"] = ("Eyes on the Ridge",
                "Gargoyles sit along the ridge and turn their heads when you pass. They do not attack until you go north. Beat 40 Basalt Gargoyles."),
            ["quest.act3.winter_king"] = ("A Winter Without End",
                "“My brother asked me for soldiers, to guard a throne,” says the dead king under the ice. “I said no, and he took my summer. You smell of his lamps. Did he tell you his name?” Defeat Hroth, the Winter King 3 times in The Frostbound Crypt."),
            // Act 8
            ["quest.act8.marching-supper"] = ("Supper for an Army",
                "“An army marches on its stomach, and goblins have two,” says Tobin, and has never cooked so much in his life. Ansel drives the wagon with the lamps. He looks north like a man who can see his house. Bring elk, pumpkins and potions, and topaz for his lamps."),
            ["quest.act8.blackguards"] = ("The Black Guard",
                "Veyra’s own guard holds the road. They salute Ashe, then they fight, and they all shout the same thing: “Not him! Keep him out!” Ashe puts on her helmet. “I commanded their outer wall,” she says. “Nobody passes, that was the order. We never learned who it was for. The queen had become what she once fought. I told her so, and I left.” Beat 45 of Veyra’s Blackguards."),
            ["quest.act3.eclipse-glass"] = ("Glass Against the Dark",
                "Whoever looks at Veyra’s black sun forgets the way home. Marla grinds black glass until you can look through it, and Bram Oakes builds the frames. Bring the stone for it, tent cloth, and boots for the march."),
            ["quest.act3.three-weapons"] = ("Three Weapons for the Citadel",
                "The guards on the wall know your favorite weapon by now. “So surprise them,” says Hale, who has taught you all she knows. Enemies below level 25 do not count."),
            ["quest.act8.light-for-the-lost"] = ("Light for the Lost",
                "Some of the scouts did not come back from the wall. Ysolde plants moonpetal along the road, so that they can find it. At night Bramble plants one more, for the people of the bay. In the morning everybody walks around it and says nothing. Idda hums the old song and looks for its last verse."),
            ["quest.act8.wraiths"] = ("What the Dark Lets In",
                "The dead of the old war walk around the citadel. They do not look at you. They look behind you, to where the wagon with the lamps stands. Beat 45 Dusk Wraiths."),
            ["quest.act3.eclipse_queen"] = ("Veyra, Eclipse Queen",
                "She built walls around her light, then a gate, then an army. Now she stands alone in front of it. “I know the story you were told,” she says. “He tells it well. I cannot let you pass.” Defeat Veyra in the Citadel of the Black Sun."),
            // Act 9
            ["quest.act9.cold-stove"] = ("Somebody Has to Light Them",
                "The stove is warm and Tobin cooks, but nobody can light the lamps. Only the fire still burns. Wren is angry at Ansel, and at everyone who misses him, and she misses him. Bring a roast and fresh snapper for everybody, trousers for the road, and sapphires, because they shine a little by themselves."),
            ["quest.act9.rift-watchers"] = ("The Blanket Is Gone",
                "Veyra’s darkness was a blanket, says Wren, who once had to make her bed. Under it he could not see the last light. Now it is off, and other things can see the valley. Beat 45 Rift Watchers in the Voidreach."),
            ["quest.act9.pell"] = ("Empty Hands",
                "The man at the gate is Pell, who carried Veyra’s candles for thirty years. Everybody looks at Ashe. It takes her a long time. “Let him in,” she says. Pell sees the star on Wren’s cheek. “I held the candle that night,” he says. “The queen did it with her own hand. I knew that it was not you, and I was silent.” Wren does not forgive him, but she puts down a bowl for him. Bring Pell a robe, a warm coat and supper."),
            ["quest.act9.stalkers"] = ("The Way to the Tower",
                "Pell knows a path to the king’s old tower. So does everything else in the dark. Beat 45 Void Stalkers and keep him alive. He has already been brave enough today."),
            ["quest.act3.summit-ropes"] = ("Ladders for the Tower",
                "The lower stairs are gone. “I built him his bridges,” says Bram Oakes. “I never asked where they went.” This time he signs every plank. On the lowest step Wren and Ashe talk until the fire is low. They were both sent away for the same night. Bram needs more redwood than ever before, and boots that grip."),
            ["quest.act4.ridge-packs"] = ("Poison on the Steps",
                "The king did not like visitors. Something black grows on the steps of the tower and eats through boots. Pell is afraid of Bramble, until Bramble kneels down without a word and takes him on his back. Bring nightshade against the black, and silverbeet for the climbers."),
            ["quest.act3.above-the-clouds"] = ("Above the Clouds",
                "The builders were never told to stop, so the tower still grows. The king’s own room is on the twentieth floor, and something stands in front of the door. Climb the Endless Tower and beat the guardian of floor 20. Bring good armor."),
            // Act 10
            ["quest.act10.sand-boots"] = ("Dressed for the Desert",
                "By day the desert cooks you, and by night it freezes you. Pell has read everything about it and seen nothing, and he cannot wait. Wren walks behind him now, not ahead, and counts heads. At night she stands watch beside Ashe. Neither says a word, but she stays. Bring boots of stormweave, rods to find water, and hides for the tents."),
            ["quest.act10.magus"] = ("Letters Without a Name",
                "The Veil Magi carry letters for the king now. Every one of them ends with a line of the old legend. Hale burns them. Wren steals one out of the fire and will not say why. Ashe sends hers back. “No orders,” she says. “Not his, not anybody’s.” Beat 45 Veil Magi."),
            ["quest.act10.wells"] = ("Forty Days of Sand",
                "Bramble lies down, puts his ear to the sand and listens. “Here,” he says. In the old well there is water, and a coin with a worn head and three letters: ANS. Bring chili for the diggers, and hoods and trousers against the sun."),
            ["quest.act10.night-drakes"] = ("Shadows on the Dunes",
                "Night Drakes follow the camp from dune to dune. One of them wears a saddle with a crown on it. “He wants to know if we are well,” says Bramble. “That makes it worse.” Beat 50 of them."),
            ["quest.act4.deep-ore"] = ("Ore from the Deep Vein",
                "“He has my iron,” says Marla. “He does not have this.” It is the longest speech she has ever made. She puts a pencil behind Bram’s ear, and he leaves it there. Dig cobalt for them, a mountain of it."),
            ["quest.act10.map"] = ("The Queen Under the Sand",
                "Pell finds the temple in an old book and draws you the map. His hand shakes with joy. Idda weaves cloth to carry the gold home. “And something nice for the queen,” she says. “She has had no visitors for a very long time.”"),
            ["quest.act10.neferis"] = ("Neferis, the Buried Sun",
                "“Is it morning?” asks a voice under the sand. The light in the temple is almost right. “You are not my servants,” she says, and gets up. Defeat Neferis in the Temple of the Buried Sun. Be kind, if you can."),
            // Act 11
            ["quest.act4.ridge-fires"] = ("Fires on the Summit",
                "A fire on every rock, so that nobody up there is ever out of sight of one. Wren writes the camp’s book now. She reads the list out loud, to everybody, twice. There are no secret lists any more."),
            ["quest.act11.weavers"] = ("What the King Has Hired",
                "Abyss Weavers have begun to spin a wall across the ridge. Idda feels a thread between her fingers. “Bad work,” she says. “No heart in it.” Beat 45 of them."),
            ["quest.act4.ward-cloth"] = ("The Knot",
                "The king’s gate is hung with your own silk. Idda touches it and smiles for the first time in weeks. “I never trusted a song without an end,” she says. “So I tied him one bad knot. Pull there.” Bring her what it takes to pull a gate down."),
            ["quest.act4.cold-stars"] = ("Where the Stars Went Quiet",
                "Once the star stood here. The Dawn Griffins still circle the empty place and let nobody pass. Bramble looks up for a long time. “They are waiting for it, too,” he says. Beat 60 of them."),
            ["quest.act4.ward-bars"] = ("Marla's Answer",
                "“My iron holds his gate up,” says Marla. “And my beams,” says Bram Oakes. “Then you know where it breaks,” says Ashe. She gives everyone a place, and the gate is her own. Marla and Bram forge and saw all night. An emerald hangs in every tent, because cold light fears a green stone."),
            ["quest.act11.many-heads"] = ("How to Feed Many Heads",
                "Pell has an idea. If it eats, perhaps it does not bite. Ghelbak thinks it is the best plan he has ever heard. Tobin asks if it has allergies. Bring basilisk, emberroot and hides, enough for a guest with many mouths."),
            ["quest.act3.astral_hydra"] = ("The Astral Hydra",
                "Orla was the king’s nurse, and she taught him his song. She carried her seal up here to sing the star its last verse, but this came down first. The words are still scratched into the rock. Defeat The Astral Hydra in the Starfall Nest."),
            // Act 12
            ["quest.act4.long-dark"] = ("Oil for the Long Dark",
                "Whatever sits up there drinks the strength of those who come near. Ysolde wants every one of you to carry the best she can brew. She counts the bottles only once. “It has to be enough,” she says."),
            ["quest.act12.tyrants"] = ("Crowns on the Snow",
                "The Starfall Tyrants kneel to the light on the throne. They wear crowns that you have seen before, on people you beat. “Stolen,” says Wren. “I know that when I see it.” Take them back. Beat 45 Tyrants."),
            ["quest.act12.ruby-road"] = ("A Red Line in the Snow",
                "The light on the summit is so bright that people walk in circles. Bramble lays a red line of rubies, so that everyone finds the way back. “Everyone,” he says again, and looks at the empty chair. Bring thick coats and a hot supper, too."),
            ["quest.act4.every-weapon"] = ("Every Weapon You Own",
                "Hale has nothing left to teach you. She wants to see it all once more, because it is beautiful. Ashe comes in her helmet to fight beside you, and Hale stands up. “Sit down, sergeant,” says Ashe. It has never worked yet. Somebody has painted a small green scarf over the scratched crest on her shoulder. Wren has green paint on her hands. Enemies below level 50 do not count."),
            ["quest.act4.last-supper"] = ("The Last Supper on the Ridge",
                "Tobin cooks his grandmother’s soup for six, and one bowl more. She cooked at the old court and never told him who the six were. Now he knows. Bram Oakes has built one long table for all of you. Bring manticore, swordfish and a cloth for it."),
            ["quest.act4.sentinel-ledger"] = ("The Sentinels' Ledger",
                "Throne Sentinels built the throne, and nobody ever sent them home. They write down everyone who comes. Your names are on the first page already, in Ansel’s fine hand, and beside them he has drawn a small lamp. Beat 80 of them."),
            ["quest.act4.hollow-throne"] = ("The Hollow Throne",
                "He wears the crowns of everyone you beat for him, and there is hardly any Ansel left between them. “One more winter,” he says. “Only one more. They were so cold.” Go in alone and defeat The Hollow Sovereign. Wear a whole set of armor of level 70 or higher, and drink the Divine Health Potions from Ysolde."),
        };
    }
}
