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
                "Seventy years ago a star stood over this valley, and nobody here was afraid of the dark. Then the sky went black, and the people packed their carts. Tonight three strangers have come down three different roads, to the place where a splinter of the star fell. They sit in the rain around a ring of stones: Wren, thin and quick, with a small star burnt into her cheek; Bramble, as wide as a door, whom the others try not to look at; and Ashe, who sits up straight even now and keeps her wet cloak over one shoulder.\n\n"
                + "Then the wind lifts the cloak. On the armor under it is a star, too. Somebody has scratched it out, but Wren would know it in the dark.\n\n"
                + "“That is Queen Veyra’s,” she says, and there is a knife in her hand. “You are from the North Gate. The one that never opens. Which of us did she send you for?”\n\n"
                + "“Nobody sent us,” says Ashe. “Put that away, thief.”\n\n"
                + "Bramble gets up without a word and sits down between them, where the wind comes from. The log groans. There is no way past him.\n\n"
                + "An old man holds up a lamp. “Nothing burns in this place,” he says kindly. “I have tried.”\n\n"
                + "You kneel down in the wet grass all the same, take an old flint out of your pocket, and strike a light for the three of them. It catches at once. The old man takes a step back. It is a good fire, and on a clear night a good fire can be seen from very far away.",
                "Ghelbak sits down in the grass and laughs until he coughs. Under the loud voice he is thin, and so is everybody behind him. “The road is yours,” he says, and sniffs the air. “Who made that soup?”\n\n"
                + "“My grandmother, in a way,” says Tobin, and fills a bowl for him. “Soup for six, she always said, and one bowl more.”\n\n"
                + "Nobody hears the rider until he stops at the edge of the light, in black armor. It is a cold evening, and his horse breathes steam. He does not. He bows to Ashe, gives her a letter, and rides back into the dark.\n\n"
                + "Ashe reads it aloud. “Dear little thief, dear knight. I can see your fire from my window. How cozy! I give you a head start, until the snow comes. Then I shall fetch the fire, and the two of you. Do dress warmly. Veyra.”\n\n"
                + "“I cannot read, but I can count,” says Wren. “There is one more line.”\n\n"
                + "“Yes,” says Ashe, and puts the letter into the fire.\n\n"
                + "Ansel looks at the sky. “I light the lamps at eight now. In spring it was nine,” he says. “Where she is, there is no day at all. Open the five seals, and the star comes home, and her dark is over. The five keepers went east, through the old mine. The man with the lantern writes down everybody who passes.”\n\n"
                + "“Then we need his book before the snow comes,” says Ashe.\n\n"
                + "“We?” asks Wren, and looks round at you. “Are we a we, Spark?”\n\n"
                + "You are packing already.\n\n"
                + "That night Bramble puts her knife and Ashe’s sword under his blanket, and lies down on both."),
            [2] = ("The Man with the Lantern",
                "In the morning Bramble hands out the weapons with the porridge, and then they walk east, with him in the middle. The ash of the letter is still in the fire behind them. There is grass on the road. Bandits sit beside it, and every one of them wears a tin badge on the inside of his coat. Sergeant Hale knows that badge. Her grandfather guarded a toll house on a road that nobody took any more, and after him her father did, and both of them polished it every evening.\n\n"
                + "“Why did they not just go home?” asks Wren.\n\n"
                + "“Nobody told them to,” says Hale, and pulls her boot tight. “A good guard does not ask.”\n\n"
                + "“No,” says Wren, and looks at Ashe. “They never do.”\n\n"
                + "Ashe reaches for her sword. Bramble’s hand is there already.\n\n"
                + "“And your man with the lantern?” he asks Wren. It is his longest speech since Tuesday.\n\n"
                + "“Stands in the mine and sends everybody back,” says Wren, who has run ahead to look. “He waved at me. Kindly.”",
                "The Warden looks past you, at Ansel, and lifts his lantern as one greets a master. Then it goes out. Bramble and Ashe have to open his fingers together. He has not been able to put it down for seventy years.\n\n"
                + "“Every lamplighter learned from him,” says Ansel, and takes off his hat. “Me too.” He holds his own lamp over the Warden’s little book, and for once it is not quite steady.\n\n"
                + "Five names stand there, all from one night, and beside each name is a road. Karn, to his forge in the crater. Maris, home to the bay. Thorn, to Spiritwood. The fifth line is washed out. The fourth says: Veyra, north.\n\n"
                + "“The queen has one of them?” Wren turns round to Ashe. “You knew that.”\n\n"
                + "“We knew that she keeps a light,” says Ashe. “We never heard what it was.”\n\n"
                + "“And you did not ask.”\n\n"
                + "Bramble puts one hand between them, and the other one on the wall. Far below, something has begun to pour. The Warden was not keeping people out. He was keeping the sea in.\n\n"
                + "“That is not a river,” says Bramble. “Run.”"),
            [3] = ("Ash and Water",
                "They have run all night with the whole outpost, and the water has come up the road behind them. Now it stands in the lower field and will not go down again. The wells taste of salt. It is winter, and it rains where it should snow. Ysolde Fenn, the healer, goes from house to house and counts. She has done this before, in a village in the marsh, in a winter of fever. There were twelve beds and eleven bottles.\n\n"
                + "“How many today?” asks Marla.\n\n"
                + "“Nineteen,” says Ysolde. “They must boil the water, and the sea puts out every stove.”\n\n"
                + "Hale takes the Warden’s book out from under her helmet, where it has stayed dry. “First line,” she says. “Karn, to his forge in the crater.”\n\n"
                + "“There is a smith’s fire that water cannot kill,” says Marla. “I thought that it was a story.”\n\n"
                + "“We let the water in,” says Ashe. “So we fetch the fire.”\n\n"
                + "“You go in first,” says Wren. “If you burn, we know that it is hot.”\n\n"
                + "Bramble carries water up from the last clean well, four buckets at a time. He puts one down in front of Wren and one in front of Ashe. They are heavy, and it is a long way, and for an hour nobody says anything at all.",
                "Karn’s hammer slips out of his hand, and he looks at his hands as if they had just come home. “Did he send you?” he asks.\n\n"
                + "“Who?” asks Ashe.\n\n"
                + "“Never mind. It is over, and I am glad.” He moves his fingers, one after the other. “That is what it does, if you keep it. First you cannot put it down. Then it stops hurting, and you think that you are strong. And then you begin to like it. That is the worst. I was nearly there.”\n\n"
                + "Wren and Ashe think of the same person. They look at each other, for once without a knife, and look away again.\n\n"
                + "“How long do we have?” asks Ashe.\n\n"
                + "“Ask Tock, at the ford on the north road,” says Karn. “He built the king a clock for that. I made the spring.”\n\n"
                + "Somebody has to carry the ember home. Karn looks from one to the other, and then he puts it into your hands, tongs and all. “You have done this before,” he says.\n\n"
                + "“The first of five,” says Ansel, and asks for a little of it, for the lamps, against the dark evenings. The next day clean water boils in every pot of the valley. But at night bells ring under the river, louder than before, as if the sea had seen a light and were coming to look at it."),
            [4] = ("The Drowned Bells",
                "The bells have not stopped since that night. The sea comes up the river and looks for Karn’s light. Things with crowns of shell walk past the houses and call people by name, and some people go with them. The second line in the Warden’s book says: Maris, home to the bay. So Bram Oakes is building five boats, on the beach where Bramble grew up. His father’s hut still stands there. The door is open, and there is nothing inside but sand and a nail for the nets. Bramble has walked past it three times today and has not looked at it.\n\n"
                + "“Who taught you that knot?” asks Wren.\n\n"
                + "“My father,” says Bramble, and pulls it tight. “It holds.”\n\n"
                + "“And if it does not?”\n\n"
                + "Bramble thinks about it. “Then I do,” he says.\n\n"
                + "“Good. Then tie her into another boat,” says Wren, and points at Ashe with her chin.\n\n"
                + "“We can swim,” says Ashe coldly. “Can you?”\n\n"
                + "Wren does not answer. Bramble looks at her, and ties the knot a second time.",
                "A name is cast into the great bell: MARIS. When you say it, she puts down her arms and looks as if somebody had opened a window. “Oh,” she says. “It is cold.” She has stood in that water for seventy years and never felt it.\n\n"
                + "Then the sea lets go, and the storm comes. It calls Bramble with Wren’s voice, though she sits beside him. For one moment the line runs through his hands, and Wren goes under. Nobody has a line for Ashe. She throws off her armor, crest and all, and jumps. Bramble has the line again. His father’s knot holds, and so does he, all night long.\n\n"
                + "You are the first on land. You light a fire on the beach, in the middle of the rain, and you sit beside it until morning, so that they can see where the land is.\n\n"
                + "In the morning there are five boats on the beach and three people in one blanket. The light is gone from the bell, and none of you took it.\n\n"
                + "“Your soup is getting cold,” says Bramble, very quietly.\n\n"
                + "Ansel comes over the sand with dry blankets. “All three,” he says, and his knees shake, but he does not sit down. “Good. Good.” His lamp is very bright this morning.\n\n"
                + "Up on the cliff sits the black rider. He has seen who jumped last night, and for whom. He turns his horse and rides north, and he is in a hurry."),
            [5] = ("The Clock That Ran Backwards",
                "The rider was quick. For three days there has been smoke in the north, and now there is no bridge left on the road to Spiritwood and the third name in the book. The sea has gone home, and the wells are sweet again. But it is April, and Ansel lights the lamps at four. Nobody knows how much day is left. So that is your next road: to the burnt ford, where people wait with everything they own on their backs, and where Tock’s house stands, with forty clocks in the window.\n\n"
                + "Ashe’s armor lies on the bottom of the bay. So on the morning when you pack, she comes out of the tent in a blue dress that Idda has lent her. Wren has had a good hard sentence ready for days. She opens her mouth and forgets it.\n\n"
                + "“What?” asks Ashe. Without a sword belt she does not know where to put her hands.\n\n"
                + "“Nothing,” says Wren. “I thought that the tin went all the way through.”\n\n"
                + "Marla measures Ashe for a new breastplate. She looks at her string, and measures once more. “I will need more steel,” she says. Bramble looks into his soup.\n\n"
                + "“We are twenty-six,” says Ashe stiffly, though nobody has asked. Her ears are red.\n\n"
                + "“That is hardly older than me!” says Wren. She sounds as if somebody had cheated her. It is not easy to hate a person in a blue dress, but she does what she can. “I never asked you to jump,” she says.\n\n"
                + "“No,” says Ashe.\n\n"
                + "“I would have got out by myself.”\n\n"
                + "“Of course,” says Ashe, and holds out the bread.\n\n"
                + "Wren looks at it for a while. Then she takes it, and at the next fire she sits one place closer. It is Bramble’s place. He finds another one. That night he leaves the weapons where they are.\n\n"
                + "“Bad for the back,” he says.",
                "The spring breaks, and every clock in the valley stops at the same minute. Old Tock looks relieved. A king once asked him for a clock that shows when a star will set. Stars like that one never set, said Tock, and built it all the same. Then one evening the hand moved, and he locked the cellar door and has been afraid of it ever since.\n\n"
                + "“It never showed the time,” he says. “It counted down the star. That much is left.” He holds up two fingers with a gap between them. It is not a big gap.\n\n"
                + "“We need the third keeper,” says Ashe. “Thorn, the hunter.”\n\n"
                + "“He came every spring and asked if his stag might lie down now,” says Tock. “In Spiritwood. Go quickly. Somebody else has asked me, too. Very politely.”\n\n"
                + "A door opens upstairs. She was nine years old when he locked himself in. “Supper, Father,” says the old woman.\n\n"
                + "Wren holds the door for Ashe, and that is new. “You only stood at the North Gate,” she says. “That was all. Was it?”\n\n"
                + "“We stood at the North Gate,” says Ashe. It is true, and it is not enough, and she knows it.\n\n"
                + "“Good,” says Wren, and runs up the stairs, whistling."),
            [6] = ("The White Stag",
                "You went quickly, and Veyra was quicker. Around Spiritwood stand her knights, shoulder to shoulder, in black armor, and look at the road on which you come. It is May. Ansel lights the lamps at three, and behind the knights leaves fall from the trees, green ones. Nobody blinks. Over none of the helmets is there any breath.\n\n"
                + "“Are they dead?” asks Wren.\n\n"
                + "“No. Hollow,” says Ashe. “They swore with one hand on the queen’s light, and since then the armor does not come off. They still know everything. They only do not mind any more.”\n\n"
                + "“And you?”\n\n"
                + "“We stood at the end of the line,” says Ashe. She looks along the ring from one helmet to the next, as if she were looking for somebody.\n\n"
                + "“They leave a gap when they turn,” says Wren. “I can get through it.”\n\n"
                + "“Every hundred steps,” says Ashe. “We can tell you when.”\n\n"
                + "Wren looks her up and down, slowly, from the boots to the scratched star. “Then get a map,” she says.",
                "The stag kneels, and the light runs out of it like milk. Far off somebody whistles a hunter’s song. For as long as the song lasts, nothing moves in the whole wood. Then the black knights step out from between the trees, on every side, and not one of them says a word.\n\n"
                + "It takes until evening. The last who falls is the rider who brought the letter. His helmet rolls away. He has freckles, and he is hardly older than Wren. The frost melts on his lashes, and all at once there is a small white cloud in front of his mouth. He looks up at Ashe like somebody who has overslept.\n\n"
                + "“Commander,” he says. “You came back.”\n\n"
                + "“Yes, Kester,” says Ashe, and kneels down in the leaves. The small cloud does not come again.\n\n"
                + "Nobody moves.\n\n"
                + "“You were their commander?” says Wren.\n\n"
                + "Ashe does not turn round. “Yes,” she says.\n\n"
                + "“We frightened the little ones with you, in the maids’ room, at night. Go to sleep, or the commander comes!” Wren’s voice breaks. “I ate your bread. I slept on your shoulder! You only stood at the North Gate!”\n\n"
                + "“Wren,” says Ashe. “We were going to tell you.”\n\n"
                + "“You do not say my name!” Then she has the knife out, and Bramble has Wren, with both arms, off the ground. She kicks and she bites. He lets her bite.\n\n"
                + "“The last line,” she says at last, out of breath. “In that letter. What was it?”\n\n"
                + "Ashe closes the boy’s eyes before she answers. “It said: Well done, Commander. You have found my thief.”\n\n"
                + "Wren stops kicking. That is much worse.\n\n"
                + "You take off your cloak and put it over the boy.\n\n"
                + "Nobody counts at the fire that evening. Bramble collects every knife in the camp and lies down on them. Something cold falls on his hand, and then on the grass, and it is white. It is June, and it is snowing. The head start is over. He counts the knives once more, in the dark. One is missing."),
            [7] = ("Winter in June",
                "Late that night Wren kneels in the snow beside Ashe, with a knife at her throat. The fire is low. Bramble sleeps at last, and his hand has slipped off the knives. Nobody else is awake, not even you.\n\n"
                + "“Well?” says Ashe. Her eyes are open.\n\n"
                + "“How long have you been awake?”\n\n"
                + "“Since you stood up.” Her sword lies beside her hand. She does not reach for it.\n\n"
                + "“Then say something,” whispers Wren. “Say that you only did what you were told.”\n\n"
                + "“I gave the orders,” says Ashe. She speaks up into the snow, and the blade moves a little with every word. “I was sixteen when I swore to her. She had thrown the keys of the old dungeons into the moat. In two hungry years she fed the north from her own kitchen. That was my kingdom, and it was real.”\n\n"
                + "“I scrubbed its floors.”\n\n"
                + "“I know. It did not change in one day. First came a wall, against robbers. Then the North Gate was shut. Then came a list. Every order was only a little worse than the one before, and I put my name under each of them. One winter a family knocked. Nobody passes, that was the order. In the morning there were footprints, going away.”\n\n"
                + "“Where to?”\n\n"
                + "“I never asked.” For the first time her voice is not steady. “The next time somebody knocked, I opened. I told her what she had become, and she laughed and asked if I was cold. That evening three hundred of mine stood in line to swear on her light, and Kester was so proud. It was not the kingdom I had fought for any more. So I scratched off the star and ran away in the night, like a thief. And I did not wake one of them.”\n\n"
                + "The snow falls on both of them. The knife stays where it is.\n\n"
                + "“There was a stove in the maids’ room,” says Wren after a long time. “It was the only good thing in that house. I always wanted to know who put it there.”\n\n"
                + "Ashe says nothing to that.\n\n"
                + "“You should have told me. All of it.”\n\n"
                + "“Yes.”\n\n"
                + "“I could still do it.”\n\n"
                + "“Yes,” says Ashe. “I will not call anybody.”\n\n"
                + "Wren breathes in, and out. Then she pushes the knife into the snow, one finger from Ashe’s ear, and stands up.\n\n"
                + "“I have not finished with you,” she says.\n\n"
                + "In the morning it is still there. Bramble looks at the knife, and at the two of them, and at his own hand. He does not sleep for three nights. Nobody has to ask where they are going. The fourth line in the book says north. If they wait, the queen will come and fetch them, and between her and them lies only the pass, with a dead king on it.",
                "Hroth lies down again, slowly, like a man after a long day. When he was a boy he had a little brother who was afraid of the dark, and he held his hand on the stairs. When both of them were kings he said no to him, once. It was the right answer, and it cost him every summer he had. The wind drops, and the pass is open.\n\n"
                + "“That family,” says Wren. It is her question for today. “Were there children?”\n\n"
                + "“Two,” says Ashe. “The prints were small.”\n\n"
                + "You look at your own boots. Nobody sees it.\n\n"
                + "Wren nods, and pulls her scarf tighter. They look down on the other side. Everything there is black, the fields, the roads, the sky. Only the citadel is bright. There is a light in every window.\n\n"
                + "“She did that when guests came,” says Ashe. “You could see it from three valleys. Everybody was glad.”\n\n"
                + "“And now?”\n\n"
                + "“Now it means that she is looking forward to us.”"),
            [8] = ("The Black Sun",
                "Below the pass there is no more daylight, and Ansel does not put out the lamps at all. Everyone who can walk goes down toward those windows: farmers, road guards with their tin badges, forty goblins with one drum. At every mile a lantern stands beside the road, freshly filled, with a card on it. “Nearly there. V.” Wren and Ashe walk in front. Bramble does not walk between them any more. He walks behind, where he can see two backs at once.\n\n"
                + "“How do we get in?” asks Hale. “There is a wall around the whole land.”\n\n"
                + "“Through the North Gate,” says Ashe, and takes a key out of her boot.\n\n"
                + "Wren stares at it. “You kept the key?”\n\n"
                + "“We forgot to give it back,” says Ashe.\n\n"
                + "“No,” says Bramble behind them.\n\n"
                + "They walk on for a while.\n\n"
                + "“No,” says Ashe. “I did not forget.”\n\n"
                + "Behind the last bend it stands, the only way through the wall: the North Gate, two wings of black oak, as high as a mill. Over it hangs a lantern that nobody has lit for years. The wood is scratched, low down, on the outside, where people have knocked. You stop. It was taller then.\n\n"
                + "“What is it, Spark?” asks Wren.\n\n"
                + "“Nothing,” you say.",
                "Veyra smiles for as long as she is winning. Then the black sun opens, and the Hollow comes out of her: wings, and thorns, and a face of which only one half is still hers. In that half is a human eye, and it is terrified. Wren sees it, and Ashe sees it, and from then on they fight side by side. When the sun breaks, it sounds like ice on a pond. All along the wall helmets fall on the stones, and over every head there is a small white cloud. They are breathing.\n\n"
                + "What kneels on the floor is only a tired woman. Wren stands over her with a dagger. “Stop,” says Wren, to everybody and to herself.\n\n"
                + "Veyra looks at her own star on Wren’s cheek. “It was not you,” she says. “I knew that the next morning. I thought that it was funny.” She listens to her own words as if somebody else had said them. “I was found on the road, too. In the snow.”\n\n"
                + "Nobody helps her up.\n\n"
                + "Then she sees the old lamplighter, and crawls backward. “The North Gate was for him,” she says. “Only for him. The wall, the order, all of it. Every one you beat was a lock, to keep the last light from him. Father. Please.”\n\n"
                + "Ansel Wick, who was King Anselm, takes the light out of her hands and puts it into his lamp. It is the only lamp that can carry such a light, and only now do Wren and Ashe recognize it. One winter night it was taken from the queen’s room, and Wren was called a thief. The same night Ashe opened the North Gate for a freezing old man.\n\n"
                + "“You taught me to read,” says Wren.\n\n"
                + "“You were the best of them,” says Ansel to the three, and it sounds true. “One light stays on. Look after it.”\n\n"
                + "Then he is gone, and every lamp in the camp is dark."),
            [9] = ("The King’s Tower",
                "The day comes back over the citadel, gray and late, like any other morning, and nobody looks up. The lamps are dark. Only your fire is still burning. Wren, Bramble and Ashe sit at the fire, for the first time in the same row. The old man who told you all your stories was the king in them. The seals would never open for his own hand, so he lit your lamps, sat up with your sick, and waited until you had opened them for him.\n\n"
                + "“He never sat in his chair,” says Bramble.\n\n"
                + "“He asked me every night if I was warm enough,” says Wren. “I said yes. I want to take it back.”\n\n"
                + "“There is one seal left,” says Ashe. “We have to know what he wants it for.”\n\n"
                + "“And then?” asks Tobin.\n\n"
                + "“Then we are there first,” says Ashe.\n\n"
                + "Somebody knocks on the camp fence, very politely. Everybody jumps up.\n\n"
                + "“I have had enough of polite,” says Wren, and takes her knife.",
                "Behind the door stands a round table for six. Here the king ate every evening with a smith, a lady of the sea, a hunter, his old nurse, and a girl he had found in the snow. They were friends first, and keepers later. On the last evening they asked him for something, and he said: one more winter. Five plates are clean. On the sixth the soup has been dry for seventy years.\n\n"
                + "On the wall hangs a plan. The King’s Gate, it says. It is as big as a hill, and it stands on the summit, across the only path to the last seal. Once he is behind it with all five lights, nobody can ever reach him again, or the star. Beside it lies the camp’s book, in his fine hand: your planks, Marla’s iron, Idda’s silk, everything that you ever sent north for the bridges.\n\n"
                + "“There are no bridges,” says Bram Oakes. He has found his own beams on the plan, with his own pencil marks. He takes the pencil from behind his ear and lays it on the table. “My grandfather wrote that it was nearly finished. I finished it for him.”\n\n"
                + "“Here is something that he did not want,” says Wren. She can read it, because he taught her. In the margin stands one word, and the king has crossed it out three times: gold."),
            [10] = ("The Golden Morning",
                "You built the King’s Gate, all of you, plank by plank, and you never asked. Now it stands on the summit in front of the last seal.\n\n"
                + "“She shut the North Gate to keep one man out,” says Ashe. “He shuts his to keep out everybody else.”\n\n"
                + "Even if you get through, nobody can carry that light away. It burns whoever holds it, and the one lamp for it is his. But there is this one word in the margin.\n\n"
                + "“Why does a man cross out gold?” asks Marla.\n\n"
                + "“Because it carries light and does not hold it,” says Pell, and his ears go red. “And he wants to hold it.” For thirty years he read about the desert by the ends of the queen’s candles. There was a queen there who had herself covered in gold, to be the sun, and she still lies under the sand. “It is in all the books.”\n\n"
                + "“Have you ever been anywhere?” asks Wren.\n\n"
                + "“To the North Gate,” says Pell. “On the inside.”\n\n"
                + "Wren throws him a pair of boots. They are the right size. “South, then,” she says. “Before he is ready.”",
                "Wren sits down beside Neferis, because somebody has to. “The morning did not come,” she says. “I am sorry.”\n\n"
                + "The queen thinks about it. “A sun that does not set burns the field,” she says. “I was going to be careful. Was he?”\n\n"
                + "And then you all understand the old story. In a hungry winter, when children froze in their beds, a king of nineteen climbed the hill with his lamp and sang to a star. It stayed. Nobody froze for sixty years. But the star did not stay because it loved the valley. It wanted to go on, like every other star, and he held it. First he could not put it down. It has been going out ever since, and he told nobody.\n\n"
                + "“Then we do not bring it home,” says Ashe. “We let it go.”\n\n"
                + "“He will not like that,” says Bramble.\n\n"
                + "“No,” says Wren. “But he asked if I was warm.”\n\n"
                + "Neferis gives them the gold herself, as much as two camels can carry. That night they see it from the dunes: far in the north, on the summit, there is a light that was not there yesterday. He has begun without them."),
            [11] = ("The Last Seal",
                "They have walked toward that light for weeks, and now they stand under the King’s Gate. It is higher than the North Gate was, and it is made of things that you know. Marla has beaten the gold into one thin bowl. It is for the last light, so that nobody has to hold it. Behind the gate something with many heads sleeps around the seal. Tock has come up on a mule and holds two fingers in the air. There is hardly any gap between them.\n\n"
                + "“And if we are there first, what do we do with a star?” asks Tobin.\n\n"
                + "“Sing it the rest,” says Idda. As a girl she carried wool through the old court, and behind one door the king’s nurse sang his song to the end. She told nobody. A wool girl does not talk about what she hears. “I am eighty-two now. I have finished with that. But I only heard it once, and I need the words.”\n\n"
                + "Everybody waits for an order.\n\n"
                + "“No,” says Ashe. “We have had enough orders, all of us. This time I ask. Who goes?”\n\n"
                + "All hands go up, even Ghelbak’s both.",
                "Goblins, farmers, road guards and the queen’s knights go up like one army, and over all of them there is breath. Bramble holds the great rope, alone, with half a mountain on it. Idda pulls her knot. Bram Oakes knocks out the one peg that he was proudest of, and the King’s Gate opens. Ashe stands in it with her shield. “Spark first,” she says, and nobody asks her why. She once kept the North Gate shut, because somebody had ordered it. Nobody has ordered this. She holds it open until everyone is through. Wren should have been on the other side long ago. She stands in the gate and counts.\n\n"
                + "“Thirty-nine goblins, forty,” she says. “Pell. Bramble. Me.” She takes hold of a sleeve. “And Ashe.” She has never said it aloud before.\n\n"
                + "Behind them the King’s Gate falls into the snow. The last head has fallen too, and the seal cracks like ice in spring. Marla holds out the golden bowl. The king is only one step faster.\n\n"
                + "“Thank you,” says Ansel, and he means it. Then the light goes up to the throne.\n\n"
                + "The bowl is empty. But Idda kneels down at the rock, where the nurse once scratched her last verse, and reads it with her fingers. “So that is how it ends,” she says."),
            [12] = ("The Hollow Throne",
                "The golden bowl stands beside the fire, empty. Above them it is bright, day and night, and very quiet. They know what they have to do now, and nobody can sleep. So they say what they will do when the sky is free, and try to sound sure. Marla wants to make plows out of the King’s Gate. Hale has a list of all the guards whom nobody ever sent home. Ysolde wants to sleep. Bramble’s boat is finished. It has two names on it, and neither is his.\n\n"
                + "“No room for a third,” he says, when somebody asks.\n\n"
                + "“There are three oars,” says Wren.\n\n"
                + "“I had three hundred people, and I left them standing,” says Ashe into the fire. “I will not leave him sitting there.”\n\n"
                + "“One more supper,” says Tobin. “Then we go up and get him.” Nobody asks what he means by get.",
                "The crowns fall, and there is an old man in a coat that is too big, with a star in his arms. Ashe puts down the chair that Bram made for him.\n\n"
                + "“I let you in once,” she says. “I would do it again.”\n\n"
                + "He sits, for the first time in seventy years. “How did you light the fire?” he asks you. “I tried every night.”\n\n"
                + "You hold out the old flint to him. “Somebody was cold,” you say.\n\n"
                + "“It was for us,” says Bramble.\n\n"
                + "Ansel thinks about that for a long time. He only ever wanted to keep it.\n\n"
                + "Wren holds out the golden bowl. “Put it in there.”\n\n"
                + "“It will not stay in that,” says Ansel.\n\n"
                + "“No,” says Wren. “Are you warm enough?”\n\n"
                + "He laughs, and then he cries, and this time he does not say that it is the wind. They sing him the end of his song: “Go now, for the lamp burns low, go now, for the night is done.” He opens his hands. The star lies in the bowl for as long as one breath, and then it rises, and moves, like all the others.\n\n"
                + "“Tell them the sky is free again,” says Ansel.\n\n"
                + "In the morning the chair is empty, and his lamp is filled. That evening Tobin puts one bowl more on the table. A very small goblin has given Bramble a daisy. He sits down where the wind comes from and holds it as if it weighed more than the mountain. Wren counts everybody at the fire, and nobody is left out. Then she puts out the lamp and says good night. Nobody ever knew how many stars there are."),
        };

        public static readonly Dictionary<string, (string title, string text)> Quests = new()
        {
            // Act 1
            ["quest.woodcutting.first-chips"] = ("A Trail Through the Timber",
                "Under the stones of the fire lie burnt matches, very old and very many. Ashe sweeps them away. She was a knight at the North Gate, and more than that she will not say. “First a wall,” she says. Bram Oakes, the carpenter, asks the trees if they mind. Cut wood 20 times, so the camp gets walls."),
            ["quest.mining.first-vein"] = ("The First Vein",
                "Wren is twenty. She was a street thief once, and now she is the camp’s scout. A small star is burnt into her cheek, the same star as on Ashe’s armor. “Ask me about it, and I count your teeth,” she says and climbs into a hole. “It goes on!” she calls up. Marla Flint, the smith, counts her hammers and only says: “Ore.” Dig 25 times for them."),
            ["quest.act1.first-fight"] = ("Something in the Grass",
                "Something giggles in the high grass and throws a pine cone at Wren. “Stand behind us,” says Ashe. “I would rather stand behind the goblins,” says Wren. “Small ones,” says Sergeant Hale. “A good day to learn.” Take your weapon and beat 5 Goblin Scouts."),
            ["quest.fishing.cast-and-catch"] = ("Food for the Road",
                "Bramble sits by the creek, huge and full of scars. Strangers go silent and step aside. He used to fight in the pits. Now he fishes, because it hurts nobody. “Sit,” he says quietly, and makes room. When he thinks you are not listening, he says sorry to a fish. Make 25 catches, so that Tobin has something for the pot."),
            ["quest.herbalism.first-bundle"] = ("The Healer's Satchel",
                "Ysolde Fenn, the healer, counts her jars twice and gets the same bad number. Gather 20 times for her. Keep the plants whole and the roots clean."),
            ["quest.farming.first-harvest"] = ("A Plot Worth Keeping",
                "“A camp eats what it finds. A town eats what it grows,” says Tobin. Plant wheat and bring him 3. The field works while you do something else."),
            ["quest.cooking.first-supper"] = ("Supper for the Scouts",
                "Tobin the cook gives you his second best spoon, which is an honor. Cook 18 meals. Afterwards Ansel, the lamplighter, tells how a star once loved this valley so much that it stood still, until a greedy king wanted it for himself. Five keepers broke its light into five seals, and the sky went dark."),
            ["quest.act1.scout-hoods"] = ("Hoods for the Scouts",
                "Wren runs ahead of everybody, even when it rains. “It drips down my neck,” she says. “A thief should like rain,” says Ashe. “It covers the steps.” A moment later a knife sticks in the log between them. Bramble pulls it out, wipes it on his sleeve and sits down there. Sew leather hoods for the scouts, and bring cotton to line them and feathers for the pillows."),
            ["quest.smithing.first-shift"] = ("Copper for the Fence",
                "Marla wants to hang a door in the camp fence, and a door wants hinges. “Copper will do. For now.” Bring her bars, and two helmets for the people who stand beside it."),
            ["quest.act1.bows-for-the-wall"] = ("Bows for the Wall",
                "Idda, the weaver, can hardly see, but she heard steps outside the fence last night. “Iron boots,” she says. “And nobody breathing in them.” Bram Oakes bends your first bow, says nothing and hands you a better knife. The night watch needs spears and bows, and linen for the grips."),
            ["quest.act1.medics-shelf"] = ("The Medic's Shelf",
                "Ysolde expects bruises. “People who build fences get hit by people who hate fences.” Fill her shelf with potions, and put fish fillets beside them."),
            ["quest.combat.goblins-at-the-gate"] = ("Goblins at the Fence",
                "Sergeant Hale taught half the valley to hold a shield. “Now you,” she says. Then Ashe walks past, and Hale jumps to her feet. Ashe shakes her head, only a little. Hale sits down again and talks about the weather. Drive off 20 of the things that sniff around the camp. Keep a potion where you can reach it."),
            ["quest.act1.three-ways"] = ("Three Ways to Fight",
                "Hale has seen good swords fail against thick hides. Show her that you can win with a blade, a bow and a spell, and that you know how to take a blow."),
            ["quest.act1.last-stand"] = ("The Toll on the Road",
                "The five keepers went east, says Ansel, but hobgoblins have closed the only road, and their chief wants a toll nobody can pay. “Take him some soup,” says Tobin. Fight through Ghelbak’s Camp and beat Ghelbak. He roars: “Nobody passes Ghelbak for free!”"),
            // Act 2
            ["quest.act2.deep-veins"] = ("Below the Old Road",
                "The keepers went through the old mine, so you will have to. “Old shafts,” says Marla, and it sounds almost like joy. “Crooked shafts,” says Bram Oakes, and straightens the props while he complains. Dig 40 times along the road and find out which walls still hold."),
            ["quest.act2.fertile-ground"] = ("The Frontier's First Field",
                "Halfway to the mine you build an outpost, and Tobin wants a second kitchen there. “Soldiers forgive anything but a bad stew.” Bring him 10 carrots from your plots."),
            ["quest.act2.clear-the-highway"] = ("Clear the High Road",
                "Bandits stop the wagons on the way to the mine. They were guards of the king once, says Hale, and nobody ever told them that it is over. Beat 20 Bandit Scouts on the Bandit Trail."),
            ["quest.act2.palisade"] = ("Stakes and Rope",
                "Something walks around the outpost at night and tests the fence. In the morning there is frost in its footprints. “Nobody passes,” says Ashe to the guards, and then she looks as if the words taste bad. Wren knows those words. She gets up and sits down somewhere else. Bram Oakes needs birch, and Idda needs flax to twist into rope. “Tie it tight,” says Idda. “It is heavier than a wolf.”"),
            ["quest.act2.winter-coats"] = ("Coats Before the Frost",
                "The first frost came early, and the outpost has summer clothes. Wren has only her green scarf, one end longer than the other. For once she did not steal it. At night she counts aloud who is at the fire. “You have forgotten one,” says Tobin. “No,” says Wren. Ashe goes on eating. Sew hoods for both watches. Marla lends you her tools, so make the two awls yourself."),
            ["quest.act2.marsh-wings"] = ("Wings over the Marsh",
                "The road crosses the marsh, and the marsh has teeth. Hale lost two mules there. Bramble sat with the third one for an hour, until it stopped shaking. “It was tired,” he says. Beat 20 Bloodwings, so the wagons can pass before dark."),
            ["quest.act2.potions-for-the-watch"] = ("Bottles Before Battle",
                "A man comes out of the marsh at night with a lantern. “Queen Veyra gave it to me, and an hour’s head start,” he says. “She was so polite. Thank you.” He says thank you after everything, and his fingers do not open any more. Ysolde puts him beside the stove. “Twelve would be polite,” she says. “Twenty would let me sleep.” Brew small health potions for the watch. The chamomile is for him."),
            ["quest.act2.hot-meal"] = ("A Hot Meal at the Outpost",
                "Tobin came all the way out here to cook, and Ansel came for the lamps. He lights them at seven now, and he hums while he fills them: “Stay a while, the lamp is warm, stay a while, the night is long.” Idda puts down her needle. “That was not the end of it,” she says. Ashe moves over. She never has her back to the lamps."),
            ["quest.act2.dam-wolves"] = ("Wolves on the Dam",
                "The only dry way to the mine is an old dam, and it is narrow. “After you,” says Wren. “With you and your knife behind us? No,” says Ashe. Bramble takes them both by the collar and holds them over the water until they are quiet. The Marsh Wolves on the dam have watched it all and are in no hurry. Beat 15 of them."),
            ["quest.act2.stormglass-finale"] = ("The Man with the Lantern",
                "He stands in black water to his knees, and his lantern never shakes. “Go home,” he says. “I will keep the light on until everyone is through.” In his pocket is the book with every name in it, and he will not give it away. Defeat The Lantern Warden in the Sunken Mine."),
            // Act 3
            ["quest.act2.watch-bows"] = ("Eyes on the River",
                "“It is still rising,” says Bramble. He says it so quietly that nobody listens, until Ashe wakes with wet feet. Somebody has put her boots on a dry stone. Nobody asks who. Bring rods to test the depth, bows and arrows for what comes out of it, and hides against the wet."),
            ["quest.act2.road-kits"] = ("Kits for the Road",
                "Families from the lower farms stand at the camp fence with wet shoes. Before the water came black riders, they say, and asked in every house for the fire from the stove. “And we had to say thank you.” Bram Oakes has made Ansel a chair for his bad back. Ansel thanks him very much and stays on his feet. He gives Ashe the warmest blanket. She holds it out to Wren, and Wren puts it on a mule. Bring tools, potions and warm things."),
            ["quest.act2.ridge-watch"] = ("Bow and Spell on the Ridge",
                "The dry way to the crater goes over the ridge, and what lives there has learned to stay out of reach of a sword. “Then do not bring one,” says Hale. Go up with a bow, then with a spell. Enemies below level 8 do not count."),
            ["quest.act2.forge-armor"] = ("A Suit of Iron",
                "Marla hits the first iron bar of the year and nods. Copper is for hinges. Iron is for people you want back. “Hold still, Spark,” she says, and measures your head. Ansel writes down how much of it goes north. “For the bridges,” he says. Bring iron, and boots of it for the ones who stand in the water."),
            ["quest.act2.before-the-mine"] = ("Salt in the Wells",
                "Midwinter is over, and the days should grow longer. Ansel lights the lamps at six, earlier than last week. You cannot cook with salt water. Tobin tries anyway and makes a face for the children. Bring pies and cabbage, and hemp for the long ropes to the last clean well."),
            ["quest.act2.reed-lurkers"] = ("Lurkers in the Reeds",
                "Wren draws a map of the wet way to the crater and marks every place where something moved. “That one is wrong,” says Ashe. “Then go and lie down in it,” says Wren, and holds the pencil like a knife. Bramble takes it away from her. The Bog Lurkers used to live down by the sea. They look as if they were running from something. Beat 25 of them all the same."),
            ["quest.act3.ash-cloaks"] = ("Cloaks Against the Ash",
                "The book says only that Karn went to his forge. “He is left-handed, and he burns his porridge,” says Ansel. Then he has to look after a lamp. Hale leafs through the whole book, and it does not say that anywhere. Behind Karn’s door the air burns, so bring hoods, hides and staves to test the ground."),
            ["quest.act2.cave-stingers"] = ("Stones in the Dark",
                "In the Ancient Caves the lamp goes out. When it burns again, Wren has her knife in her hand, Ashe has her sword half drawn, and Bramble stands between them with both arms out. “Later,” he says. Then the big crystal beside him gets up. Beat 20 Crystal Golems."),
            ["quest.act3.kiln_king"] = ("Karn, King of Cinders",
                "He was a smith, and no king, and his hands have burned for longer than anyone remembers. “Take it,” he says, “if you can hold it. I made tongs once.” Defeat Karn in the Ashen Sanctum."),
            // Act 4
            ["quest.act2.steel-and-silk"] = ("Planks and Nails",
                "“We go to them, before they come to us,” says Ashe. Hale is on her feet before the sentence is over. Bram Oakes has never built a boat. He draws one on the table in one night, and it is right. Ansel’s list asks for more planks than five boats need. “The rest is for the bridges in the north,” he says. Bring planks, iron for the nails, hemp for the seams, and rods for Bramble."),
            ["quest.act3.crater-camp"] = ("The Names on the List",
                "Eleven people walked into the river this week. Ansel lights the lamps at five and writes them all into the camp’s book, and Wren reads the names aloud, because he has taught her to read. Ysolde sits at the bank with a rope and waits for the twelfth. Bring her potions, thyme against the smell, and supper."),
            ["quest.act3.crater-wings"] = ("Drakes over the Ash",
                "Karn’s fire is out, and what lived in its warmth is hungry. The Ash Drakes come down as far as the farms. Beat 30 of them."),
            ["quest.act3.silk-road"] = ("A Line to Hold",
                "Idda spins silk for the safety lines. “Whoever goes down there must feel that somebody holds the other end.” Bramble will hold Wren’s. Nobody offers to hold Ashe’s, and she does not ask. At night, when he thinks he is alone, Bramble practices the knot until his fingers are sore. Bring steel for the anchor, too."),
            ["quest.act3.living-ash"] = ("What Karn Left Behind",
                "In the crater the ash itself has got up and walks. “It is looking for its smith,” says Marla. Beat 35 Ash Elementals before they find the road."),
            ["quest.act3.tidal-boat"] = ("A Boat for the Tidal Court",
                "“You wore the queen’s crest,” says Wren, and touches the star on her cheek. “She did this herself, with her own hand. She smiled.” “I wore it,” says Ashe. “I am sorry.” “So were they all. What did you do up there?” Ashe takes a breath. Then Bramble points at the fifth boat. “Three oars,” he says, and the moment is over. Bring yew for the masts and boots that do not slip."),
            ["quest.act3.deep-provisions"] = ("Provisions for Deep Water",
                "Nobody dives hungry. Tobin works all night and packs a pie with each name on it. “Ansel went down to the water alone,” Wren tells you. “I think he was crying, Spark. He says it was the wind.”"),
            ["quest.act3.harpy-cliff"] = ("The Cliff Above the Bay",
                "The boats have to be carried over the cliff, and the Pyre Harpies nest there. “We go first,” says Ashe, and puts on her helmet. High up sits a rider in black. He has watched the boats for days. When the last one is over, he claps, slowly. Beat 35 harpies, before one of them drops a boat."),
            ["quest.act3.drowned_crown"] = ("The Drowned Crown",
                "She swore to guard a light, and the sea came to look at it and never left. “Is it evening?” she asks. “I am always late. Have you come to ring the bells?” Defeat The Drowned Crown in the Tidal Court."),
            // Act 5
            ["quest.act3.water-through-fire"] = ("Six Empty Chairs",
                "One thing has to be done before you leave the bay. Six families lost somebody to the sea. Marla makes a steel plate with each name on it and will not take money. She makes new armor for Ashe, too. But a fisherman has the old shoulder piece in his net, scratched crest and all, and he hands it to Wren by mistake. She weighs it in her hand. Then she gives it to Ashe. Bring what the living need: warm hoods, a hot supper, and steel for the names."),
            ["quest.act3.reef-watch"] = ("Low Tide",
                "On the last morning at the bay Bramble goes out to the reef and looks at the water. Wren sits down beside him. “I let go of the line,” he says at last. “One moment.” “I know,” says Wren. “And then you did not.” Go with them and beat 30 Bell Tower Crabs."),
            ["quest.act5.long-weave"] = ("A Hundred Ells of Silk",
                "The people at the ford have lost their houses, and the nights are long. The camp’s book asks for silk, a great deal of it, far more than they need. Idda weaves until her fingers shake. In one corner she ties a strange little knot. “Old eyes,” she says, when you ask. She is not looking at the cloth."),
            ["quest.act5.cold-ford"] = ("Cold and Wet at the Ford",
                "Two hundred people wait at the ford with wet blankets. When their village burned, a rider asked them if it was warm enough. “The queen would like to know,” he said. Ysolde moves from one to the next. “You will live. You will live. You, sit down.” Brew her the large potions, and bring rosemary for the tea."),
            ["quest.act5.black-riders"] = ("The Bridges Are Burning",
                "Veyra’s riders burn the last bridge, but before Ashe they lower their lances. “Come home, dear,” says one of them, with a woman’s voice. “They know you,” says Wren. “They know the crest,” says Ashe. A black breastplate drifts past. Marla knocks on it, and it sounds like an empty pot. “Hollow,” she says. Something in the water waits for the people at the ford. Bramble takes off his shoes and gets into the boat. Beat 35 Tide Serpents."),
            ["quest.act3.springs-and-oil"] = ("Springs, Cogs and Oil",
                "Old Tock has locked himself in with his clock and answers nobody. Upstairs lives his daughter, and she is an old woman now and wants her father back. She needs silver for the cogs, and helmets for whoever stands under the pendulum. Ansel seals her letter with his ring. She looks at the seal for a long time."),
            ["quest.act5.short-days"] = ("Lamps at Four o'Clock",
                "A storm comes down at four in the afternoon and blows out every lamp in the camp. Your fire does not even flicker, and Ashe sleeps well for the first time in weeks. “I do lamps, Spark,” says Ansel. “Fires are for young people.” Bring wood for the fire, and boar ribs and corn for everyone who sits there."),
            ["quest.act3.clock_king"] = ("The Clock That Would Not Stop",
                "“I built it with one hand that never moved,” says Old Tock, and winds himself up again. “Then it moved. Please. I cannot stop it alone.” Defeat him 3 times in The Clockmaker’s Cellar, until the spring breaks."),
            // Act 6
            ["quest.act3.hollow-lanterns"] = ("Lanterns in the Hollow",
                "No flame burns for long in Spiritwood. Idda weaves frostlace so thin that light can live in it. The frames are silver. “Hang them low,” she says. “Somebody may be walking home.”"),
            ["quest.act6.thorns"] = ("Thorns That Walk",
                "The trees at the edge of the wood have pulled up their roots. “They were good trees,” says Bram Oakes, and asks you to be quick about it. The wind from the north smells of snow. “That is the pass,” says Hale. “A king lies up there. He has had no summer for seventy years.” Beat 40 Thorn Treants."),
            ["quest.act6.goblin-guests"] = ("Guests with Green Ears",
                "Ghelbak stands at the camp fence with forty goblins, his hat in his hands. The riders have put out the last fire in their forest. “I opened the North Gate once,” says Ashe. “Let them in,” she and Wren say at the same moment, and Wren almost laughs. “We pay,” says Ghelbak, and puts a very old spoon into the bowl that waits for strangers. The goblins are afraid of Bramble. By evening the small ones sit on his boots and learn to fish. Bring pies, pike, boots and rods."),
            ["quest.act6.black-line"] = ("The Ring Around the Wood",
                "Between the black knights and the stag stand the Rangers of the White Stag, and they shoot at everyone, at you too. Every arrow lands in front of your feet. “Nobody misses that well,” says Ashe under her helmet. “Those are orders.” “How would you know?” asks Wren. Ashe has to look after a strap. Beat 40 rangers and find a way through."),
            ["quest.act3.winter-store"] = ("The Rangers' Winter Store",
                "Bram Oakes builds huts for the rangers. Ansel’s list asks for more beams than that, all of one odd length. “For the bridges in the north,” says Ansel. Bram’s grandfather went up a mountain once to build something for the king, and he never told anybody at home what it was. “Good work is good work,” says Bram. “You do not ask where it goes.” The goblins carry everything and do not drop a single log."),
            ["quest.act6.light-in-jars"] = ("Something Against the Pain",
                "Ysolde wants to help the stag, not hunt it. She boils lavender by the basket and hopes. Ansel holds the lamp for her. In the glass one small light moves by itself. “Against the dark evenings,” he says, and turns it away."),
            ["quest.act6.moonlit-herd"] = ("The Herd Without a Leader",
                "The herd of the white stag runs through the wood at night and tramples everything. “Too many feet,” says Ghelbak in his tree. “And nobody in front,” says Wren on the next branch. The branch breaks, and Ashe catches her by the scarf. “Thank you,” says Wren. It is out before she can stop it. Beat 30 Moonlit Stags."),
            ["quest.act3.antler_saint"] = ("The Hollow Hart",
                "Edmer Thorn gave his seal to a white stag, because a stag wants no throne. He played the flute for it every night until he was gone. The light has eaten it from the inside. It lowers its head and waits. Defeat The Hollow Hart in Spiritwood Hollow."),
            // Act 7
            ["quest.act3.lowland-winter"] = ("Warmth for the Lowlands",
                "It snows on the wheat, and Ansel lights the lamps at noon. You put the porridge down between Wren and Ashe and ask nothing, and Ashe looks at you a little longer than usual. “Bad joke by sky,” says Ghelbak. The lowland farms have no wood stacked and no winter coats. Send trousers of fox and frostlace, hawk hides for the roofs, and hot hawk with herbs from Tobin’s stove."),
            ["quest.act7.black-glass"] = ("Feet of Stone",
                "The road to the pass is guarded by golems of black glass. Wren has not said a word for three days. Now she asks one question. “Kester,” she says. “Who was he?” “He laughed at everything,” says Ashe. “We put him on the night watch, so that the others stayed awake.” She puts on her helmet and does not close it for a while. Beat 40 Obsidian Golems."),
            ["quest.act7.ash-road"] = ("A Road of Ash",
                "The snow on the pass is as high as a house. Bram Oakes wants to lay a road on top of it, plank by plank. He has asked Ansel about the odd beams. The old man had a good answer, and now Bram is ashamed that he asked. Bring ash, and shields against the wind."),
            ["quest.act7.fever"] = ("Ysolde Does Not Sleep",
                "Half the camp has the winter fever. The queen sends a basket of oranges with a card: “Do get well. It is no fun otherwise.” Ysolde has it too, but will not say so. “Go to bed, all of you,” says Ansel. “You too, Spark. I am awake.” He always is. And every night somebody washes the bowls of the sick, and does not mention it. Wren gets up to see who it is. It is Ashe. Brew what Ysolde needs, before she falls over."),
            ["quest.act7.last-camp"] = ("The Last Fire Before the Pass",
                "“What was she like, before?” asks Wren. That is the question for today. “She knew the names of the stable boys,” says Ashe. “She sang when she thought that nobody heard her. It was terrible.” Wren turns away, but not fast enough to hide her face. Bramble puts more wood on the fire, so that nobody has to stop. Bring bear for the pot, and hides and reed for the beds, because after this there is only ice."),
            ["quest.act7.gargoyles"] = ("Eyes on the Ridge",
                "From the ridge you can see the North Gate, the only way into Veyra’s land. “It stood open for five generations,” says Ashe. “Then came the order. It must have been meant for somebody. Nobody told us for whom, so we sent everybody away.” Around you stone heads turn. “Mind the step,” says one, in a friendly voice. “It would be such a pity.” Beat 40 Basalt Gargoyles."),
            ["quest.act3.winter_king"] = ("A Winter Without End",
                "“My brother asked me for soldiers, to guard a throne,” says the dead king under the ice. “I said no, and he took my summer. You smell of his lamps. Did he tell you his name?” Defeat Hroth, the Winter King 3 times in The Frostbound Crypt."),
            // Act 8
            ["quest.act8.marching-supper"] = ("Supper for an Army",
                "“An army marches on its stomach, and goblins have two,” says Tobin, and has never cooked so much in his life. Ansel drives the wagon with the lamps. He looks north like a man who can see his house. Bring elk, pumpkins and potions, and topaz for his lamps."),
            ["quest.act8.blackguards"] = ("The Black Guard",
                "Veyra’s own guard holds the road. They salute Ashe, then they fight, and they all shout the same thing: “Not him! Keep him out!” “Who is him?” asks Wren. “They never told us,” says Ashe, and puts on her helmet. Before every fight she says a name. “Marten. Oswin. Little Hamm.” She knows all of them. After the tenth Wren says the names with her. Beat 45 of Veyra’s Blackguards."),
            ["quest.act3.eclipse-glass"] = ("Glass Against the Dark",
                "Whoever looks at Veyra’s black sun forgets the way home. Marla grinds black glass until you can look through it. “Gold would be better,” she says. “Light goes through it and does not stick.” “They say that a queen in the desert was buried in it,” says Idda. Bram Oakes builds the frames. Bring the stone for it, tent cloth, and boots for the march."),
            ["quest.act3.three-weapons"] = ("Three Weapons for the Citadel",
                "The guards on the wall know your favorite weapon by now. “So surprise them,” says Hale, who has taught you all she knows. Enemies below level 25 do not count."),
            ["quest.act8.light-for-the-lost"] = ("Light for the Lost",
                "In the guardhouse of the North Gate all the queen’s orders hang on one nail. The newest says: Nobody passes. Wren reads back to the first. “Whoever knocks in winter is let in and fed, and nobody asks. Veyra.” Between them hangs a small bill. One stove for the maids’ room, to be paid from the commander’s wages. Wren reads it twice. She says nothing. Then she goes out and helps Ashe to plant moonpetal along the road, as a light for the scouts who are still out there."),
            ["quest.act8.wraiths"] = ("What the Dark Lets In",
                "The dead of the old war walk around the citadel. They look behind you, to where the wagon with the lamps stands. The kitchen door still sticks, and behind it one stove burns, because nobody ever took back the first order. The old housekeeper keeps it for strangers, and in the evening she counts her maids. “One too few,” she says, as she has every night. “Here,” says Wren at the door. Beat 45 Dusk Wraiths."),
            ["quest.act3.eclipse_queen"] = ("Veyra, Eclipse Queen",
                "The hall is warm, and the table is laid. “My commander and my little thief, at one table,” says Veyra. “You must be frozen. Do sit down.” On the wall hangs a picture of a young queen who throws her keys into a moat and laughs. Over the throne turns a black sun, and in its light her shadow has wings. Then she sees who stands behind you, and for one moment she forgets to smile. “He tells it well, does he not?” she says. Defeat Veyra in the Citadel of the Black Sun."),
            // Act 9
            ["quest.act9.cold-stove"] = ("Somebody Has to Light Them",
                "The stove is warm and Tobin cooks, but nobody can light the lamps. “It is only your fire now, Spark,” he says. Wren is angry at Ansel, and at everyone who misses him, and she misses him. Bring a roast and fresh snapper for everybody, trousers for the road, and sapphires, because they shine a little by themselves."),
            ["quest.act9.rift-watchers"] = ("The Blanket Is Gone",
                "Veyra’s darkness was a blanket, says Wren, who once had to make her bed. Under it he could not see the last light. Now it is off, and other things can see the valley. Beat 45 Rift Watchers in the Voidreach."),
            ["quest.act9.pell"] = ("Empty Hands",
                "The man at the camp fence is Pell, who carried Veyra’s candles for thirty years. Everybody looks at Ashe. It takes her a long time. “Let him in,” she says. Pell sees the star on Wren’s cheek. “I held the candle that night,” he says. “The queen did it with her own hand. I knew that it was not you, and I was silent.” Wren does not forgive him, but she puts down a bowl for him. Bring Pell a robe, a warm coat and supper."),
            ["quest.act9.stalkers"] = ("The Way to the Tower",
                "Pell knows a path to the king’s old tower. So does everything else in the dark. Beat 45 Void Stalkers and keep him alive. He has already been brave enough today."),
            ["quest.act3.summit-ropes"] = ("Ladders for the Tower",
                "The lower stairs are gone. “I built him his bridges,” says Bram Oakes. “I never asked where they went.” This time he signs every plank. On the lowest step Wren and Ashe talk until the fire is low, about the one winter in which they both ran down the same road, a day apart. Bram needs more redwood than ever before, and boots that grip."),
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
                "Night Drakes follow the camp from dune to dune. One of them wears a saddle with a crown on it. “He wants to know if we are well, Spark,” says Bramble. “That makes it worse.” Beat 50 of them."),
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
                "The King’s Gate is hung with your own silk. Idda touches it and smiles for the first time in weeks. “I never trusted a song without an end,” she says. “So I tied him one bad knot. Pull there.” Bring her what it takes to pull a gate down."),
            ["quest.act4.cold-stars"] = ("Where the Stars Went Quiet",
                "Once the star stood here. The Dawn Griffins still circle the empty place and let nobody pass. Bramble looks up for a long time. “They are waiting for it, too,” he says. Beat 60 of them."),
            ["quest.act4.ward-bars"] = ("Marla's Answer",
                "“My iron holds the King’s Gate up,” says Marla. “And my beams,” says Bram Oakes. “Then you know where it breaks,” says Ashe. She gives everyone a place, and she will hold the gate herself. “Yes, Commander,” says Wren, and this time it is a joke. Marla and Bram forge and saw all night. An emerald hangs in every tent, because cold light fears a green stone."),
            ["quest.act11.many-heads"] = ("How to Feed Many Heads",
                "Pell has an idea. If it eats, perhaps it does not bite. Ghelbak thinks it is the best plan he has ever heard. Tobin asks if it has allergies. Bring basilisk, emberroot and hides, enough for a guest with many mouths."),
            ["quest.act3.astral_hydra"] = ("The Astral Hydra",
                "The fifth name in the book was Orla. She was the king’s nurse, and she taught him his song. She carried her seal up here to sing the star its last verse, but this came down first. The words are still scratched into the rock. Defeat The Astral Hydra in the Starfall Nest."),
            // Act 12
            ["quest.act4.long-dark"] = ("Oil for the Long Dark",
                "Whatever sits up there drinks the strength of those who come near. Ysolde wants every one of you to carry the best she can brew. She counts the bottles only once. “It has to be enough,” she says."),
            ["quest.act12.tyrants"] = ("Crowns on the Snow",
                "The Starfall Tyrants kneel to the light on the throne. They wear crowns that you have seen before, on people you beat. “Stolen,” says Wren. “I know that when I see it.” Take them back. Beat 45 Tyrants."),
            ["quest.act12.ruby-road"] = ("A Red Line in the Snow",
                "The light on the summit is so bright that people walk in circles. Bramble lays a red line of rubies, so that everyone finds the way back. “Everyone, Spark,” he says again, and looks at the empty chair. Bring thick coats and a hot supper, too."),
            ["quest.act4.every-weapon"] = ("Every Weapon You Own",
                "Hale has nothing left to teach you. She wants to see it all once more, because it is beautiful. Ashe comes in her helmet to fight beside you, and Hale stands up. “Sit down, sergeant,” says Ashe. It has never worked yet. Somebody has painted a small green scarf over the scratched crest on her shoulder. Wren has green paint on her hands. Enemies below level 50 do not count."),
            ["quest.act4.last-supper"] = ("The Last Supper on the Ridge",
                "Tobin cooks his grandmother’s soup for six, and one bowl more. She cooked at the old court and never told him who the six were. Now he knows. This time he puts in salt. Bram Oakes has built one long table for all of you. Bring manticore, swordfish and a cloth for it."),
            ["quest.act4.sentinel-ledger"] = ("The Sentinels' Ledger",
                "Throne Sentinels built the throne, and nobody ever sent them home. They write down everyone who comes. Your names are on the first page already, in Ansel’s fine hand, and beside them he has drawn a small lamp. Beat 80 of them."),
            ["quest.act4.hollow-throne"] = ("The Hollow Throne",
                "He wears the crowns of everyone you beat for him, and there is hardly any Ansel left between them. “One more winter,” he says. “Only one more. They were so cold.” Go in alone and defeat The Hollow Sovereign. Wear a whole set of armor of level 70 or higher, and drink the Divine Health Potions from Ysolde."),
        };
    }
}
