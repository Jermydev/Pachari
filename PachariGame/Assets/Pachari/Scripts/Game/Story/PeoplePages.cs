using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// The pages about the people of the story in the journal. Each person has a short piece from the beginning or from the act in which
    /// they are met, and one more after certain acts: a piece may be shown when its act is finished (0: always). None tells anything
    /// before the story does. The portrait is the name of a StoryPerson in small letters, or NoPortrait.
    /// </summary>
    public static class PeoplePages
    {
        public const string NoPortrait = "none";

        public static IReadOnlyList<(string id, string name, string portrait, int afterAct, string text)> All { get; } = new[]
        {
            // Wren
            ("wren", "Wren", "wren", 0,
                "Twenty years old, the scout, and she has slept in more barns than beds. She sits where she can see the road, and Ashe, and she keeps her shoes on. Ask her how long she will stay, and she says: “Until it gets boring.” So far she has not even unpacked her bag."),
            ("wren", "Wren", "wren", 1,
                "“On the street you learn three things,” says Wren. “Never sleep without shoes. Never take the same way twice. Never owe anybody.” She took bread, mostly. “If they call you a thief, be a good one.” She does not say who called her that first."),
            ("wren", "Wren", "wren", 4,
                "Nobody knows where she was born. A cart with turnips found her by the road when she was small, and it was on its way to a citadel in the north. There she scrubbed and carried and made the queen’s bed. In the evening the housekeeper counted the maids, and Wren liked that. Then one night a locked chest stood open, and Wren had cleaned the room."),
            ("wren", "Wren", "wren", 5,
                "Ansel has taught her to read. The first word was her own name. She has scratched it into the camp fence, low down, where only somebody who looks for it will find it: WREN. The letters are crooked, and she goes past them more often than she has to."),
            ("wren", "Wren", "wren", 6,
                "In the maids’ room they had a game. One of them was the commander, with a bucket on her head, and the others had to hide. Wren was never found. “I was the best,” she says. Since that evening in the wood she sits with her back to the fire, so that she does not have to see who else is there."),
            ("wren", "Wren", "wren", 8,
                "“I thought that it would feel better,” says Wren, and wipes a dagger that is clean already. “She knew it the next morning. He knew it all the time, and he taught me my own name.” In her pocket is a small bill for a stove. She has not said a word to Ashe about it. She has only moved her blanket to the other side, next to hers."),
            ("wren", "Wren", "wren", 10,
                "One morning in the desert her shoes stand beside her blanket, both of them, with sand in them. She looks at them as if somebody else had put them there. “It was hot,” she says. It is never hot in the desert at night. Ashe looks at the shoes, and then at the sky, and says that it was very hot indeed."),
            ("wren", "Wren", "wren", 12,
                "Somebody has to count the stars, so Wren has begun. She was at six hundred and four when one of them moved. In spring she opens the rooms above the North Gate for everybody who is found beside a road. She will count them every evening, aloud. One hinge of the door is made of a queen’s ring."),

            // Bramble
            ("bramble", "Bramble", "bramble", 0,
                "People go quiet when he comes in. He is about forty, huge, and more scar than skin, and he always takes the seat where the wind comes from. He says about ten words a day. Most of them are to fish."),
            ("bramble", "Bramble", "bramble", 1,
                "He fought in the pits for more than twenty years, and he won nearly every time. People who knew him then cross the road when they see him. If you ask him about it, he gets up and looks after the fire. His hands are as big as plates, and he picks up a cup as if it were an egg."),
            ("bramble", "Bramble", "bramble", 3,
                "He has told you about the man with the purse, and you have told nobody. At the well he still says a name with every pull, and in the morning all the barrels are full. There are thirty-nine names. The fortieth pull is quiet. He knows that you count."),
            ("bramble", "Bramble", "bramble", 4,
                "In his pocket is a short end of rope. When he thinks that he is alone, he ties his father’s knot into it, opens it, and ties it again. In the storm the knot held all night. It was the hand that let go, for one moment, and he looks at that hand a good deal."),
            ("bramble", "Bramble", "bramble", 5,
                "At the ford he was ready to be hit, and two people got in the way. He has thought about it a good deal. “They pushed,” he says. Since then he cuts the bread into three pieces, one for Wren, one for Ashe and one for himself, and he measures them with his thumb. His own is always the smallest."),
            ("bramble", "Bramble", "bramble", 6,
                "His last fight was against a young man who would not stay down. Bramble picked him up, walked out through the door for the guests, and carried him through the night until he found a healer. It was Ysolde. The young man is a baker now, with a limp, somewhere in the south. Bramble knows all that. He cannot say what they called him."),
            ("bramble", "Bramble", "bramble", 7,
                "He had made up his mind to stay awake, and he slept. Nobody has said a word about it. Since then he wakes up every two hours and looks across the fire at two blankets. “Both there,” he tells the trout in the morning. The trout seem to be used to it."),
            ("bramble", "Bramble", "bramble", 10,
                "Every morning Tobin sits down beside him. “Tell me again how he got up,” he says. Bramble tells it. The first time it took him nine words. Now it takes twelve. When he comes to the part with the leg he stops, and Tobin waits, and then he says that part, too."),
            ("bramble", "Bramble", "bramble", 11,
                "Half a mountain hung on that rope. Afterwards it took four people to open his fingers, one after the other. “Everyone through?” he asked. Wren told him the number. He asked for it a second time."),
            ("bramble", "Bramble", "bramble", 12,
                "“Tam,” he says one evening to a trout. “My father called me Tam.” He has dug a ditch from the river to the old pit, alone, and carp swim where he used to fight. In spring his boat brings people up the river to the North Gate. Two names, three oars. One of the first was a baker with a limp. He looked at Bramble for a while, held out his hand and said: “Once more?”"),

            // Ashe
            ("ashe", "Ashe", "ashe", 0,
                "She is twenty-six, and she sits straight even when she sleeps. Her hair is long and fair, her boots are always clean, and her cloak always hangs over the same shoulder. When she says “we”, she means herself. “We are not hungry,” she says, and Tobin gives her twice as much."),
            ("ashe", "Ashe", "ashe", 1,
                "Her family kept the North Gate for five generations, and in all that time it was never shut. At the age of ten each of them had to hold the key for one night, to learn how heavy it is. “Who ruined this crest?” asked Marla. “We did,” said Ashe. More she would not say, and Marla does not ask twice."),
            ("ashe", "Ashe", "ashe", 4,
                "She jumped into the bay in the middle of a storm. “We learned to swim in a moat,” she says. “It was shorter.” The steel she threw off had cost her three years of pay. She does not miss it. Something is still in her boot, though, and she will not say what it opens."),
            ("ashe", "Ashe", "ashe", 6,
                "She was the commander of the outer wall at twenty-one, the youngest there ever was, and three hundred people stood up when she came in. She knew all their names, and who had a cough. “Why did you not tell her?” asks Tobin. “We wanted to,” says Ashe. “Every evening.” Hale has known it from the first day, and now everybody is cross with Hale."),
            ("ashe", "Ashe", "ashe", 7,
                "She swore to a queen who hated walls, and then she shut the North Gate for her. Nobody passes: she gave that order so often that it still comes out in her sleep. Now she looks at every track in the snow, to see where it goes. Sometimes she says “I”. She says it carefully, like a word from another language."),
            ("ashe", "Ashe", "ashe", 8,
                "One good deed in seven years of orders, and it let the king in. Without that night he would have no lamp, and not one seal would be open. “And if he had told you his name?” asks Hale. “I would have locked the North Gate,” says Ashe. She thinks about it for a whole evening. “No,” she says then. “I would have brought him in to the stove. He was cold.”"),
            ("ashe", "Ashe", "ashe", 12,
                "She has taken the North Gate off its hinges. It took a day, and Hale saluted the hole. The key hangs beside the road now, low enough for everybody. In spring there will be a house with a fire in it, and Wren’s rooms above, and Bramble’s boat below. Nobody is asked for a name there before supper."),

            // Ansel Wick
            ("ansel", "Ansel Wick", "ansel", 0,
                "The camp’s lamplighter. He must be close to ninety, and he knows a story for every stone. He remembers who takes honey in the tea and whose mother was ill. “One light stays on,” he says every evening, and leaves a lamp burning when the others sleep. He never seems to."),
            ("ansel", "Ansel Wick", "ansel", 3,
                "When he was small he could not sleep in the dark, he tells the children. So his nurse put a lamp into the window and said: one light stays on. He stays with them until they are asleep. They always offer him the stool, and he always thanks them for it."),
            ("ansel", "Ansel Wick", "ansel", 5,
                "“I had a brother,” he says, and trims a lamp that does not need it. “We do not write. And I taught a girl to read once, long before Wren. She is angry with me.” He holds the light a little higher. “She was always the clever one.”"),
            ("ansel", "King Anselm", "ansel", 8,
                "He lit your lamps, taught Wren to read and sat up with everybody who was ill, and all of it was real. He was also King Anselm all that time. He knew who had taken the lamp and who had paid for it, and he never said a word. It is the same man. That is the hard part."),
            ("ansel", "King Anselm", "ansel", 10,
                "He was nineteen and had been king for three months when the hungry winter came. He only wanted that no child is ever cold again. So he sang to a star, and it stayed. When he saw it grow weaker, he told nobody. One more winter, he said, and after that one more, for sixty years."),
            ("ansel", "Ansel Wick", "ansel", 12,
                "Nobody knows where he went. The chair was still warm, says Wren. In spring Pell climbed up to the old tower to air the rooms. The table for six is still there. All six plates were clean."),

            // Spark
            ("you", "Spark", NoPortrait, 1,
                "Nobody in the camp knows much about you. “Does not talk, but the wood is always stacked,” says Marla, and that is high praise. Wren has asked three times where you come from, and three times you have put more wood on the fire. So she calls you Spark, and now the goblins on the road do it, too."),
            ("you", "Spark", NoPortrait, 4,
                "Hale has found a boot stuck in the door of the camp fence every morning, so that it cannot fall shut at night. She took it out nine times. Then she looked at whose boot it was, and at the one who walked around with only one, and since then she brings a wedge of wood. She has never mentioned it."),
            ("you", "Spark", NoPortrait, 7,
                "Idda knows everybody by their steps. She says that yours have changed on the pass. “You used to walk like somebody who is going somewhere,” she says. “Now you walk like somebody who has been there.” She holds her head to one side and waits. You bring her more wool."),
            ("you", "Spark", NoPortrait, 8,
                "There is a loose stone in the wall beside the North Gate, low down, where a child would find it who has to wait for a long time. You had your hand on it before you looked. Wren saw that. She has not said anything. But she counts things, and she has counted this one, too."),
            ("you", "Spark", NoPortrait, 11,
                "Ashe has told nobody, and neither have you. But every evening now she sets a second bowl beside her own and looks round until you come. Once, when she thought that you were asleep, she said your name, the right one, only to hear if she still had it."),
            ("you", "Spark", NoPortrait, 12,
                "In the camp’s book stands one line about you, in Wren’s crooked letters: “Lit the fire.” Underneath Bramble, who does not write, has drawn something with a stalk. In spring a woman with four goats comes up the road and wants to know, very loudly, where you are. She has your father’s chin. Tobin puts one bowl more on the table."),

            // Tobin Reed
            ("tobin", "Tobin Reed", "tobin", 0,
                "The cook, twenty-nine years old, and there is always flour on him somewhere. He forgets nobody’s birthday, and if you have none, he gives you one. Wren does not know hers, so it is the day of the first fire now. He talks while he cooks, and he thinks that most troubles are only hunger."),
            ("tobin", "Tobin Reed", "tobin", 1,
                "His grandmother cooked at the old court and left with the nine carts and a goose. She taught him the soup: six bowls, and one bowl more. “Who are the six?” he asked her. She stirred for a while. “Eat,” she said."),
            ("tobin", "Tobin Reed", "tobin", 5,
                "The bowl more is for whoever comes in from the dark. That is true. But when he fills it, he looks at the road. His big brother Perrin went to look for this valley ten years ago, and Tobin, who was nineteen, had shouted at him about salt. He came here to look for him. Only you know that."),
            ("tobin", "Tobin Reed", "tobin", 9,
                "Now he knows who the six were. He stood in front of that table for a long time and then washed the dust off five clean plates. “She cooked for them on the last evening,” he says. “She must have heard every word, and she only told me about the soup.”"),
            ("tobin", "Tobin Reed", "tobin", 10,
                "He has written a letter to a baker. It is the ninth. The first eight were too long, or too short, or wet. “What does one write after ten years?” he asks. “Come and eat,” says Bramble. That is the whole letter now. Tobin has carried it in his apron for three days, because he likes to know that it is there."),
            ("tobin", "Tobin Reed", "tobin", 12,
                "He is building a kitchen on the Old Road, in the place where the toll was. The sign says: Six and One More. One evening in spring Bramble’s boat brings a man with Tobin’s nose and a bad leg, and he asks if there is any soup left. There is one bowl. “It needs salt,” says Perrin. “I know,” says Tobin."),

            // Marla Flint
            ("marla", "Marla Flint", "marla", 0,
                "The smith, thirty-six years old. She says little, and all of it is true. In the evening she counts her hammers. There are seven, and one of them is too small for her hand. She counts it like the others and does not explain it."),
            ("marla", "Marla Flint", "marla", 3,
                "On a shelf over the forge stands a helmet of copper, with a dent. It is always polished. “Copper is for hinges,” she says, when she sees you looking. “Iron is for people you want back.” Then she works until it is dark."),
            ("marla", "Marla Flint", "marla", 7,
                "Joss was her husband. He laughed a great deal, and he wore the copper helmet because she had nothing better to give him. That was six years ago. Since then nobody leaves her forge without good iron, paid or not. If she says that something is thin, let her have it."),
            ("marla", "Marla Flint", "marla", 10,
                "She and Joss made the small hammer together, for a child who would stand at the anvil one day. No child came. She tells you this in eleven words, and then she looks as surprised as you are."),
            ("marla", "Marla Flint", "marla", 12,
                "The King’s Gate is a hundred plows now, and one bell for the bay with a name in it: MARIS. It rings in the evening, on time. A goblin girl stands on a box beside the anvil. She hits everything but the iron. The small hammer fits her exactly."),

            // Bram Oakes
            ("bram", "Bram Oakes", "bram", 0,
                "The carpenter, thirty-two years old. He asks every tree if it minds, and waits for the answer. He measures twice, cuts once, and carries a pencil behind his ear that he looks for all day long. The chairs he makes are so good that people fall asleep in them."),
            ("bram", "Bram Oakes", "bram", 3,
                "He made the best chair of his life, for Ansel’s bad back. Ansel thanked him very much. “He has not sat in it yet,” says Bram, and runs his thumb along the wood to find out what is wrong with it. There is nothing wrong with it."),
            ("bram", "Bram Oakes", "bram", 6,
                "He never met his grandfather. He has the pencil, and eleven letters, one for every spring. “The work is going well. It is nearly finished. Kiss the little one.” Nobody at home ever found out what it was. Bram never asked, either. It has bothered him since he said so aloud."),
            ("bram", "Bram Oakes", "bram", 9,
                "The plan in the tower was drawn by two hands, seventy years apart. The older one makes its sevens with a little hook, like the letters. Bram has left his pencil lying there. He sits at the fire and holds a piece of wood, and does nothing with it at all."),
            ("bram", "Bram Oakes", "bram", 12,
                "In the ledger of the sentinels he found a line in a hand that he knew: Oakes, nearly finished. He wrote under it: “It is finished. Go home.” Now he builds back the bridges that the riders burned. He signs every plank, and first he walks to the other side, to see where it goes. For each beam he plants a tree, and asks if it minds."),

            // Idda
            ("idda", "Idda", "idda", 0,
                "The weaver. She is old and nearly blind, and she knows you by your steps. Wren walks like a question, she says, and Bramble like somebody who is trying to be small. She always knits one end of a scarf longer, so that somebody else can have it too."),
            ("idda", "Idda", "idda", 2,
                "When the sky went dark she was twelve and carried wool at the old court. Ask her what the king looked like. “He had good shoes,” she says. “Wool girls look down.” But she knows that song of Ansel’s. She heard it once through a door, and it had another end."),
            ("idda", "Idda", "idda", 5,
                "She hums while she weaves, always the same four lines. At the end she stops, shakes her head, and pulls the thread tight. “Everybody at the court knew that something was wrong,” she says. “And everybody waited for somebody else to say it.”"),
            ("idda", "Idda", "idda", 11,
                "So that was the strange little knot. “At twelve I kept my mouth shut,” says Idda. “At eighty-two I tied a bad knot into his silk, and I would like that to be written down.” Wren has written it down."),
            ("idda", "Idda", "idda", 12,
                "She teaches the whole song to everybody who comes by, both halves, and is strict about the second. On her loom hangs a cloth with all of you in it, the goblins too. She has left the edge open. “It is not finished,” she says. “It is only the end of the day.”"),

            // Ysolde Fenn
            ("ysolde", "Ysolde Fenn", "ysolde", 0,
                "The healer. She is twenty-six, she is always there, and she counts everything twice. She asks how you are and really wants to know. Nobody has ever seen her sleep. “Later,” she says."),
            ("ysolde", "Ysolde Fenn", "ysolde", 3,
                "She keeps an empty bottle in her bag and never fills it. It is the twelfth, from that winter in the marsh. “My teacher looked at the eleven and then at me,” she says. “He said that he could count, too.” She was nineteen then. It is seven years ago, and she can still tell you what the weather was."),
            ("ysolde", "Ysolde Fenn", "ysolde", 7,
                "She had the fever herself, and Tobin and Ansel sat with her. For two days other people counted the bottles, and the number was right. “I do not know what to do with that,” says Ysolde. She drinks the tea all the same."),
            ("ysolde", "Ysolde Fenn", "ysolde", 10,
                "“So that was Perrin,” she says. She set his leg in the middle of the night, on a kitchen table, while somebody as big as the door held the lamp. “I asked him what he was called,” says Ysolde. “He said: Salt. I thought that he wanted some.” She has looked it up. It stands in her book, between the bandages and the bill."),
            ("ysolde", "Ysolde Fenn", "ysolde", 12,
                "She slept for two days and two nights, and the camp walked on its toes. Now she has a house for the sick, in what was once the hall of a queen. It has windows on every side. Two pupils count the bottles, and the bread comes from a kitchen on the Old Road. Over the door stands an empty bottle with a flower in it."),

            // Sergeant Hale
            ("hale", "Sergeant Hale", "hale", 0,
                "She taught half the valley to hold a shield, and the other half to duck. She is thirty-eight, and she has one bad knee and a voice that opens doors. She calls every one of her mules Captain, so that for once an officer does what she says."),
            ("hale", "Sergeant Hale", "hale", 2,
                "The toll house is still standing, she says, on a road with grass on it. Her grandfather guarded it until he died, and then her father took over the badge. When she was small she brought him his supper there. She asked him what he was guarding. “The road,” he said. She wears his tin badge under her shirt."),
            ("hale", "Sergeant Hale", "hale", 7,
                "She was on the queen’s outer wall for nine years, the last two under Ashe, until a ladder broke and her knee with it. Ashe signed the paper, gave her the better mule and told her to go somewhere warm. “Best order I ever got,” says Hale. “And the only one with a reason in it.”"),
            ("hale", "Sergeant Hale", "hale", 8,
                "Berit is one of those who breathe again. The first thing she asked was how big he is by now. Hale did not know, so she held out her hand, here, and then a little higher. “He still has the hat,” she said. She did not know that, either. But the next cart went south with Berit on it, and Hale had paid the driver."),
            ("hale", "Sergeant Hale", "hale", 12,
                "She goes from post to post with her list and a mule named Captain: the bandits on the Old Road, the sentinels on the summit, a giant at a crater who still waits for the end of his shift. She stands up straight in front of each of them. “It is over,” she says. “You did well. Go home.” At her father’s toll house she says it too."),

            // Ghelbak
            ("ghelbak", "Ghelbak", "ghelbak", 1,
                "Chief of the hobgoblins. Every chief is called Ghelbak, it saves work. He collects paper, though he cannot read it, and he has never paid for anything in his life. “Paying is for people who have lost,” he says, and holds out his bowl again."),
            ("ghelbak", "Ghelbak", "ghelbak", 6,
                "“Who pays is a guest,” says Ghelbak. “Who does not pay is only hungry.” That is why he gave away the spoon, and he had nothing else. When nobody is near he tells you what his mother called him: Nettle. If you repeat it, he will say that you made it up."),
            ("ghelbak", "Ghelbak", "ghelbak", 7,
                "The goblins have planted acorns along the edge of Spiritwood, one for each of them. “Takes a hundred years,” says Ghelbak, very pleased. “Good. We stay.” The next morning there was snow on them. He has put his hat over the smallest one and goes about with cold ears."),
            ("ghelbak", "Ghelbak", "ghelbak", 12,
                "The dark ate his forest, so he is planting a new one. He walks along the acorns every morning and tells them to hurry. He still asks for a toll on the road. It is one story or one spoon of soup, and children pass for free. The spoon is back in Tobin’s kitchen, on a hook of its own."),

            // Veyra
            ("veyra", "Veyra", "veyra", 1,
                "Only two people in the camp have ever seen her, and neither will talk about it. She writes a beautiful hand. Her riders go from house to house and ask for the fire from the stove, and people have to say thank you. Where they have been, it gets dark earlier. “She sounds so nice,” says Tobin, and puts a second bar on the door."),
            ("veyra", "Veyra", "veyra", 5,
                "She asks a great many questions. Is it warm enough? Did you sleep well? Can you run in those shoes? A woman at the ford tells it. The queen gave her a lantern and an hour, and waved to her from the window. “She was not angry at all,” says the woman. “She was having a lovely evening.”"),
            ("veyra", "Veyra", "veyra", 7,
                "Ashe says that there was another queen once, with the same face. That one fed the north for two years and stood in the snow herself to hand out the bread. Wren has thought about it for three evenings. “Then where did she go?” she asks. Nobody can tell her."),
            ("veyra", "Veyra", NoPortrait, 8,
                "She remembers all of it. She remembers every letter and every village, and that she smiled. She was the youngest of the five keepers. She held on longer than the others, alone and in the dark, so that her father would never get the last light, and it made her into this. She has asked Ashe for one thing only: a list of the names."),
            ("veyra", "Veyra", NoPortrait, 9,
                "Every winter she wrote her father a letter, and never sent one. Pell held the candle. The first ones all begin in the same way: “The first word you taught me was my own name.” In the later ones the writing is more beautiful, and the word father does not come up any more. Wren has read them all. She did not say anything for the rest of the day."),
            ("veyra", "Veyra", NoPortrait, 12,
                "She is not queen of anything now. She takes down her wall with her own hands, and on each stone she writes a name from the list before Bram may build a bridge with it. The light had kept her young. This spring she found the first small line beside her eye and showed it to everybody. Wren has not forgiven her. But she lets her carry the water. “Every day,” says Wren. “I count.”"),

            // Queen Veyra, long ago
            ("veyra_before", "Queen Veyra, long ago", "veyra_before", 8,
                "In the hall of the citadel hangs an old picture. A young queen throws her keys into a moat and laughs so much that one can see a crooked tooth. The people around her are thin and blink at the sun, because they have just come out of her father’s dungeon. One of them is wearing her coat."),
            ("veyra_before", "Queen Veyra, long ago", "veyra_before", 12,
                "People in the north still sing about her: the two hungry years, the kitchen with the open door, the stable boys whose names she knew. Ashe knows every verse. Veyra sits on what is left of her wall, with dust on her hands, and listens. “That was somebody else,” she says. “No,” says Ashe. “I was there.”"),

            // Pell
            ("pell", "Pell", "pell", 9,
                "He is forty, and he has carried the queen’s candles since he was ten. When all the others had to swear on her light, nobody asked him. Nobody asks a candle. He reads everything: maps, recipes, the backs of letters. “A candle has no opinion,” he used to say. He is trying hard to get one now. So far he is against stairs."),
            ("pell", "Pell", "pell", 10,
                "He has seen the desert. It was not like the books at all, it got into everything, and he was sick on a camel cart. He says that these were the best days of his life. Beside his plate stands the bowl that Wren put down for him. He washes it himself."),
            ("pell", "Pell", "pell", 12,
                "He has a room full of the king’s books, with the door open, and teaches everybody to read who asks. The first word is always the name. On the wall hangs a list of places that he has only read about. He has crossed out three. When somebody is accused of something, Pell is the first one to stand up."),

            // The Five Keepers
            ("keepers", "The Five Keepers", NoPortrait, 3,
                "Karn was the first. He was a smith who made something for a friend and understood too late what it was for. The light burned his hands for seventy years. The ones who find him now say that he sits beside a cold forge and holds things, one after the other, just to put them down again."),
            ("keepers", "The Five Keepers", NoPortrait, 4,
                "Maris was the lady of a court by the sea. She always came late, and they rang the bells until she was there. Then the sea came to look at her light, and she held on to it when she had nobody left to ring for her. All that was missing in the end was her name."),
            ("keepers", "The Five Keepers", NoPortrait, 6,
                "Edmer Thorn was a hunter and taught people to be quiet. He gave his light to a white stag, because it was the only creature he knew that wanted nothing. When he saw what he had done to it, he played the flute for it every night. Somebody in the wood still knows the tune."),
            ("keepers", "The Five Keepers", NoPortrait, 8,
                "That is what the light does to those who hold it alone. First they cannot put it down. Then it stops hurting. Then they begin to like it. Karn was saved by his hammer, and Maris by her name. The stag never had a choice. Veyra was the strongest of them, so with her it went the furthest."),
            ("keepers", "The Five Keepers", NoPortrait, 11,
                "Orla was a nurse. She was not wise and not strong. She knew a song for people who cannot sleep. She went up to the summit alone, very old, to sing it to the end, and did not get there. You read her last verse from the rock. The only thing she did wrong was to go without company."),
            ("keepers", "The Five Keepers", NoPortrait, 12,
                "They were five people at a table who loved the sixth, and they were ashamed, so they told nobody. That was the whole mistake, on both sides. Now a bell is rung for one, a forge is cold for one, a flute is heard in the wood, and a song has its end. The fifth carries water."),
        };
    }
}
