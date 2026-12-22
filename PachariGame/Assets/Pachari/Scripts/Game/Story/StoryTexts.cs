using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// Every word of the main story in one place: how the acts begin and end, and the title and text of each quest by its id. What a
    /// quest asks for and pays stands in StoryPartOne to Three, so these texts can be changed without touching the game. The pages between the
    /// quests stand in FireScenes. *...* leans, **...** is the name of the one from whose side a part is told (BookText shows both), ### stands before a small heading.
    /// </summary>
    internal static class StoryTexts
    {
        public static readonly Dictionary<int, (string title, string opening, string ending)> Acts = new()
        {
            [1] = ("One Fire",
                "It has rained since noon, and the road south is closed. A goblin sits on it and wants a toll that nobody can pay. So eleven strangers are standing around a ring of old stones at the edge of the Greenwood, and every one of them would like to be somewhere else.\n\n"
                + "The fire does not burn. An old man has been trying for an hour. He has a small silver box full of matches, and now it is almost empty.\n\n"
                + "You kneel down in the wet grass, take your father’s flint out of your pocket, and strike. The third spark catches.\n\n"
                + "“Well,” says the old man, and shuts his little box. “Some people can do that.”\n\n"
                + "Now there is light, and they see one another. That is not always a good thing. A huge man holds out his hands to the fire. They are all scars. He sees the others looking, and puts them away again. A young woman sits down at the very edge, with one side of her face in the dark. She has a dented tin cup and no plate.\n\n"
                + "The man with flour on his sleeves passes a loaf around. He holds it out to her, and the fire flares up.\n\n"
                + "There is a small star on her cheek. Somebody has burnt it in.\n\n"
                + "The man takes his hand off the bread.\n\n"
                + "Everybody knows that star. It is on the flour sacks. What has the star on it belongs to the queen, and nobody may touch it, or feed it, or give it a bed.\n\n"
                + "“It is all right,” says the young woman. She is up already. “I was not hungry.”\n\n"
                + "“Sit down.”\n\n"
                + "It is a tall woman with a wet blanket over her armor. She breaks the bread and puts one half beside the tin cup. She looks at the cup for a moment too long.\n\n"
                + "You have heard that voice once before. It was behind a door, and you were very cold.\n\n"
                + "The young woman does not look at the bread. The blanket has slipped, and on the steel shoulder somebody has scratched something out. It had five points.\n\n"
                + "“I know what that was,” she says, and there is a knife in her hand. “Which of us did she send you for?”\n\n"
                + "“Nobody sent us.”\n\n"
                + "The huge man gets up. He sits down again exactly between the two of them, and the log groans.\n\n"
                + "“It is raining,” he says. “Tomorrow.”",
                "Ghelbak sits down in the grass and laughs until he coughs. Under the loud voice he is thin, and so is everybody behind him. Tobin looks at them for a while. Then he goes and gets the pot.\n\n"
                + "So the road is free, and that same evening they pack. Oakes ties down his planks, Ysolde her jars. “Well, then,” they say to one another. Wren was ready first. She has nothing.\n\n"
                + "You are carrying wood to the fence when a rider stops at the door, in black armor. It is cold, and his horse breathes steam. He does not.\n\n"
                + "“Good evening,” he says. He is young. “Have you seen a woman with a star on her cheek?”\n\n"
                + "Behind you somebody puts down a tin cup, very quietly.\n\n"
                + "You hardly know her. She has been rude to you for ten days. But you know what it sounds like when somebody asks at a door, and what it sounds like when it stays shut.\n\n"
                + "You shake your head.\n\n"
                + "“Thank you,” says the rider, and looks past you to the fire. “I count eleven bowls,” he says. “And ten people.”\n\n"
                + "He waits. Then he takes a board from his saddle and nails it to your fence, with four blows. A star, and three lines.\n\n"
                + "“That is for all of you now,” he says politely. “The queen gives you a head start, until the first frost. She likes it when people run.” His eyes find Ashe, who stands very straight beside the pot. “She asks if you are eating well,” he tells her, and rides away.\n\n"
                + "It takes a long time before anybody moves.\n\n"
                + "“Why did you do that?” asks Wren. She sounds as if you had taken something away from her.\n\n"
                + "You think about it. “It was cold,” you say.\n\n"
                + "“We cannot take the roads,” says Ashe. “We know where they look.”\n\n"
                + "“How do you know where they look?”\n\n"
                + "Ashe picks up the pot.\n\n"
                + "Bramble goes to Oakes’s cart, unties the planks, and begins to load them again, differently, so that there is room for eleven. Nobody says “Well, then” any more."),
            [2] = ("Under the Hill",
                "Wren walks ahead, so that nobody has to look at her.\n\n"
                + "She has done the sum. Alone she gets caught every third week. With ten people, two carts and a pot it will take three days. When she turns around, there is smoke behind them, where the ring of stones is. That was quick.\n\n"
                + "“They burn the place where we slept,” says Ashe. “Then they wait for us at the next water.”\n\n"
                + "“You know a lot,” says Wren.\n\n"
                + "“We listen well.”\n\n"
                + "So they do not go to the next water. Ashe leads them over bare rock and up a stream. She lets them rest before anybody is tired, and she never lights a fire on a hill. She is always right. It makes Wren feel sick how right she is.\n\n"
                + "On the fourth evening they stand in front of the old mine. It goes through to the other side, and horses do not go into mines. The miners’ houses are empty. The gate is half buried, and deep behind it there is a light. It does not flicker.\n\n"
                + "“Is somebody in there?” asks Ysolde.\n\n"
                + "Wren has been in already. Nobody asked her to. There is a gap beside the gate, as wide as a cat. “A man with a lantern,” she says. “He says that we must wait. It is not safe yet.”\n\n"
                + "“How long has he been waiting?” asks Oakes.\n\n"
                + "Wren thinks of the moss on the man’s shoulders. “It is cold in there,” she says. “You can see your breath. You cannot see his.”\n\n"
                + "There is one thing that she does not tell them. The gap goes on. She could be through tonight, alone. On the other side is a road that nobody watches.\n\n"
                + "At supper Bramble gives her the end of the loaf. She likes the end best. She has no idea how he knows that.",
                "The man is on his knees, and he still holds the lantern up. “Not yet,” he says. “Two are still missing.” The gate does not move, and the water is rising. It has reached Bramble’s belt.\n\n"
                + "There is the gap.\n\n"
                + "Wren is through it before anybody has said her name. Outside it is evening. There lies the road that nobody watches. It is quite easy. She has done it all her life.\n\n"
                + "She only counts because she always counts. Ten, she thinks. Ten and a pot.\n\n"
                + "“For Bramble,” she says aloud, so that there is no misunderstanding, and turns around.\n\n"
                + "Marla’s big hammer lies on the cart. The wall is the one that Oakes knocked on. She hits it where he said that nobody should touch it. At the fourth blow the stones breathe in, and then the water goes, all of it at once, down the other side and into the valley. It sounds like people clapping.\n\n"
                + "Bramble lifts the gate with his back, and they come out one after the other. Wren counts them. She gets to ten.\n\n"
                + "The man with the lantern has followed them to the gate. The water runs away around his feet. He looks at her.\n\n"
                + "“Everybody is out,” says Wren.\n\n"
                + "“The last two, also?”\n\n"
                + "She has no idea who they are. “Yes,” she says. “They are waiting for you.”\n\n"
                + "He breathes out. This time you can see it, a small white cloud. Then there is only an old coat on the stones, and something black beside it, no bigger than a plum stone.\n\n"
                + "“Go on ahead,” says Ansel. “I will put out the light.”\n\n"
                + "Bramble stands in front of Wren and drips. He looks for words for quite a while. Then he takes the end of a loaf out of his pocket. It is completely wet.\n\n"
                + "“It was on my way,” says Wren.\n\n"
                + "“Quiet,” says Hale.\n\n"
                + "Below them, in the dark, the water is still running. Now there are lights down there, too. They move about quickly, this way and that.\n\n"
                + "It is the farm. It is the only one with smoke."),
            [3] = ("The Farm",
                "The shovel is too small for Bramble. He digs all the same.\n\n"
                + "They could be gone. The roads on this side are empty, and nobody is behind them yet. “We have two days’ start,” says Ashe every morning, “and we are using it for a ditch.” Then she takes off her gloves and digs, too.\n\n"
                + "The water from the mine stands knee-deep in Joren’s field. It has taken the winter wheat and eleven hens. Joren has not said anything about that. Hild said: “You could have knocked.” Then she showed them the barn.\n\n"
                + "Wren works for three and looks at nobody. “It was my hammer,” she says once.\n\n"
                + "“It was our necks,” says Bramble.\n\n"
                + "On the second evening Hild comes out with a bowl of flour and a cloth. She does not ask. She takes Wren’s chin in her hand, as one does with a child, and turns the cheek to the lamp. She looks at it for as long as she likes. Then she dips the cloth into the flour and pats it on, until there is nothing left to see.\n\n"
                + "“There,” says Hild. “Now I have looked. And there was nothing.”\n\n"
                + "Wren keeps quite still. Bramble has never seen her do that.\n\n"
                + "He sees the sack, too, in the kitchen door. There is a star on it.\n\n"
                + "“One more night,” says Joren. “The ditch is not finished.” It is finished. Everybody can see it.\n\n"
                + "Bramble looks at Ashe. She has her gloves in her hand. She looks at the road, and then at Wren, who has flour on her nose and does not know it.\n\n"
                + "“One more night,” says Ashe.",
                "Karn sits beside his anvil, and still his left hand feels for the hammer. On the anvil lies a breastplate, half finished. Marla picks it up. She turns it to the light, first one side, then the other, and takes her time.\n\n"
                + "“It is good,” she says.\n\n"
                + "He breathes out, and it is a small white cloud, in all that heat. “You always held it too far forward,” he tells her. Then he sees Wren.\n\n"
                + "“That is my star,” he says slowly. “I made it for a ring. The day after, I went to her and asked if I could melt it down.” He looks at her cheek as he has looked at the breastplate. “She said that I should not work so much.”\n\n"
                + "He does not say anything more.\n\n"
                + "Marla puts out the fire herself. Bramble brings the water, four buckets at a time.\n\n"
                + "On the back wall hang shoulders made of wood, one pair for each knight, so that the armor fits. Under each pair stands a name. At the very top hangs one pair alone. Ashe looks up at it, only once, and then she goes and stands so that Wren cannot see it.\n\n"
                + "Bramble cannot read. He does not need to. For twenty years he has looked at people’s shoulders before the bell rang, to see what was coming. He looks at the wooden pair, and he looks at Ashe.\n\n"
                + "She looks back.\n\n"
                + "He carries the next two buckets past her and says nothing. But he takes the wooden shoulders down from the wall, and he puts them into the last of the fire.\n\n"
                + "Outside it is evening. For the first time in three winters there is no smoke over the crater. One will be able to see that from far away, also from a window in the north.\n\n"
                + "“Now she will come herself,” says Hale. “Where do we go?”\n\n"
                + "“To the sea,” says Ashe, much too quickly. “To the bay. There is a village.”\n\n"
                + "“Why there?” asks Wren. She looks at the boot.\n\n"
                + "“There are boats,” says Ashe.\n\n"
                + "Bramble puts down the buckets. He knows that village. He has never told anybody that he comes from there."),
            [4] = ("Five Boats",
                "**Bramble** sees the hut before the others do. The door is open. There is only sand inside, and a nail for the nets. He walks past it, with ten people behind him who would like to know if he has been here before.\n\n"
                + "“Once,” he says.\n\n"
                + "**Wren** pulls her scarf up over her cheek, as she does before every village. An old woman sits on an upturned boat and guts fish. She does it on a board. It is a new board, with a star on it and three lines.\n\n"
                + "“It is a good size,” says the old woman. Her name is Wenna. She looks at the scarf. “You will have to take that down, child. Nobody can eat through wool.”\n\n"
                + "**Ashe** counts. Sixty-one people. Nine are old, and two cannot walk. There is no wall, and only one road. Something in her boot presses against her ankle. She goes to find the carpenter.\n\n"
                + "“We need five boats,” she says.\n\n"
                + "“There are eleven of us,” says Oakes.\n\n"
                + "“Five. How fast can you do it?”\n\n"
                + "He looks at her for quite a while. Then he goes and asks the first tree if it minds.\n\n"
                + "**You** find the place for the fire. It is on the beach, where you can see it from the water, and there is a ring of stones there already.\n\n"
                + "It is the first warm evening of the year, and Oakes has taken off his shoes. “That is for whoever is still out,” says Wenna. “It has not gone out for forty years.” She thinks about it. “Once. It rained.”\n\n"
                + "You put wood on. That night somebody with very heavy steps gets up and puts more on, and tries to do it quietly. You keep your eyes shut.\n\n"
                + "It is the first night since the farm in which everybody sleeps.",
                "**Bramble** ships his oars in the middle of the bay, while the waves come in from two sides.\n\n"
                + "“What are you doing?” shouts Oakes.\n\n"
                + "“Waiting,” says Bramble. He holds out his hand over the water. “Get in,” he says. “There is room.”\n\n"
                + "A hand comes up and takes hold of the boat. It holds on for a moment, like somebody who has got there after all. Then the bay lets go of everything that it has held for three years, all at once.\n\n"
                + "**Wren** lies down on the water like on a bed that belongs to somebody else. It works. She even has time to be proud of it. Then the bed is gone, and it is as black as the cistern, and the line runs, and runs, and nobody is holding it.\n\n"
                + "**Ashe** has no line. She opens her buckles from the top down, as one learns it. The breastplate goes over the side, and the shoulder with the scratched star. Then she jumps.\n\n"
                + "**You** are the first on land. You put everything on the fire that burns, oars, too. You stand beside it until morning, so that they can see where the beach is.\n\n"
                + "They come in one after the other. Four of the boats are only wood now. Bramble has the end of a line around his hand, and it has gone through the glove. At the other end, in one blanket, sit two people with blue lips.\n\n"
                + "“Ashe,” says Wren.\n\n"
                + "It is the first time. Ashe turns her head very slowly. “What?”\n\n"
                + "“Nothing. I only wanted to see if it works.”\n\n"
                + "One boat still floats. Oakes knocks on it from all sides. “Twelve,” he says. “Fifteen, if nobody breathes in.”\n\n"
                + "Everybody looks at Wren, and she looks at the boat. On the other side of the water nobody has ever seen a board with a star.\n\n"
                + "“The old ones,” she says. “And the ones who cannot run.”\n\n"
                + "So Wenna sits down in the bow, with her fish knife in her lap. “Tam,” she says to Bramble, very quietly. “Your father’s knot.”\n\n"
                + "“It held,” says Bramble. He pushes the boat out until the water is up to his chest. He does not say what did not hold.\n\n"
                + "The others go up into the hills, with cork on their cheeks. Up on the cliff the rider turns his horse. He has seen who jumped last night, and for whom.\n\n"
                + "“Now there is only the ford,” says Ashe."),
            [5] = ("The Crossroads",
                "Ashe has not been without armor for ten years. She still walks as if she had it on. It is so hot that the tar runs out of the planks.\n\n"
                + "“Ashe,” says Wren beside her. “Stone.”\n\n"
                + "Ashe steps over it.\n\n"
                + "“Ashe. Puddle.”\n\n"
                + "She has been doing that since the storm. A word that one does not use gets rusty, she says. They are carrying what is left of four boats up the beach, so that something at least can be burned.\n\n"
                + "Then they hear it, far away, over the hills: a clock. It strikes once, very low. On the path a man with a cow stops and looks at the ground until it is quiet again.\n\n"
                + "“What was that?” asks Tobin.\n\n"
                + "“Somebody’s hour is over,” says the man. “She gives them an hour’s head start. Old Tock counts it, down at the ford. When it strikes, the riders get on their horses.” He pulls at the rope, and the cow goes on. “It strikes nearly every day now.”\n\n"
                + "They need four minutes, thinks Ashe. Four minutes from the bell to the gate, if the horses have been fed. It used to be seven. Somebody had practiced it with them, the whole winter, until it was four.\n\n"
                + "The knot on the third bundle was loose. She ties it again. Then the one on the fourth, which was not loose.\n\n"
                + "“We have to go over that ford,” says Hale. She has come up close. “There is no other. Where would you wait for us?”\n\n"
                + "“On the right, among the trees,” says Ashe. “At night. When everybody is in the water.”\n\n"
                + "“Yes,” says Hale. “I was afraid so.”\n\n"
                + "In the evening Wren puts her blanket down beside Ashe’s. It is because of the wind, she says. There is no wind.\n\n"
                + "Ashe lies awake for a long time and keeps still, so that nothing changes.",
                "The spring breaks, and it is so quiet that everybody in the cellar can hear the river. Old Tock looks at the pendulum. Then he looks at the door.\n\n"
                + "“Supper, Father,” says the young woman there.\n\n"
                + "He gets up. He has to look up to her a little. “You have grown,” he says, astonished. “When was that?”\n\n"
                + "She catches him. She is strong enough for it.\n\n"
                + "“Now,” says Ashe to the others. “While nobody counts.”\n\n"
                + "They take the two hundred across in the dark, with ropes, one hand on the shoulder in front. The water is up to Tobin’s chest. He carries the pot on his head. They have half of them over when there is a whistle in the trees on the right, three notes, the last one a little too high.\n\n"
                + "Ashe knows that whistle. She taught it to him.\n\n"
                + "They come out exactly where she would have come out. Kester rides in front. Beside him rides a boy of nineteen without a helmet. He is beaming, and he waves to her. He has brought her somebody whom she was sure to be glad to see.\n\n"
                + "“Four minutes?” asks Hale.\n\n"
                + "“Three,” says Ashe. “He has got better.”\n\n"
                + "Hale looks at the people in the water, and at the narrow place where the bank begins. She takes a shield from the cart. Then she takes you by the sleeve and pulls you aside.\n\n"
                + "“Listen, Spark. What I told you last night, on the watch. The cellar, the three men in the yard, the page on the stairs. Her cup.”\n\n"
                + "You nod.\n\n"
                + "“If I cannot do it, you tell her. She will never do it herself. She will only tell the bad half.” Hale lets go of your sleeve. “Three minutes,” she says loudly to nobody. “That is nothing with a bad knee.”\n\n"
                + "“Sergeant,” says Ashe.\n\n"
                + "“Go, Com...” says Hale, and does not cough. “Go.”\n\n"
                + "From the other bank you can see her for quite a long time. She stands where there is room for one, and she shouts at them as she shouts at recruits. The last child is across. Then you cannot hear her any more. They put her on a horse. She is sitting very straight.\n\n"
                + "“They were waiting for us,” says Wren. She is dripping and shaking. “How did they know? *Ashe.* How did they know that?”\n\n"
                + "Ashe looks across the water at a boy who has stopped waving.\n\n"
                + "“We do not know,” she says.\n\n"
                + "It is the first lie since the storm. The ones before that were easier.\n\n"
                + "Tobin sets down the pot. He looks into it, and then across the river. He puts the lid on, and does not wash it."),
            [6] = ("Commander",
                "You carry two things into the wood, and neither of them weighs anything.\n\n"
                + "One is a tin badge. The other one is a sentence. *You tell her. She will never do it herself.* You have tried it out on the way, in front of the mules. It always comes out wrong.\n\n"
                + "There is no path in Spiritwood. After an hour Bramble walks into the same tree for the second time.\n\n"
                + "“Toll!” says the tree.\n\n"
                + "Something slides down the trunk, with a hat, and with a very old spoon behind its ear. There is more laughter overhead than there are birds.\n\n"
                + "“Ghelbak,” says Tobin. “We have nothing.”\n\n"
                + "“I know,” says Ghelbak. He counts you, and gets to a different number each time. “Black riders on the road. Ask for ten. They pay for each one. Good money.” He takes the spoon from behind his ear and looks at it from all sides. Forty goblins sit in the branches and hold their breath.\n\n"
                + "“You could have a new spoon for that,” says Wren.\n\n"
                + "“Do not like new spoons,” says Ghelbak.\n\n"
                + "So the goblins take you where nobody has ever come of his own free will, through a stream, under a fallen oak, and three times around a rock, only to be on the safe side. There is a clearing. There are leaves on the ground, all of them yellow. For the first time in a year, Ashe does not say at once where the way out is.\n\n"
                + "“Nobody finds that,” says Ghelbak.\n\n"
                + "Ansel looks up into the thick branches. “It is very dark here,” he says. “Is it not?”\n\n"
                + "That evening Wren sits down beside you. “You have something,” she says. “You have been putting wood on for an hour, and it is burning quite well.”\n\n"
                + "You put wood on.\n\n"
                + "“All right,” says Wren. “Nobody asks.” But she stays there, shoulder to shoulder, until the fire is low.",
                "He fights like Ashe. He does everything that she does, only half a breath sooner. You have brought him to his knees, and he has got up again, as if nothing hurt. Now it is evening, and Ashe lies on the ground, and his boot is on her sword.\n\n"
                + "“Come home,” says Kester. His face is calm. “Please.”\n\n"
                + "She looks up at him. She has a hand free. You have seen what she can do with one hand. She does not do it.\n\n"
                + "He lifts his arm.\n\n"
                + "There is a gap there, as wide as a hand. Somebody showed it to Wren, on a spoon.\n\n"
                + "She does not make a sound. She is simply there, and then her knife is not in her hand any more.\n\n"
                + "Kester sits down in the leaves, very much astonished. The helmet rolls away. He has freckles, and he is hardly older than Wren. The frost on his lashes melts. He looks past her, at Ashe, like somebody who has overslept.\n\n"
                + "“Commander,” he says. “You came back.”\n\n"
                + "You can see his breath, a small white cloud. No second one comes. Something black rolls out into the leaves.\n\n"
                + "“Yes, Kester,” says Ashe.\n\n"
                + "It is quiet. A leaf falls, and then another one.\n\n"
                + "“What did he call you?” asks Wren.\n\n"
                + "Ashe closes his eyes. It takes her a long time. Then she turns around. “Commander,” she says.\n\n"
                + "Wren laughs. It is quite a small laugh. “No,” she says. “The commander was much taller.”\n\n"
                + "Nobody says anything.\n\n"
                + "“The commander had a voice like...” She stops. She looks at Ashe’s mouth. You can see how she puts the helmet on her. “Say it,” says Wren.\n\n"
                + "“Wren.”\n\n"
                + "“Say it!”\n\n"
                + "“Put her out,” says Ashe. You can hardly hear it. “Out of the kingdom, with nothing.”\n\n"
                + "Wren takes a step back. There is blood on her hand, and she looks at it. “I killed him,” she says. “He was going to take you home, and I killed him. For you.”\n\n"
                + "Then Bramble is standing between them. He always stands there. Wren looks up into his face, and she sees it.\n\n"
                + "“You knew,” she says.\n\n"
                + "He opens his mouth. Nothing comes.\n\n"
                + "And she turns around to you.\n\n"
                + "“I told you about it,” says Wren. “In front of the mine. In the dark. I have never told anybody.” She is speaking softly. “And you lay there beside me, and you knew who that was.”\n\n"
                + "You look at the ground. Then you look at her, because you owe her that.\n\n"
                + "She nods, like somebody whose sum has come out right. She bends down and wipes her knife on the leaves, first one side and then the other. She unties the scarf from Ashe’s arm, where it has got caught, and she is careful not to touch her.\n\n"
                + "Bramble digs. You put your coat over the boy. Ashe goes to his horse. Under the saddle lies a blanket, folded very small. She knows it. She lays it over his knees, and she puts the whistle into his hand.\n\n"
                + "Nobody counts that evening. Nobody says where anybody should sit. When it is dark, something cold falls on your hand. It is the first snow.\n\n"
                + "Bramble collects all the knives in the camp and lies down on them. Later, in the dark, he counts them.\n\n"
                + "One is missing."),
            [7] = ("The Knife",
                "Late that night Wren kneels in the snow beside Ashe, with a knife at her throat. The fire is low. Bramble sleeps at last, and his hand has slipped off the knives. Nobody else is awake, not even you.\n\n"
                + "“Well?” says Ashe. Her eyes are open.\n\n"
                + "“How long have you been awake?”\n\n"
                + "“Since you stood up.” Her sword lies beside her hand. She does not reach for it.\n\n"
                + "“Then say something,” whispers Wren. “Say that you only did what you were told.”\n\n"
                + "“I gave the orders,” says Ashe. She speaks up into the snow, and the blade moves a little with every word. “I was sixteen when I swore to her. She had thrown the keys of the old dungeons into the moat. In two hungry years she fed the north from her own kitchen. That was my kingdom, and it was real.”\n\n"
                + "“I scrubbed its floors.”\n\n"
                + "“I know. It did not change in one day. First came a wall, against robbers. Then the North Gate was shut. Then came a list. Every order was only a little worse than the one before, and I put my name under each of them. One winter a family knocked. Nobody passes, that was the order. In the morning there were footprints, going away.”\n\n"
                + "“Where to?”\n\n"
                + "“I never asked.” For the first time her voice is not steady. “Since yesterday I know it. One of them is lying over there, on the other side of the fire.”\n\n"
                + "Wren does not look around. But the blade stands still.\n\n"
                + "“And me?” she says. “Did you know that I was down there?”\n\n"
                + "“I heard laughter under the floor. I went down. You were lying on the stones, and you did not move.”\n\n"
                + "“You *saw* me.”\n\n"
                + "“Yes.”\n\n"
                + "“And then?”\n\n"
                + "“Then I went up again,” says Ashe.\n\n"
                + "It is so quiet that the snow makes a sound on the leaves.\n\n"
                + "“I had to say thank you to you,” says Wren.\n\n"
                + "“I know. I stood there.”\n\n"
                + "“You let me say it.”\n\n"
                + "“Yes.”\n\n"
                + "Wren has to change her grip on the knife. Her hand is wet. “He only wanted to take you home,” she says. “That boy. He said please. And I...”\n\n"
                + "“I taught him to lift his arm like that,” says Ashe. “And I showed you the gap. That was not you, Wren. Both of that was me.”\n\n"
                + "The snow falls on both of them. The knife stays where it is.\n\n"
                + "“There was a stove in the maids’ room,” says Wren after a long time. “It was the only good thing in that house. I always wanted to know who put it there.”\n\n"
                + "Ashe says nothing to that.\n\n"
                + "“You should have told me. All of it.”\n\n"
                + "“Yes.”\n\n"
                + "“I could still do it.”\n\n"
                + "“Yes,” says Ashe. “I will not call anybody.”\n\n"
                + "Wren breathes in, and out. Then she pushes the knife into the snow, one finger from Ashe’s ear, and stands up.\n\n"
                + "“I have not finished with you,” she says.",
                "He is on his knees for the third time, and still he spreads out his arms, from one wall of rock to the other. “Nobody,” he says. There is no cloud in front of his mouth. “They are asleep down there. They have children.”\n\n"
                + "Bramble lifts his fist and lets it drop again.\n\n"
                + "Wren climbs past the two of them to the place where you can look down on the far side. There lies his valley, white and blue in the evening, and she begins to count, because she always counts.\n\n"
                + "“Forty-three,” she says.\n\n"
                + "The king turns his head.\n\n"
                + "“Chimneys,” says Wren. “All of them are smoking.” She sniffs. “Cabbage, I think.”\n\n"
                + "He tries to get up, and he cannot. So Bramble picks him up, as one picks up a child, and carries him the few steps. He is light. He is almost only ice.\n\n"
                + "Hroth looks down for a long time. His lips move. He is counting them himself.\n\n"
                + "“Forty-four,” he says. “My sister’s house. Behind the hill.” He shuts his eyes and sniffs, too. “She burns everything.” He does not open them again.\n\n"
                + "They lay him where he can see it.\n\n"
                + "Then they look north. It is dark there already, the fields, the roads, the woods. Only the castle is bright. There is a light in every window.\n\n"
                + "“She did that when guests came,” says Ashe. “One could see it from three valleys. Everybody was glad.”\n\n"
                + "“And now?” asks Tobin.\n\n"
                + "“Now it means that she is looking forward to us.”\n\n"
                + "Ansel stands a little to one side with his hat in his hands. The light falls on his face, and he looks like a man who sees his own house.\n\n"
                + "“There is a side door,” he says. “By the kitchen. I still know the way.”\n\n"
                + "Wren stands beside you. She looks at the wall, and at the small dark place in it. “Which of the two were you?” she asks. “The bigger one or the smaller one?”\n\n"
                + "“The smaller one,” you say.\n\n"
                + "She thinks about that. Then she winds the long end of her green scarf around your neck. It is still warm.\n\n"
                + "“Come on, Spark,” says Wren."),
            [8] = ("Are You Warm Enough?",
                "At every mile a lantern stands beside the road down to the castle, freshly filled, with a card on it. “Nearly there. V.” Tobin puts them out, one after the other. “A waste of oil,” he says. His hands shake.\n\n"
                + "Wren walks beside Ashe. It does not mean anything. It is only easier to ask from there.\n\n"
                + "Behind the last bend stands the North Gate, two wings of black oak, as high as a mill. Over it hangs a lantern that nobody has lit for years. The wood is scratched, low down, on the outside, where people have knocked.\n\n"
                + "You stop.\n\n"
                + "Wren has never seen you like that. You do not look up at the gate, as the others do. You look at the scratches.\n\n"
                + "“It was taller,” you say.\n\n"
                + "There is a small door for the guard beside it. Ashe feels along the top of the frame. The key is still lying there. “Wait,” she says, and goes in, and shuts the door behind her.\n\n"
                + "It is quiet for a long time.\n\n"
                + "“What is she doing?” asks Oakes.\n\n"
                + "Wren looks at you, and at the gate, and then she understands it before all the others.\n\n"
                + "“Knock,” she says.\n\n"
                + "You shake your head.\n\n"
                + "“Spark,” says Wren. “Knock.”\n\n"
                + "You lift your hand. It takes a long time until it gets there. It is not a loud knock. Three times, low down, where the scratches are.\n\n"
                + "Then you hear a bolt, on the other side, and a second one, and somebody who is pulling at something much too heavy for one person. Snow falls down from above. The big wings groan, and then they open, both of them, as wide as they go, for the first time since that winter.\n\n"
                + "In the middle stands Ashe with a lantern. She is out of breath.\n\n"
                + "“Come in,” she says. “It is cold.”\n\n"
                + "Nobody else goes first. Everybody has understood that much. You walk through, and you do not look to the right or to the left.\n\n"
                + "Wren sees that Ashe is looking at your boots, and at the tracks that they make, going in.\n\n"
                + "She turns her head away quickly. She does not want to like this woman again. Nobody has asked her about it.",
                "He is on his knees, and he still wants to get to Wren.\n\n"
                + "He has torn down a curtain. He holds it out to her with both hands, as one holds a blanket for a child, and it is burning from one end to the other.\n\n"
                + "“Are you warm enough?” he asks.\n\n"
                + "“Get back!” shouts Bramble. Ashe has lifted her sword.\n\n"
                + "Wren goes toward him. It is so hot that she has to shut one eye. She has asked herself all this time what she would say to him, since the moment when he took off his hat. She had a great deal. She had a whole list.\n\n"
                + "He looks at her. There is somebody in there. He is waiting for the answer.\n\n"
                + "“Yes,” says Wren. “I am warm enough.”\n\n"
                + "“Really?”\n\n"
                + "“Yes, Ansel. You can go to bed.”\n\n"
                + "He breathes out. It is a big white cloud, in all that heat. The curtain falls on the stones and goes out, and beside it lies an old man in a coat that is much too big. Something black rolls under the table.\n\n"
                + "Nobody cries. Wren kneels down and buttons up his coat, because it is open, and in the pocket there is something hard. It is the silver matchbox. She has seen it every evening for a year. She opens it. In the lid, on the gold, stands the crooked V, and after it, much fainter, stand four more letters. When she learned the first one, she did not see that there were others.\n\n"
                + "*VEYRA*, reads Wren.\n\n"
                + "“It was in the small chest, in her room,” she says. “He took it out again, and then they came for me. *That* is what I stole.”\n\n"
                + "She sits there and holds it in her lap. “I told him to do it,” she says. “Last night. I said: whatever she has done.”\n\n"
                + "You fetch the black thing out from under the table, with the fire tongs, and she lets you put it into the box.\n\n"
                + "At the head of the table a chair has been pushed in, neatly. The queen has not stayed until the end. Hale is gone, too. Only the chain still swings. On the queen’s plate lies a card.\n\n"
                + "*Now I’m alone. So I’ll begin at the top.*\n\n"
                + "They carry him out themselves. Bramble digs. Oakes makes a board out of the chair, and Wren writes the name on it, all five letters. In the evening they sit around a fire in the castle yard, and it gets dark, and it gets darker, and it takes a while before anybody notices what is wrong.\n\n"
                + "Nobody has lit the lamp."),
            [9] = ("Who Lights the Lamp?",
                "Bramble sits where the wind comes from. It is dark, and nobody does anything about it. The lamp stands on the ground in the middle, and everybody looks at it as if it had said something.\n\n"
                + "“When did you see it?” asks Ysolde.\n\n"
                + "“What?” asks Tobin.\n\n"
                + "“With her. That something was wrong.”\n\n"
                + "It takes a while.\n\n"
                + "“She drank tea,” says Ysolde. “My teacher had already closed the curtains. I was sixteen. I wrote down that the patient was well.”\n\n"
                + "“I sold her nails,” says Marla. “Then more nails. Then locks.”\n\n"
                + "“She used to touch the wool,” says Idda. “She always came down and put her hand into it. When she ordered the black cloaks, she stood in the door.”\n\n"
                + "“My father wrote that she was so patient with him,” says Oakes. He does not go on.\n\n"
                + "“She stopped saying good morning,” says Wren. “I was fifteen. It was a Tuesday. We all noticed it, in the maids’ room. We put on thicker stockings, so that she would not hear us.” She shrugs. “We thought that all of you up there knew it, too.”\n\n"
                + "Ashe has a cup in her hand. She has not drunk from it.\n\n"
                + "“In the cellar,” she says. “That was when I saw it.”\n\n"
                + "“That was two years later,” says Wren.\n\n"
                + "“Yes.”\n\n"
                + "“Two years!”\n\n"
                + "“I was away,” says Ashe. “I was winning.”\n\n"
                + "The wind turns, and Bramble turns with it. He has heard somebody ask something, in a low voice, and everybody has gone quiet. It takes him a moment to notice that he said it.\n\n"
                + "“And what did you do?” he has asked.\n\n"
                + "Nobody answers. It is a good question. He has one of those himself, at every well.\n\n"
                + "Then there is a knock on the open gate, very polite, and everybody jumps up.",
                "The king has sat down against the door, and his crown is crooked. There is no cloud in front of his mouth. “I cannot hear it,” he says. “She was holding my hand. She said something, the whole time, and I was so tired.”\n\n"
                + "Pell takes off his cap. “I stood beside the bed, Majesty,” he says. “With the candle. She said: Stay. Night after night. It was only that.”\n\n"
                + "“Oh,” says the king. “Only that.” He takes off the crown and puts it down beside him, like a cap that one does not need indoors. “I would have liked to,” he says.\n\n"
                + "Behind the door there is Ansel’s table, and everything on it is in order. The last sheet has no address. Wren reads it aloud. *I found it in the mine. It keeps them alive for the last thing that they wanted, and nothing else is left of them. It lets go when they have it. But she wanted me never to leave her, and that is never finished. Only gold holds it. Never touch it with the bare hand: it takes hold of whatever you are missing. I have not been able to.*\n\n"
                + "“Gold,” says Marla. “A lot of it.”\n\n"
                + "They see it from the last ladder. There is no smoke over the camp.\n\n"
                + "The loom is still moving a little, because of the wind. Idda has laid her head on her arm, as if she were tired. On the cloth all of them can be seen, eleven people around a fire. Two do not have a face yet.\n\n"
                + "In the snow there are tracks, light ones, small ones. They go to the east.\n\n"
                + "“She sent her the wrong way,” says Ysolde. She has to say it twice.\n\n"
                + "Bramble digs. He says the names while he does it, aloud this time, one for each shovel, and Hild, and Joren, and Ansel. Then: “Idda.” He lifts the shovel again. He opens his mouth, and nothing comes, and he stands there with the shovel in the air. It begins at his hands. Then all of him shakes, all that there is of him, and he makes a sound that nobody has ever heard.\n\n"
                + "Somebody has him by the left arm. Somebody has him by the right one. They are much too small for it, both of them. They hold on to him all the same.\n\n"
                + "“Salt,” says Bramble. “They called him Salt. He wanted it on everything. He got up again and again. *Once more,* he said. I broke his leg.”\n\n"
                + "The pot falls into the snow.\n\n"
                + "“His ear,” says Tobin. “The left one.”\n\n"
                + "“A piece was missing.”\n\n"
                + "“That was a dog,” says Tobin. “He was six.” He comes up to Bramble. He is half as wide. Everybody holds their breath. “And then?”\n\n"
                + "“I carried him. Until it got light. Until I found a healer.”\n\n"
                + "Tobin nods. He goes on nodding. Then he picks up the pot, and fills a bowl out of what is left in it, and he takes the salt, a whole handful, and another one. He holds it out to him with both hands, and the tears are running down into his collar.\n\n"
                + "“Eat,” says Tobin.\n\n"
                + "It must taste terrible. Bramble eats all of it. Wren and Ashe have not let go of him yet. Across his back they are holding each other’s sleeves, too, and neither of them has noticed."),
            [10] = ("The Gold",
                "The last house before the desert has a red door, and you can smell the bread half a mile away.\n\n"
                + "Tobin has been walking faster and faster since the morning. Now, thirty steps before the door, he stops. “You go,” he says to you. “I have forgotten how one does it.”\n\n"
                + "You knock. It has become easier.\n\n"
                + "A man opens, with flour up to his elbows and a bad leg. A piece of his left ear is missing. He looks at you, and then at Wren, and at the star. There is a board on his wall, too. He reads it, as if to make sure. Then he limps to the shelf and begins to count out loaves.\n\n"
                + "“That is eleven,” says Wren. “There are ten of us.”\n\n"
                + "“I can count,” says the baker. “Somebody always comes later.”\n\n"
                + "Then he sees who is standing behind her.\n\n"
                + "It gets very quiet in the shop. Bramble has taken off his cap. He turns it round in his hands, once, and once again. His mouth moves, but there is nothing in it.\n\n"
                + "“Once more?” says the baker slowly.\n\n"
                + "Bramble shakes his head.\n\n"
                + "“It hurts when it rains,” says the baker. “It never rains here. That is why I live here.” He holds the first loaf out to him, over the counter. “You carried me the whole night and did not say one word. I have always wanted to know what you are called.”\n\n"
                + "“Tam,” says Bramble.\n\n"
                + "You have never heard him say that to anybody.\n\n"
                + "The door opens a second time. Tobin stands there, with the black pot under his arm, as if he had only been out for water. His eyes are red. “It does need salt,” he says. “The soup. I have thought about it.”\n\n"
                + "Perrin looks at him from top to bottom.\n\n"
                + "“And for that,” he says, “you needed ten years?”\n\n"
                + "“I wrote you a letter,” says Tobin, and holds it out to him. It has only three words. Perrin reads them for a long time.\n\n"
                + "You go outside, because the shop is small. You leave the door open.",
                "Neferis sits on the steps of her own grave, very upright. One of her hands is shaking. She holds it tight with the other one.\n\n"
                + "“I beg your pardon,” she says. “That was not I. Or it was. One never quite knows, that is the difficulty.”\n\n"
                + "“What did you do?” asks Ashe. “When you noticed it?”\n\n"
                + "“I had a girl beaten. She had broken a jug. It did me good.” Neferis says it as one gives a date. “I ordered all this the same evening. It is not hard, if one does it the same evening.”\n\n"
                + "Ashe looks at the floor.\n\n"
                + "“We need the gold,” says Marla. “All of it.”\n\n"
                + "“For another one?”\n\n"
                + "“Yes.”\n\n"
                + "“Then there will be nothing left that holds me.” Her hand has got loose. It is moving toward Pell’s throat, slowly, and she fetches it back, as if she were ashamed of it. “Take it,” says Neferis. “Quickly. And then you shut the door. There is a good one, of stone.”\n\n"
                + "She looks from one to the next. She stops at you.\n\n"
                + "“You have not said anything yet,” she says. “You will do it. And you will not open it, whatever I say. I shall say please.”\n\n"
                + "You have not shut a door since that night.\n\n"
                + "It is heavy. Nobody helps you. It is not that sort of door.\n\n"
                + "At first it is quiet. Then somebody knocks, three times, low down.\n\n"
                + "“Please,” says the voice. “I have changed my mind. It is so dark in here.”\n\n"
                + "You put both hands on the stone.\n\n"
                + "“Is somebody there? I can hear you. Please. It is cold.”\n\n"
                + "You know how that sounds. You know it from the other side.\n\n"
                + "Ashe steps up beside you. She is as white as chalk. She does not tell you that you are doing the right thing. She only puts her hand on the stone, beside yours, and leaves it there.\n\n"
                + "It takes until evening.\n\n"
                + "“Is it still shut?” asks the voice then. It is another voice.\n\n"
                + "“Yes,” you say.\n\n"
                + "“That is good,” says Neferis. You can hear her breathe out. Something small falls on the other side and rolls away.\n\n"
                + "You stay there a while longer. “I did not stand there so long,” says Ashe. “That time.”\n\n"
                + "Three days later you see the red door from afar. It is open. The dough is still rising in the bowl. All the chairs have been pushed in neatly, and on the counter lies a card.\n\n"
                + "*What a lovely idea, that lamp. I’ve fetched everybody whom you love. We’re having supper on the summit. Do come. V.*\n\n"
                + "Tobin sits down on the floor, behind the counter, with the pot in his lap."),
            [11] = ("The Gate",
                "A table stands beside the road to the summit, in the middle of the snow. It is laid. The soup is still warm, and in front of every plate stands a card with a name. *Tobin. Marla. The old gentleman.* Ashe’s chair has armrests.\n\n"
                + "Two miles farther up stands the next one. Fish, this time. The candles have not even burned down.\n\n"
                + "They walk past it without a word. Then you hear it, from behind, a quiet and very thorough noise. Forty goblins have gone from place to place, and there is nothing left on the first table, not even the cards.\n\n"
                + "“Not poisoned,” says Ghelbak after the third plate. “Needs salt.”\n\n"
                + "Tobin laughs until he has to hold on to the cart. It does all of them good. Then he stops very suddenly, because he has thought of who used to say that.\n\n"
                + "Toward evening they see the gate.\n\n"
                + "Ashe knows gates. Her family kept one for five generations. This one is as big as a hill, it stands across the whole summit, and something is wrong with it. It takes her a moment. She has never seen that before.\n\n"
                + "“The bolts are on the outside,” she says.\n\n"
                + "It is not there to keep anybody out.\n\n"
                + "Oakes has gone up to it. He strokes the beams with his hand, one after the other. All of them are of one odd length. “That is my maple,” he says. “From the wood. That is the ash from the pass. And that...” His father takes him by the sleeve. “It has turned out very fine,” says the old man. He is crying.\n\n"
                + "And now you can hear them, on the other side, a good many voices. They are singing. It is a song for somebody’s birthday, and they get stuck in the same place every time, and begin again from the start.\n\n"
                + "“She makes them do that,” says Pell. “As long as they sing, nobody can leave the table.”\n\n"
                + "Ashe looks at her own hands. She has commanded three hundred people. She has always known what one does with a gate.\n\n"
                + "“Tell me what I am to do,” she says to the others.\n\n"
                + "That is new. Everybody begins to talk at once.",
                "The nine heads lie side by side in the snow. “We have to tell you something, Majesty,” says the one with the beard, all by itself, very clearly. “It cannot go on like this.” There is a small white cloud, and then eight others, one after the other, each a little different.\n\n"
                + "“Now!” shouts Oakes. He stands high up on the ladder and strikes, once, and the peg flies out as if it had been waiting for it. Bramble and the goblins hang on the vine and pull. Down in the corner, everywhere at the same time, half a year of very bad knots comes undone.\n\n"
                + "The silk falls down like snow off a roof. Behind it Ashe has her back against the gate already. It groans, and it moves, and it opens as wide as a person.\n\n"
                + "“You first,” she says to you, between her teeth. “Get them.”\n\n"
                + "It is a long table. There are forty people, and all of them have paper hats on. They look at you, and they go on singing, very quietly, with their eyes wide open.\n\n"
                + "You go to the nearest one and pull out his chair for him. You have flour on your sleeve then.\n\n"
                + "“It is open,” you say.\n\n"
                + "That is all it takes. A chair falls over, and then all the others. They run, and stumble, and carry one another. An aunt of Marla’s has a fish fork in her hand and looks as if she would use it. Tobin stands in the snow with his arms spread wide, and somebody limps into them, with a paper hat on, and says into his collar: “It *did* need salt. All of it.”\n\n"
                + "“Seven,” counts Wren beside the gate. “Eight. Nine.” She touches each of them on the shoulder. “Is Hale there? Has anybody seen Hale?”\n\n"
                + "“She has to hold the ladle,” says an old man. “Up in the house.”\n\n"
                + "“Thirty,” says Wren. “Thirty-one.” The gate is getting heavier. Ashe’s boots slide back, a hand’s breadth, and she pushes them forward again. She has once held a gate shut, for one night, and it was not nearly so hard as this."),
            [12] = ("The Top Button",
                "“What color was the dress?” asks Wren.\n\n"
                + "“Blue,” says Ashe.\n\n"
                + "“How many tries did you need for the bow?”\n\n"
                + "“Five. It was a crooked bow all the same.”\n\n"
                + "Wren nods. She writes nothing down. She keeps looking at the hole in the steel, and at what comes and goes behind it.\n\n"
                + "It is the third morning. The forty have been taken down into the valley, with the goblins, and with one drum. The others are sitting around the fire below the last slope. Up there you can see a house, a small one, with a lamp in the window.\n\n"
                + "“We have nothing any more,” says Oakes. “I only want to say it once. The gold is gone.”\n\n"
                + "Everybody looks somewhere else, so as not to look at Wren.\n\n"
                + "“I did that,” says Wren. “I would do it again.” Her voice is rough. “I shall never hear that sentence now. I have thought about it for three nights, and I have noticed something.” She pokes about in the embers. “I would have liked to hear it. But I am not waiting for it any more.”\n\n"
                + "“She has Hale,” says Tobin.\n\n"
                + "“She will write a new list,” says Ysolde.\n\n"
                + "“She will stand up again,” says Bramble. “Every time. I know how that is.” He looks into his bowl. “I do not know what one does then.”\n\n"
                + "It is quiet. Marla has something wrapped in a cloth on her knees. She unwraps it. It is a breastplate, plain, without a star, and high up in the middle it has a small round window of glass, set in silver.\n\n"
                + "“So that it can see,” says Marla.\n\n"
                + "Ashe takes off the old one. It is dirty and stiff with blood, and it has a hole in it. She does not throw it away. She lays it in the snow, next to Wren’s bag, and puts on the new one, and Wren does up the buckles for her, over, under, and through. She does that as quick as a shuttle.\n\n"
                + "“Well, then,” says Wren.\n\n"
                + "Nobody has said that since the ring of stones. Everybody gets up.",
                "You have beaten her three times. She gets up, and not one hair is out of place.\n\n"
                + "“That was really quite good,” says Veyra to you. “Once more?”\n\n"
                + "“Do not hit her any more,” says Bramble.\n\n"
                + "He has gone pale. He looks at her as he must once have looked at a boy with half an ear. “She cannot stay down,” he says. “It does not let her. One can hit until it gets light.” He drops his fists. He walks over to her and puts his arms around her, from behind, and holds her. He does not squeeze. He only does not let go. That is what he did the very first time, when he was eleven and so afraid.\n\n"
                + "“How funny,” says Veyra.\n\n"
                + "Then the lights go out. The candles go, one after the other, from the door to the table, and the stove, and last of all the lamp in the window. It is so dark that Wren cannot see her own hand.\n\n"
                + "“I hate that,” says a voice. It is a small one.\n\n"
                + "One light has not gone out.\n\n"
                + "It is purple, behind a little round window, and it comes and goes. It moves through the dark. It comes nearer.\n\n"
                + "“What have you got there?” asks the queen. “That’s mine.”\n\n"
                + "“No,” says Ashe. “Yours is cold.”\n\n"
                + "Two hands feel for it. They lie down on the glass, as one lays one’s hands on a stove when one comes in from the snow. Then it is dark, because the light is underneath.\n\n"
                + "“Warm,” says Veyra. She sounds surprised. “You came back.”\n\n"
                + "“I am here,” says Ashe. “I am staying.”\n\n"
                + "For the length of one breath nothing moves.\n\n"
                + "*Tick.*\n\n"
                + "It is only one spark. But Wren has seen it: the collar, and the top button. It is made of mother-of-pearl. She undid it every evening for five years, with cold fingers, mostly in the dark, and she never once pulled a hair.\n\n"
                + "“Hold still, Majesty,” says Wren.\n\n"
                + "Under the button it is as cold as a well. She takes hold of it. With her bare hand.\n\n"
                + "It comes out easily. It lies in her palm, and it waits. It has time. She feels how it goes through her, very politely, from one door to the next, like somebody who is looking for a place to stay. *A bed. Bread, sitting down. Somebody who counts you. Somebody who comes back.* It knocks everywhere.\n\n"
                + "Somebody lives there already, everywhere.\n\n"
                + "Wren opens her hand. You can hear it fall, and roll, and lie still."),
        };

        public const string PrologueTitle = "Four Doors";
        /// <summary>The scenes before the first act, for a new player, and the line that closes them.</summary>
        public static readonly (string title, string text)[] Prologue =
        {
            ("The gate",
                "It is snowing. Your father knocks at the North Gate until his hand bleeds. Behind him stand your mother, your sister, and you.\n\n"
                + "“Please,” he says. “There are four of us.”\n\n"
                + "For a long time there is nothing. Then somebody speaks behind the wood. It is a young voice, and it shakes.\n\n"
                + "“Nobody passes.”\n\n"
                + "Your father sits down in the snow and opens his coat around all of you. He takes out his flint. It is going to be a long night."),
            ("The guests’ door",
                "The bell has rung, and the people stand on the benches and shout. In the sand lies a young man who tries to get up again.\n\n"
                + "The huge man looks at him, and then at his own hands. He bends down, picks him up as if he were an egg, and lays him over his shoulder.\n\n"
                + "There are two doors. One has bars, and he has gone through it every evening for more than twenty years. He takes the other one, the one with the carpet.\n\n"
                + "Nobody stops him. For that one would have to be very brave."),
            ("The cell",
                "A girl wakes up on a stone floor, and that surprises her. She can only open one eye.\n\n"
                + "It is quiet. Somebody is holding a tin cup to her mouth. It has a dent in it, and the water is cold.\n\n"
                + "“Slowly,” says a voice that is used to shouting.\n\n"
                + "The girl drinks. Behind the voice she can see the door. It is still shut. She begins to count the stones."),
            ("The last door",
                "A woman stands in the dark and scratches at the steel on her shoulder, until the star on it is not a star any more.\n\n"
                + "A boy is supposed to keep watch outside her room. He has fallen asleep. She lays a blanket over his knees, very slowly, so that her armor does not creak. Then she goes to the horses.\n\n"
                + "She has never left a post before. She does not look back."),
        };
        public const string PrologueEnd = "Four people, and four doors. It takes some years, and a great deal of rain, until they sit at the same fire.";

        public static readonly Dictionary<string, (string title, string text)> Quests = new()
        {
            // Act 1
            ["quest.woodcutting.first-chips"] = ("Wet Wood",
                "In the morning nobody is gone, because the goblin is not, either. The tall woman has walked around the camp once and counted the gaps between the trees. Her name is Ashe.\n\n"
                + "“We need a fence before dark,” she says.\n\n"
                + "“We?” asks Oakes, the carpenter. He is just asking a birch if it minds. Cut wood 20 times, so that the camp gets one."),
            ["quest.mining.first-vein"] = ("The First Vein",
                "The young woman with the star is called Wren. She has found a hole in the hill, and she likes it, because nobody can look at her in there.\n\n"
                + "“It goes on!” she calls up.\n\n"
                + "Marla Flint, the smith, counts her hammers and only says: “Ore.” Dig 25 times for them."),
            ["quest.act1.first-fight"] = ("Something in the Grass",
                "Something giggles in the high grass and throws a pine cone at Wren. Hale comes limping, a sergeant with one bad knee and a voice that opens doors.\n\n"
                + "“Small ones,” she says to you. “A good day to learn.” Then she sees who has the pine cone in her hair, and forgets what else she wanted to say. Take your weapon and beat 5 Goblin Scouts."),
            ["quest.fishing.cast-and-catch"] = ("Food for the Road",
                "The huge man is called Bramble. He used to fight in the pits, and people walk around him in a wide circle. Now he sits by the creek and fishes. When he thinks that you are not listening, he says sorry to a trout.\n\n"
                + "“Sit,” he says, and makes room. Make 25 catches, so that there is something for the pot."),
            ["quest.herbalism.first-bundle"] = ("The Healer’s Satchel",
                "Ysolde Fenn, the healer, counts her jars twice and gets the same bad number. Then she looks at Wren’s cheek, not as people look at it, but as one looks at a badly sewn seam.\n\n"
                + "“Does it still pull when it is cold?” she asks.\n\n"
                + "That is a new question. “Yes,” says Wren, after a while. Gather 20 times for Ysolde. Keep the plants whole and the roots clean."),
            ["quest.farming.first-harvest"] = ("No Star on the Sack",
                "Tobin, the cook, has not slept. He is the one who took his hand off the bread.\n\n"
                + "“I want flour from our own field,” he says. “With no star on the sack. Then nobody can tell me whom I may feed.” Plant wheat and bring him 3. The field works while you do something else."),
            ["quest.cooking.first-supper"] = ("Supper for Eleven",
                "Tobin has one black pot for eleven people, and he fills Wren’s bowl first. That is against the law. Nobody says a word about it.\n\n"
                + "“House rule,” says Tobin. “The pot is washed when the last one is back.”\n\n"
                + "Everybody laughs, because nobody wants to stay. Cook 18 meals with him."),
            ["quest.act1.scout-hoods"] = ("The Old Man With the Lamp",
                "Every evening the old man hangs a lamp on the fence and lights it with his silver matchbox. His name is Ansel.\n\n"
                + "“So that whoever is still out there finds us,” he says.\n\n"
                + "“He lit the lamps in the castle,” Wren tells you. “He is all right. He was the only one who cried.” She does not say when that was. The watch has wet ears, so sew leather hoods, and bring cotton to line them and feathers for the pillows."),
            ["quest.smithing.first-shift"] = ("Copper for the Fence",
                "Marla wants to hang a door in the fence, and a door wants hinges. “Copper will do,” she says. “Iron is for people whom you want back.”\n\n"
                + "“Which way should it open?”\n\n"
                + "“Out,” says Ashe.\n\n"
                + "“In,” you say. Marla looks at you for a while, and hangs it so that it opens both ways. Bring her bars, and two helmets for the people who stand beside it."),
            ["quest.act1.bows-for-the-wall"] = ("Bows for the Fence",
                "Idda, the weaver, can hardly see, but she heard steps outside the fence last night. “Iron boots,” she says. “And nobody breathing in them.”\n\n"
                + "Oakes looks at your first bow, says nothing, and shows you how he would have done it.\n\n"
                + "“Everybody who runs away from her comes down this road,” says Idda. “She knows that, too.” The night watch needs spears and bows, and linen for the grips."),
            ["quest.act1.medics-shelf"] = ("The Board at the Inn",
                "Wren comes back with a box of old bottles from the inn on the hill. The inn is shut. On the door hangs a board, quite new, with a star on it and three lines below. Wren cannot read. She does not have to.\n\n"
                + "“No bread, no bed, no work,” she says. “Now it hangs down here, too.”\n\n"
                + "Ysolde takes the box out of her hands. “These are good bottles,” she says. Fill her shelf with potions, and bring fish fillets, water, and glass for more."),
            ["quest.combat.goblins-at-the-gate"] = ("Goblins at the Fence",
                "Hale has taught half the valley to hold a shield. “Now you,” she says. Then Ashe walks past, and Hale’s heels knock together, all by themselves.\n\n"
                + "Ashe shakes her head, only a little.\n\n"
                + "“My knee,” says Hale, and talks about the weather. Drive off 20 of the things that sniff around the camp. Keep a potion where you can reach it."),
            ["quest.act1.three-ways"] = ("Three Ways to Fight",
                "Wren holds the dented tin cup under Hale’s nose. “You gave me this,” she says. “Down there, when I woke up. You can have it back.”\n\n"
                + "“Keep it,” says Hale. “It is not mine.”\n\n"
                + "“Whose is it, then?”\n\n"
                + "“Blade, bow and spell!” shouts Hale at you, so loud that the crows fly up. “And learn how to take a blow!” You have not done anything."),
            ["quest.act1.last-stand"] = ("The Toll on the Road",
                "The goblin on the road is called Ghelbak. He cannot read, but he has one of those boards, and he knows what a star on a cheek is worth. “Forty silver!” he roars. “Give me the girl, and the road is free!”\n\n"
                + "It is quiet in the camp. Nobody looks at Wren.\n\n"
                + "“No,” says Tobin, and nobody is more surprised than he is. Fight through Ghelbak’s Camp and beat Ghelbak."),
            // Act 2
            ["quest.act2.deep-veins"] = ("Below the Old Road",
                "They have to dig out the gate. “Old shafts,” says Marla, and it sounds almost like joy.\n\n"
                + "“Crooked shafts,” says Oakes, and straightens the props.\n\n"
                + "In one wall there is a black vein that Marla has never seen before. She takes her hand away from it. “Not that one,” she says. Dig 40 times and find out which walls still hold."),
            ["quest.act2.fertile-ground"] = ("Two Carrots Too Many",
                "Below the hill lies a farm, the only one with smoke over the roof. Hild sells carrots there. She talks to Wren and looks at the scales.\n\n"
                + "“I have not looked at your face, girl,” she says. “So nobody can say that I have.” Then she puts in two too many.\n\n"
                + "Tobin wants 10 more from your own field, and small empty bottles for his vinegar."),
            ["quest.act2.clear-the-highway"] = ("Clear the High Road",
                "The bandits on the trail wear a tin badge inside their coats. They used to be road guards. Now they get paid for every star that they report. Hale knows that badge, and she takes no pleasure in this.\n\n"
                + "“I was lucky on a road once,” says Wren. “There was a horse behind me, at a crossroads. It stopped. Then it went the other way.”\n\n"
                + "“Lucky,” says Ashe, and is busy with a strap. Beat 20 Bandit Scouts on the Bandit Trail."),
            ["quest.act2.palisade"] = ("Stakes and Rope",
                "Something walks around the miners’ houses at night and tests the fence. In the morning there is frost in its footprints.\n\n"
                + "“Nobody passes,” says Ashe to the watch. Then she looks as if the words tasted bad.\n\n"
                + "You are carrying a log past her, and you drop it. Oakes needs birch, and Idda needs flax to twist into rope."),
            ["quest.act2.winter-coats"] = ("The First Frost",
                "In the night there was frost, two weeks too early. They all know what that means, and they work a little faster.\n\n"
                + "Wren has only the green scarf that Idda gave her, one end longer than the other. In the evening she counts aloud who is at the fire. “Ten,” she says.\n\n"
                + "“You have forgotten one,” says Tobin.\n\n"
                + "“No,” says Wren. Ashe goes on eating. Sew hoods for both watches. Marla lends you her tools, so make the two kits yourself."),
            ["quest.act2.marsh-wings"] = ("Wings over the Marsh",
                "The way to Hild’s farm crosses the marsh, and the marsh has teeth. Hale lost two mules there. Bramble sat with the third one for an hour, until it stopped shaking.\n\n"
                + "“It was tired,” he says. Beat 20 Bloodwings, so that the carts can pass before dark."),
            ["quest.act2.potions-for-the-watch"] = ("One Loaf",
                "At night a man comes out of the marsh with a lantern. “The queen gave it to me, and an hour’s head start,” he says. “She was so polite. Thank you.” He says thank you after everything, and his fingers do not open any more.\n\n"
                + "“What have you done?” asks Tobin.\n\n"
                + "“I sold a woman a loaf. I did not look at her cheek. One has to look.”\n\n"
                + "Wren gets up and goes outside, and does not come in for supper. Brew small health potions for the watch. The chamomile is for him. A cauldron brews by itself, so fill yours and do something else meanwhile."),
            ["quest.act2.hot-meal"] = ("The Lamp on the Pole",
                "Ansel has put up a pole beside the road and hung his best lamp on it. At every place where they have slept he has left one burning.\n\n"
                + "“For whoever comes after us,” he says.\n\n"
                + "“A lamp also shows where one is,” says Idda.\n\n"
                + "“That is what it is for, dear,” says Ansel, and trims the wick. Tobin has guests again tonight, so bring harvest medleys, bass, and two rods to catch more."),
            ["quest.act2.dam-wolves"] = ("Wolves on the Dam",
                "Behind an old wall the water of the mine stands as high as a house. The path runs along the top. Oakes knocks on the stones. “It holds,” he says. “As long as nobody touches it.”\n\n"
                + "Halfway across Wren turns around. Ashe is standing at the very back already, with her sword drawn, and behind her come the wolves.\n\n"
                + "“You could have said something!”\n\n"
                + "“You would have run,” says Ashe. “On wet stones.” She is right again. Beat 15 Marsh Wolves."),
            ["quest.act2.stormglass-finale"] = ("The Man With the Lantern",
                "The gate is free, and they all go in. He stands in black water up to his knees, and his lantern does not shake.\n\n"
                + "“Not yet,” he says. “Two are still missing.” Behind you the gate comes down again.\n\n"
                + "Ysolde looks for the small cloud in front of his mouth. There is none. “This man died a long time ago,” she says. “He just has not noticed.” Beat The Lantern Warden in the Sunken Mine."),
            // Act 3
            ["quest.act2.watch-bows"] = ("How Deep It Is",
                "With the water something has come out of the mine, too, and now it lives in Joren’s ditch. Nobody goes into the field alone.\n\n"
                + "Ashe wakes with wet feet. Somebody has put her boots on a dry stone. Bramble looks at the sky. Bring rods to test the depth, bows and arrows for what comes out of it, and hides against the wet."),
            ["quest.act2.road-kits"] = ("A Light for the Door",
                "On the last morning they leave behind what they can. Oakes has made Hild a chair. Hild gives Wren a pair of gray socks. “They scratch,” she says.\n\n"
                + "Ansel hangs one of his good lamps over the door and lights it with his silver matchbox. “So that you have a light when you come home,” he says. Bring tools for the ditch, potions, and warm things to wear."),
            ["quest.act2.ridge-watch"] = ("Bow and Spell on the Ridge",
                "The way on leads over the ridge, and what lives there stays out of reach of a sword. From the top you can see the bridge. Black riders stand on it, in a row. They are not looking for tracks. They are waiting.\n\n"
                + "“They knew that we would come here,” says Ashe. She looks at the tracks, at the smoke, at every single face. She finds nothing.\n\n"
                + "So you have to go back, past the farm. Go up with a bow, then with a spell. Enemies below level 8 do not count."),
            ["quest.act2.forge-armor"] = ("Where the Armor Comes From",
                "Bramble has washed his hands. He has not hit a man for five years. “Where do they get the armor?” he asks.\n\n"
                + "“From one forge,” says Marla. “In the crater.”\n\n"
                + "“Then we put it out,” says Bramble.\n\n"
                + "Marla lays the first iron bar on the anvil. Iron is for people whom you want back. Bring her iron, and boots of it, and Clear Mind for the ones who keep watch. Ansel writes down how much of it goes north. “For the bridges that they have burned,” he says."),
            ["quest.act2.before-the-mine"] = ("Nobody Comes to the Gate",
                "The neighbors have come to the burial. They stand at the end of the field and do not come closer, because of Wren’s cheek. The flour has long since gone.\n\n"
                + "Then an old woman walks as far as the middle, puts a cabbage on the ground, and goes back without a word. Tobin picks it up as if it were made of glass. “We will cook for all of them,” he says, “and put it where the cabbage was.” Bring pies and cabbage, and hemp for the long rope to the last clean well."),
            ["quest.act2.reed-lurkers"] = ("Something in Your Boot",
                "Wren draws a map of the wet way to the crater and marks every place where something moved. She holds it out to Ashe. “Is it right?” she asks.\n\n"
                + "“Yes.”\n\n"
                + "“You have something in your boot,” says Wren.\n\n"
                + "“A stone.”\n\n"
                + "“Since Tuesday?”\n\n"
                + "Then the reeds get up. The Bog Lurkers used to live down by the sea, and they look as if they were running from something. Beat 25 of them."),
            ["quest.act3.ash-cloaks"] = ("Cloaks Against the Ash",
                "“He is left-handed, and he burns his porridge,” says Marla. “His name is Karn. When I was twelve, he put me on a box, so that I could reach the anvil.” She has never said so much about anybody.\n\n"
                + "Behind Karn’s door the air burns. So bring hoods, staves to test the ground, and potions against the burns. If one cauldron is not enough, the shop sells a second."),
            ["quest.act2.cave-stingers"] = ("Forty-One, Forty-Two",
                "In the Ancient Caves the lamp goes out. It is quite dark, and something scrapes over the stone. Somebody begins to count under her breath, to have something to hold on to. “Forty-one. Forty-two.”\n\n"
                + "Somebody else is counting, too, on the other side, exactly the same numbers.\n\n"
                + "When the lamp burns again, Wren and Ashe look at each other. They both shut their mouths. Then the big crystal beside them gets up. Beat 20 Crystal Golems."),
            ["quest.act3.kiln_king"] = ("Only This One",
                "He stands at the anvil with his back to you. For three winters he has not put the hammer down.\n\n"
                + "“Only this one,” says Karn. “Then I am done. It is not good yet.” Along the wall lie three hundred that were not good, either. Beat Karn in the Ashen Sanctum."),
            // Act 4
            ["quest.act2.steel-and-silk"] = ("Twelve in Each",
                "Oakes has never built a boat. He draws one on the table in one night, and it is right. Every evening Ashe comes and asks how many people fit into it.\n\n"
                + "“Twelve,” says Oakes.\n\n"
                + "“Fifteen?”\n\n"
                + "“If nobody breathes in.” He waits, but she does not tell him why. Bring oak for the planks, hemp cloth for the sails, breastplates for the watch on the beach, and rods."),
            ["quest.act3.crater-camp"] = ("Tea With Honey",
                "At night bells ring under the water, and some people get up in their sleep and walk toward them. Ysolde sits on the beach with a rope and holds on to whoever comes past.\n\n"
                + "“My teacher once gave a queen one night to live,” she tells you, because you have to say something to stay awake. “In the morning she sat up in bed and drank tea. With honey. He never understood it.” Bring her potions, thyme against the smell, and supper."),
            ["quest.act3.crater-wings"] = ("Behind the Leg",
                "Karn’s fire is out, and what lived in its warmth is hungry now. The Ash Drakes come down as far as the goats.\n\n"
                + "Bramble stands in front of the huts with an oar. Something holds on to his trousers. It is a boy, quite a small one, and he has not run away from him. He has run behind him.\n\n"
                + "The drakes have been gone for an hour, and Bramble is still standing there. He does not dare to move his leg. Beat 30 of them."),
            ["quest.act3.silk-road"] = ("A Line to Hold",
                "Idda twists silk into safety lines. “Whoever is out there must feel that somebody holds the other end,” she says.\n\n"
                + "Bramble will hold Wren’s. Oakes holds Marla’s, and she lets him. Ashe says that she does not need one, and they leave it at that. Bring steel for the anchors, warm coats, and supper."),
            ["quest.act3.living-ash"] = ("It Is Looking for Its Smith",
                "The ash itself has got up and come down the road from the crater. It walks from house to house and stops in front of every stove.\n\n"
                + "“It is looking for its smith,” says Marla. She goes to meet it, alone, with the smallest of her hammers. “He has finished,” she tells it.\n\n"
                + "Some of it lies down then. The rest does not believe her. Beat 35 Ash Elementals before they find the boats."),
            ["quest.act3.tidal-boat"] = ("Somebody Else’s Bed",
                "Wren cannot swim. There is a cistern under the queen’s kitchen, and the small maids had to scrub it, and sometimes whoever held the rope forgot about them. She tells this to the pool between the rocks. Then she lies down on the water and sinks like a plank.\n\n"
                + "“You fight it,” says somebody above her. “Lie down on it like on a bed that belongs to somebody else. Only for a moment, and be gone before they wake up.” When Wren looks up, there is nobody there.\n\n"
                + "She knows a good deal about such beds. “Ten breaths,” you say, when she comes out. Bring yew for the masts and the spears, cocoons for more rope, and boots that do not slip."),
            ["quest.act3.deep-provisions"] = ("V",
                "Ansel teaches Wren to read. He has no book, so he takes what is at hand. In the lid of his silver matchbox, on the gold inside, somebody has scratched a crooked letter, very low, as a child does it.\n\n"
                + "“V,” says Wren. “For what?”\n\n"
                + "“For very old,” says Ansel, and shuts the box.\n\n"
                + "That evening she writes a name on every pie, so that nobody goes to sea hungry. BRAMBEL, it says, and SPARK. On one it says ASH. Ashe looks at it for a long time, and then she eats around the letters. Bring pies and eel, hides for the wet days, and hoods."),
            ["quest.act3.harpy-cliff"] = ("A Village Full of Stars",
                "For three days the rider has stood on the cliff. Now he comes down, very politely, and asks for a woman with a star on her cheek.\n\n"
                + "They are all on the beach, sixty-one people, and every one of them has a star on the cheek, drawn with a burnt cork. The boy has one on each side. Wenna goes on gutting fish.\n\n"
                + "He looks along the whole row. For a moment his mouth moves, as if he had once been somebody who laughed at such things. Then he looks at the boats. “Five,” he says to Ashe. “I would not wait for better weather.” Up on the cliff he has woken the harpies. Beat 35 of them, or no boat gets out."),
            ["quest.act3.drowned_crown"] = ("Wait for Me",
                "“No ship has got out of this bay for three years,” says Wenna. “It is not the weather. It is Maris.”\n\n"
                + "She used to run the ferry. When they shut the gate in the north, she took people across at night and never asked for a name. One evening a very friendly woman came on board. “Wait for me,” Maris called, when the boat went on without her. They could hear it up in the huts.\n\n"
                + "There is a voice under the water. It still says that. Beat The Drowned Crown in the Tidal Court."),
            // Act 5
            ["quest.act3.water-through-fire"] = ("The Wrong Shoulder",
                "Marla measures Ashe for new armor. She measures twice and says: “More steel.”\n\n"
                + "A boy from the hills comes running with something that was in his father’s net. It is the old shoulder piece, scratched star and all, and he gives it to Wren by mistake. She weighs it in her hand. The sea is right there.\n\n"
                + "“Here,” says Wren, and gives it to Ashe. “It is yours.” Bring steel for the watch, supper, quartz, and Stoneskin Draughts for whoever has to go into the ford first."),
            ["quest.act3.reef-watch"] = ("Low Tide",
                "On the last morning at the bay Bramble goes into the hut. He hangs the rest of the line on the nail where the nets used to hang. Then he goes out to the reef and looks at the water. Wren sits down beside him.\n\n"
                + "“I let go of the line,” he says at last. “One moment.”\n\n"
                + "“I know,” says Wren. “And then you did not.”\n\n"
                + "In the drowned tower the bells are ringing again. This time it is only the crabs. Go with the two of them and beat 30 Bell Tower Crabs."),
            ["quest.act5.long-weave"] = ("So Much, and So Politely",
                "Two hundred people wait at the ford, with everything they own on their backs. They need warm things. But Ansel’s list asks for more than that, a great deal more. “For the bridges in the north,” he says. “One needs covers there, and ropes.”\n\n"
                + "Idda weaves until her fingers shake. In everything that goes north she ties one knot, down in a corner, where nobody looks.\n\n"
                + "“That one is wrong,” you say.\n\n"
                + "“Yes,” says Idda. “I have woven for somebody before who ordered so much and so politely.”"),
            ["quest.act5.cold-ford"] = ("Warm Enough",
                "When the village of these people burned, a rider asked them if it was warm enough. “The queen would like to know,” he said.\n\n"
                + "Ysolde moves from one to the next. “You will live. You will live. You, sit down.” A woman with two children sees the star on Wren’s cheek, and looks at it, and then she moves over, so that there is room at the fire. She has had one of the boards on her own door. Bring large potions for them, and rosemary for the tea."),
            ["quest.act5.black-riders"] = ("Stop",
                "While you keep the serpents off the ford, Ashe walks around the camp, among the trees on the right. She finds one of them there, alone, a scout. It does not take long. Then he lies on his back, and his helmet rolls away, and he is nineteen years old and breathing like a horse.\n\n"
                + "“I ran,” he says. “I ran the whole night. You never said stop.”\n\n"
                + "Ashe has her sword at his throat. Nobody sees them.\n\n"
                + "“Stop,” she says, and puts it away. “Go home.”\n\n"
                + "He laughs, and he is crying, too. He runs off between the trees as if he had been given a present. Beat 35 Tide Serpents."),
            ["quest.act3.springs-and-oil"] = ("Supper, Father",
                "Beside the ford stands the house with the clock. Old Tock has locked himself in with it, and his daughter puts his supper in front of the door, every evening since she was small.\n\n"
                + "“I had the fever,” she says. “He asked the queen for one more hour with me. He only wanted one more hour, and she gave it to him.” She straightens the spoon. “I am eighteen now. He has not noticed yet.” She needs silver for the cogs, so that you can stop it, and helmets for whoever stands under the pendulum."),
            ["quest.act5.short-days"] = ("Three Nights Without a Lamp",
                "Ansel has a fever. For three nights nobody hangs up a lamp, and nobody thinks of it. They are quiet nights. No boots, no frost, no smoke. Even Ashe sleeps, sitting up, with her mouth open.\n\n"
                + "On the fourth evening Ansel stands at the pole again, as white as a sheet, and looks for his matches. “One has to keep on,” he says.\n\n"
                + "“Lie down,” says Tobin. “One could think that you were paid for it.” Everybody laughs, Ansel, too. Bring wood for the fire, boar ribs and corn for everyone who sits there, and Plant Food for the field."),
            ["quest.act3.clock_king"] = ("One More Hour",
                "“Not now,” says Old Tock without turning around. “I am with my daughter. We still have an hour.” There is nobody with him. On the chair beside him sits a doll’s coat.\n\n"
                + "He winds up the clock, and then he winds up himself. “Only one more hour,” he says. “She is so small still.” Beat him three times, until the spring breaks."),
            // Act 6
            ["quest.act3.hollow-lanterns"] = ("Light That Nobody Sees",
                "Idda weaves frostlace, so thick and so fine that a lamp can burn behind it, and from ten steps away you see nothing at all.\n\n"
                + "“But then nobody will find us,” says Ansel.\n\n"
                + "“That is the idea,” says Idda.\n\n"
                + "He laughs, and he takes the cloth, and he strokes it with his thumb for quite a while. Marla hammers the frames out of silver. The breastplates are for the watch, and the supper is for everybody."),
            ["quest.act6.thorns"] = ("Thorns That Walk",
                "The trees at the edge of the wood have pulled up their roots. They let goblins through, and deer. For everybody else they shut the path.\n\n"
                + "“They were good trees,” says Oakes, and asks you to be quick about it. He goes along behind you and says something to each one of them. Beat 40 Thorn Treants."),
            ["quest.act6.goblin-guests"] = ("Boots for Guests",
                "Forty goblins, and not one of them has shoes on. It is getting cold at night. “Guests!” says Tobin, and rolls up his sleeves, though strictly speaking it is their wood.\n\n"
                + "They were afraid of Bramble for one whole day. Now the small ones sit on his boots and learn to fish. When one of them catches something, all of them say sorry to it, in a chorus. Bring pies, pike, boots and rods."),
            ["quest.act6.black-line"] = ("In Front of Your Feet",
                "Arrows come out of the undergrowth. Every one of them lands in front of your feet.\n\n"
                + "“Nobody misses that well,” says Ashe. “They want us to go away.”\n\n"
                + "“They want us to stay alive,” says Wren. “That is not the same.” The rangers have been sending people out of this wood for years, before the riders come. They have forgotten how one does it with words. Beat 40 of them, until they listen."),
            ["quest.act3.winter-store"] = ("Nearly Finished",
                "Oakes builds huts, and beside that he saws beams for Ansel’s list, all of one odd length. In the evening he has a letter from his father on his left knee and the list on his right one.\n\n"
                + "“My father writes that they need beams up there,” he says to you. “For his tower. Of an odd length.” He laughs, but not as if it were funny. “There must be a good many people who need beams.” Then he folds up both of them. Good work is good work. Bring maple, and obsidian for the saws."),
            ["quest.act6.light-in-jars"] = ("What the Stag Wants",
                "The white stag has not lain down for more than ten years. He runs through the wood in a circle, and in his side there is something black, no bigger than a plum stone. “Somebody tried it out on an animal first,” says Ysolde.\n\n"
                + "“What does it hold him by?” asks Oakes.\n\n"
                + "“What does a stag want?” says Wren. “To get away.” She pulls her blanket tighter. Nobody has to say that you can want that for too long. Bring lavender, so that he can sleep for once, and potions, and hoods against the thorns."),
            ["quest.act6.moonlit-herd"] = ("It Is Out Before She Can Stop It",
                "The herd runs behind the white stag, because it has never learned anything else, and tramples everything. Wren and Ghelbak are sitting in a tree and counting. Then the branch breaks, and Ashe catches Wren by the scarf.\n\n"
                + "“Thank you,” says Wren. It is out before she can stop it.\n\n"
                + "One would think that nobody could be frightened by that. But Ashe lets go of the scarf as if it had burned her. “Do not say that,” she says. “Not to me.” Beat 30 Moonlit Stags."),
            ["quest.act3.antler_saint"] = ("Good Morning",
                "In the morning no bird sings. The white stag has broken out of the thicket and stands trembling in the clearing, and behind him, between the trees, stand the black knights, shoulder to shoulder.\n\n"
                + "“Good morning,” says Kester. He speaks to Ashe as one speaks to somebody whose name one has forgotten on purpose. “The queen says that you may come home, deserter. The others may go. The one with the star stays with me.”\n\n"
                + "“No,” says Ashe.\n\n"
                + "“No,” says Bramble.\n\n"
                + "“No,” says Tobin, and is not surprised any more. Beat Kester in Spiritwood Hollow."),
            // Act 7
            ["quest.act7.black-glass"] = ("One Question a Day",
                "The road north is guarded by golems of black glass. Wren does not speak to Ashe. But once a day she asks her one question, and then she goes away with the answer, like a dog with a bone.\n\n"
                + "“Kester,” she says today. “What was he like?”\n\n"
                + "“He laughed at everything,” says Ashe. “I put him on the night watch, so that the others stayed awake.” She says *I* now, carefully, like a word from another language. “He could not whistle. He always got the last note too high.”\n\n"
                + "Wren nods and goes to the back of the line. Beat 40 Obsidian Golems."),
            ["quest.act3.lowland-winter"] = ("No Smoke in the Lowlands",
                "The snow lies up to the windows in the lowlands, and over half of the roofs there is no smoke. The riders have taken the fire out of the stoves. “Nobody stays warm without her,” says a woman. “That is what they told us.” She says it as if it were a bill that you have to pay.\n\n"
                + "You go from house to house with your flint, from morning till night. Ashe carries the wood for you. She has not asked if she may. Bring coats of fox and frostlace trousers, hides for the roofs, and hot hawk from Tobin’s stove."),
            ["quest.act7.ash-road"] = ("A Road on Top of the Snow",
                "The snow on the pass is as high as a house. Oakes wants to lay a road on top of it, plank by plank.\n\n"
                + "He has asked Ansel about the beams of that one odd length. “There is a river up there that is as wide as that,” said Ansel, and he drew it for him, with every stone. It was a very good answer. Now Oakes is ashamed that he asked. Bring ash for the road, shields against the wind, hides, and obsidian for the nails."),
            ["quest.act7.fever"] = ("Seven Oranges",
                "Seven of the ten have the winter fever. In the morning a basket stands in front of the tent, with a card in a beautiful hand: “Do get well. It’s no fun otherwise.” There are oranges in it. Tobin counts them. Seven.\n\n"
                + "“She guesses well,” says Oakes.\n\n"
                + "Every night somebody washes the bowls of the sick and does not mention it. Wren gets up to see who it is. It is Ashe, on her knees in the snow, with red hands. Wren goes back to bed. She does not mention it, either. Brew Hunter’s Draughts for whoever still goes out, and bring Ysolde what she needs, before she falls over."),
            ["quest.act7.last-camp"] = ("What Was She Like?",
                "“What was she like, before?” asks Wren. That is the question for today, and this time she asks everybody.\n\n"
                + "“She asked for my name,” says Tobin, “and the next day she still knew it.”\n\n"
                + "“She sang when she thought that nobody heard her,” says Ashe. “It was terrible.”\n\n"
                + "“She hated the dark,” says Ansel, and trims the wick. Bring bear for the pot, and hides and reed for the beds, because after this there is only ice."),
            ["quest.act7.gargoyles"] = ("Mind the Step",
                "From the ridge you can see it for the first time: a wall, and in the wall a gate, very small from here. You stand there a little too long.\n\n"
                + "“Is that it?” asks Wren beside you. It is the first thing that she has said to you since the cart.\n\n"
                + "You nod.\n\n"
                + "Around you stone heads turn. “Mind the step,” says one, in a friendly voice. “It would be such a pity.” Wren takes hold of your sleeve, and does not let go of it until you are down again. Beat 40 Basalt Gargoyles."),
            ["quest.act3.winter_king"] = ("Nobody Gets Through",
                "In the pass lies a king under the ice, with his whole guard around him. The queen once asked him for soldiers. He said no, and when she came to fetch them, he lay down here, in the snow, across the only road to his valley.\n\n"
                + "“Nobody gets through,” says Hroth, and gets up. His beard breaks like glass.\n\n"
                + "“We do not want to go to your people,” says Ashe.\n\n"
                + "“They all said that,” says Hroth. Beat him three times."),
            // Act 8
            ["quest.act8.marching-supper"] = ("Guests With a Drum",
                "Forty goblins, farmers from the lowlands, a few road guards with their badges on the outside: they have all come along behind you, and nobody has told them to. “Nobody paid us, either,” says Ghelbak.\n\n"
                + "“An army marches on its stomach, and goblins have two,” says Tobin, and gets out the pot. It has not been washed since the ford.\n\n"
                + "“Pumpkin soup,” says Ansel suddenly. “My girl always liked that.” He is cheerful today, and he has combed his hair. Bring elk, pumpkins and potions, and topaz for his lamps."),
            ["quest.act8.blackguards"] = ("Two Pairs of Boots",
                "The guard in front of the castle salutes Ashe, and then it fights. Before every fight she says a name. She knows them all.\n\n"
                + "“When they lie down, stop,” she says.\n\n"
                + "Two of them do not fight. They take off their helmets, and they are young, and they lay their swords in the snow. “We would like to go home, Commander,” says one of them. His name is Oswin. The other one is called Marten.\n\n"
                + "“Then go,” says Ashe.\n\n"
                + "In the morning two pairs of boots stand on the castle wall, side by side, very well polished. Beat 45 of the Blackguards."),
            ["quest.act3.eclipse-glass"] = ("She Wants to Be Looked At",
                "At night there is a light in every window of the castle. Whoever looks at it for a long time gets up and walks toward it. They are smiling. Ysolde has tied four people to the cart.\n\n"
                + "Marla grinds black glass until you can look through it and see only windows. “Do not look her in the face,” she says. For Marla that is nearly a speech. Bring the stone for it, tent cloth, hoods that come down over the eyes, and bows for the watch."),
            ["quest.act3.three-weapons"] = ("Because Hale Would See It",
                "Nobody shouts “Blade, bow and spell!” any more. You do it all the same, one after the other, every morning, in the snow. You put your left foot too far forward. You always do that.\n\n"
                + "One of the mules stands at the fence and looks at you. It is the big one, Captain, and it looks exactly like her.\n\n"
                + "You pull back your foot. Enemies below level 25 do not count."),
            ["quest.act8.light-for-the-lost"] = ("Paid Out of Her Wages",
                "In the guardhouse all the queen’s orders hang on one nail. Wren can read them now, down to the very first. “Whoever knocks in winter is let in and fed, and nobody asks. Veyra.”\n\n"
                + "In between hangs a small bill. *One stove for the maids’ room. To be paid out of the commander’s wages.*\n\n"
                + "She finds Ashe outside, planting moonpetal beside the road, so that the scouts will find their way back. “I asked you about it,” says Wren, and holds it under her nose. “In the snow!”\n\n"
                + "“That is why,” says Ashe. “It would have been a bribe.”\n\n"
                + "Wren opens her mouth, and shuts it. Then she takes half of the moonpetals. Bring more of them, and warm things for the scouts."),
            ["quest.act8.wraiths"] = ("One Too Few",
                "What walks around the kitchen at night was once a guard, and it has forgotten how one stops. But behind the kitchen door a stove is burning. The old housekeeper has kept it in for strangers, all these years, because nobody ever took back the first order. In the evening she counts her maids.\n\n"
                + "“Two too few,” she says, as she does every night.\n\n"
                + "“Here,” says Wren at the door.\n\n"
                + "The old woman puts her hand over her mouth. She touches Wren’s cheek, the one with the star. Then she looks behind her. “And Lise?” she asks.\n\n"
                + "Wren looks at the floor. “No,” she says. Beat 45 Dusk Wraiths."),
            ["quest.act3.eclipse_queen"] = ("His Hat",
                "He burns. That is the worst of it. He is as warm as a stove, and everything that he touches catches fire, the chairs, the curtains, the table with the plates. He goes from one to the other, as he did every evening, and he bends down to each of them.\n\n"
                + "“Is everybody warm?” he asks with Ansel’s voice.\n\n"
                + "Nobody can say anything to that. Beat him in the Citadel of the Black Sun."),
            // Act 9
            ["quest.act9.cold-stove"] = ("It Is Only Your Fire Now",
                "Wren has cleaned the lamps, all of them, and filled them, and cut the wicks. She says that it has nothing to do with him. Then she put them back into the wagon. Nobody has lit one.\n\n"
                + "“It is only your fire now, Spark,” says Tobin.\n\n"
                + "He has made roast. He always makes too much of it when somebody is missing. Bring him what he needs, and sapphires. They shine a little by themselves, and you do not have to light them."),
            ["quest.act9.rift-watchers"] = ("Eyes on the Road",
                "There are eyes on the road at night, a great many of them, and no faces. They float from one of the old camps to the next. They look for lamps.\n\n"
                + "“They have always found one,” says Ysolde slowly. “Every night. Wherever we were.”\n\n"
                + "Tonight they go right past you, a hand’s breadth over the grass, and find nothing. For the first time in a year everybody is glad that it is dark. Beat 45 Rift Watchers."),
            ["quest.act9.pell"] = ("Empty Hands",
                "The man at the gate is called Pell. He is forty, his ears are red, and he holds out both hands, so that you can see that there is nothing in them.\n\n"
                + "“I carried the candles,” he says. “For thirty years. Nobody looks at somebody who carries a candle.”\n\n"
                + "He sees the star on Wren’s cheek, and he stops talking. He was there. He held the light for it.\n\n"
                + "It gets very quiet. Then Tobin puts a bowl on the table, because somebody has to. Pell has walked through all that snow in house shoes, so bring him a robe, a warm coat, and Frostward Draughts, and swords for the ones who go up with you."),
            ["quest.act9.stalkers"] = ("The Lamp Room",
                "“He had a room in the tower,” says Pell. “Ansel. Quite high up. He wrote there. He always locked it.”\n\n"
                + "The tower stands behind the castle, and you cannot see where it ends. The queen has been having it built for years, so that she can see everybody from up there. Whatever hunts around it at night goes for anything that carries a light. So you go without one. Pell walks in the middle and holds on to Bramble’s coat. He has not noticed yet whose coat it is. Beat 45 Void Stalkers."),
            ["quest.act3.summit-ropes"] = ("His Father’s Hand",
                "The lower stairs are gone. Oakes looks at the place where they broke, and puts his thumb on the wood. Each step is planed in a very particular way, from left to right, and then once back.\n\n"
                + "“That is how he taught me,” he says.\n\n"
                + "He builds ladders for three days and does not ask a single tree if it minds. “Beams of an odd length,” he says from above. “For the bridges. There was no river, was there?” It is quiet below. Bring redwood, rods, and boots that grip."),
            ["quest.act4.ridge-packs"] = ("Somebody Has to Stay Here",
                "Something black grows on the steps and eats through the soles of one’s boots. It takes nightshade against it, a great deal of it, and food for four days.\n\n"
                + "Ghelbak and his forty have gone down into the valley to fetch flour. “I am eighty-two,” says Idda. “I do not climb up towers.” She sits down at her loom beside the fire. There is a cloth on it that nobody has ordered.\n\n"
                + "Wren hangs one of the full lamps beside her, in case she wants it. “I am nearly blind, child,” says Idda. “What should I do with a lamp?” Then she pulls Wren’s scarf straight, first the short end, then the long one. “Well, go on,” she says."),
            ["quest.act3.above-the-clouds"] = ("Hush",
                "On the nineteenth floor an old man is planing a step. “It is nearly finished,” he says without looking up.\n\n"
                + "Oakes takes the plane out of his hand. He strokes the wood with his thumb, from left to right, and then once back. “It is finished, Father,” he says. “You can come down.”\n\n"
                + "One floor higher, in front of a bedroom door, stands a man in a nightshirt and a crown. He has his ear against the wood. “Hush,” says the king. “She is saying something.” Beat him on floor 20."),
            // Act 10
            ["quest.act10.sand-boots"] = ("Cooked by Day, Frozen by Night",
                "“Nobody goes in there for fun,” says Perrin. “By day it cooks you, and by night it freezes you.”\n\n"
                + "“The sand is supposed to be yellow,” says Pell. He has read everything about it, and he cannot wait. He has brought a list of things that he would like to see. Until now he has crossed out *stairs*, though that was never on it.\n\n"
                + "Bring hoods of stormweave, rods to find water, hides for the tents, and Crafter’s Tonic for whoever sews them."),
            ["quest.act10.magus"] = ("Friendly Letters",
                "The Veil Magi carry the queen’s post. There is a letter for everybody, and in every one there is something that is true. Bramble cannot read his. “Good,” he says. Ashe sends hers back unopened.\n\n"
                + "Wren reads hers aloud. *Dear child, you count everybody in the evening. So do I. We would get on so well.* She does not say anything for a while. Then she tears it into ten small pieces, one for each of you, and lights the fire with them. Beat 45 Veil Magi."),
            ["quest.act10.wells"] = ("One Sentence",
                "Bramble lies down, puts his ear to the sand and listens. “Here,” he says. You dig, the two of you, Wren and you, until it gets damp.\n\n"
                + "“Do you know what I want it for?” she asks. She means the gold. “It is not that she falls over dead. If one takes it out of her, she is herself again. For one minute, it says. That is enough.” She throws out a shovelful of sand. “She only has to look at me and say it. *It was not you.* It is only four words. I have an answer, too. I have practiced it.”\n\n"
                + "She does not tell you what it is. Bring supper for the diggers, trousers against the sun, and grand potions, because the way is long."),
            ["quest.act10.night-drakes"] = ("One of Them Wears a Cushion",
                "Night Drakes follow you from dune to dune. One of them wears a saddle with a small embroidered cushion on it, and nobody sits there.\n\n"
                + "“For Ashe,” says Bramble. “In case she gets tired.”\n\n"
                + "Everybody laughs. Then nobody laughs any more, because you can see that it is meant exactly like that. Beat 50 of them."),
            ["quest.act4.deep-ore"] = ("Eleven Words",
                "Oakes has not touched any wood since the tower. He sits beside his father, and they both look at their hands.\n\n"
                + "“I need a crucible,” says Marla. “For gold. It takes cobalt.” She puts something down in front of him. It is the smallest of the seven hammers. “Joss and I made it. For a child. None came,” she says. “It has never hit anything. That is not good for a hammer.”\n\n"
                + "She has never told anybody that. She picks up his pencil from the sand, blows on it, and puts it behind his ear. He leaves it there. Dig cobalt for her, a mountain of it."),
            ["quest.act10.map"] = ("The Queen Under the Sand",
                "Pell has found the temple, in a book, on the back of a recipe. His hand shakes with joy when he draws the map.\n\n"
                + "“She had herself buried in gold,” he says. “All the books say that it was out of vanity.” He turns the page. “But it says here that she counted the bolts herself. From the inside. Who does that out of vanity?”\n\n"
                + "It is dark down there. So bring Moonwort Draughts, and warm things, and supper for the way back."),
            ["quest.act10.neferis"] = ("Is It Still Shut?",
                "Somebody has been here before you. The doors have been broken open, with a great deal of patience, and half of the gold lies on the steps. Beside it stands a small folding chair with an embroidered cushion.\n\n"
                + "“Is it still shut?” asks a voice in the dark. “Please. Say that it is still shut.”\n\n"
                + "Nobody can say it. Then something comes up the steps, very quickly, and it is crying while it comes. Beat Neferis in the Temple of the Buried Sun."),
            // Act 11
            ["quest.act4.ridge-fires"] = ("So That They See Us",
                "A fire on every rock, so that the people behind the gate can see that somebody is out here. You light them, one after the other, and you do not get back down until midnight.\n\n"
                + "Wren keeps the camp’s book now. In the evening she reads out who is where, and what there is still to eat, and what everything is for, loud and clear and from beginning to end. “There are no secret lists any more,” she says. “I do not care if you are bored.” Bring stew, and boots, and swords."),
            ["quest.act11.weavers"] = ("A Wall of Thread",
                "Something spins a wall across the ridge, thread by thread, and it does not even look up while it does it.\n\n"
                + "Wren lays a finger on it. “Bad work,” she says. She stops. That was somebody else’s sentence. She has even said it in the same voice, a little hoarse.\n\n"
                + "“No heart in it,” says Bramble after a while, because somebody has to say how it goes on. Beat 45 of them."),
            ["quest.act4.ward-cloth"] = ("Down in the Corner",
                "The gate is hung with silk, and the ropes that hold it are silk, too. It is so much, and so politely ordered.\n\n"
                + "Wren climbs up at night and feels along the hem, with her eyes shut, down in the corners, where nobody looks. She finds the first one with her thumb. It is a very bad knot.\n\n"
                + "“She has done it everywhere,” says Wren from above. You can hear that she is crying, and that she is laughing. “In every single one. Half a year long!” Bring rods and spidervine, to pull on it when the time comes, and feathers for the arrows."),
            ["quest.act4.cold-stars"] = ("They Only Want to Land",
                "The Dawn Griffins have their nests up there, behind the gate. For years they have not been allowed back to them. They circle over the summit, day and night, and go for whoever stands below.\n\n"
                + "Bramble looks up for a long time. “They are just tired,” he says. He has to hit them all the same, and he says sorry to each one. Beat 60 of them."),
            ["quest.act4.ward-bars"] = ("The Peg",
                "“Everything hangs on one peg,” says Oakes. “Up there, on the left. I drew it myself, for Ansel’s river. I was so proud of it.” He has a mallet in his hand. “I made it so that nobody can ever get it out.”\n\n"
                + "“And?” asks Marla.\n\n"
                + "“And I know how,” says Oakes. He asks the peg if it minds. He waits for the answer, for quite a long time.\n\n"
                + "At night there is a cold light on the summit, and nobody sleeps well in it. An emerald in each tent helps against that. Bring cedar for the ladders, and bows for the ones who cover him."),
            ["quest.act11.many-heads"] = ("All of One Opinion",
                "In front of the gate lies something with nine heads. “That is the council,” says Pell. “The one on the left was the treasurer. He told her that the wall was too expensive.” He counts along. “They all told her the truth, one evening, at one table. She said that they should stay together, since they agreed so well.”\n\n"
                + "“What do they eat?” asks Tobin. He has never yet let anybody bark at him who might only be hungry.\n\n"
                + "He puts down thirty plates. All nine heads look at them, and then all nine say the same word: “More.” Bring basilisk and emberroot, and hides for the ones who carry the plates."),
            ["quest.act3.astral_hydra"] = ("Nine at One Table",
                "The plates are empty. The nine heads lift themselves up in front of the gate, all of them at the same time and to the same height.\n\n"
                + "“Nobody leaves the table,” they say, with one voice. It is quite a friendly voice. One of them has a small white beard, and tears are running into it. It says it all the same. Beat the Hydra in the Starfall Nest."),
            // Act 12
            ["quest.act4.long-dark"] = ("The Patient Is Well",
                "Whatever sits up there drinks the strength of those who come near. Ysolde brews for three days, and she wants every one of you to carry the best that there is.\n\n"
                + "Beside her lies the old book from the castle, the one from her time as a pupil. At sixteen she wrote into it: *The patient is well.* Now she takes up the pen and writes it once more, underneath, with today’s date and another name. “This time it is true,” she says. Bring what she needs, and hoods and trousers against the cold."),
            ["quest.act12.tyrants"] = ("They Have Knelt So Long",
                "They were lords once. They came to pay their respects, and she said that they need not get up on her account. Now they have ice on their shoulders, and crowns on, and they go for everybody who is standing upright.\n\n"
                + "“You can get up,” says Ashe to each of them, before she draws. Not one of them knows any more how one does that. Beat 45 of them."),
            ["quest.act12.ruby-road"] = ("Everybody",
                "It is so bright on the last slope, from the snow, that people walk in circles. Bramble lays a red line, one ruby every ten steps, so that everybody finds the way back.\n\n"
                + "“Everybody,” he says.\n\n"
                + "“She will not come down with us,” says Wren. “If you mean that.”\n\n"
                + "Bramble puts down the next one. “Somebody should lay it for her, too,” he says. Bring him rubies, thick coats, and something hot."),
            ["quest.act4.every-weapon"] = ("Left Foot",
                "You do it once more, all of it, in the snow, in the order in which Hale taught it to you. Ashe stands opposite you, with a new breastplate and the light in it. The mule stands at the side.\n\n"
                + "“Left foot,” says Ashe.\n\n"
                + "You have not put it too far forward. You look down. It is exactly where it belongs.\n\n"
                + "“I know,” says Ashe. “I only wanted to have said it for her.” The mule turns round and goes back to its hay. Enemies below level 50 do not count."),
            ["quest.act4.last-supper"] = ("One Place More",
                "Oakes has built a table, a long one. It is his first piece of work since the peg. Tobin cooks, and Perrin salts, and each of them pours away what the other one has done, until it is right.\n\n"
                + "They have laid places for Idda, and for Hild and Joren, and at the very end one for Ansel. Nobody has said who did that last one. Wren sees it, and goes away. Then she comes back, with a candle end, and puts it on the plate. Bring manticore and swordfish, and a cloth for it."),
            ["quest.act4.sentinel-ledger"] = ("It Is Finished",
                "They built the house, and the gate, and everything up here, and because nobody ever sent them home, they are still standing around it with their tools. They let nobody pass who does not belong to the construction site.\n\n"
                + "Oakes’s father walks up to the first one, with his plane under his arm. He looks at the joints in the steps, very closely, and he takes his time. “That is finished,” he says. “That is good. You can go home.”\n\n"
                + "One of them puts down his hammer. He sits down in the snow and looks at his hands. The others do not believe it yet. Beat 80 of them."),
            ["quest.act4.hollow-throne"] = ("This One Stays Open",
                "It is only a small house. *Lamp House*, it says over the door, in a child’s crooked letters. The door falls shut by itself. It is the hinges.\n\n"
                + "Marla puts her foot in it, and Oakes his shoulder, and Tobin the pot. “This one stays open,” says Tobin.\n\n"
                + "“There you are at last,” says Veyra. “Who would like to begin?”\n\n"
                + "Everybody looks at you. Go in and beat her. Bring the best health potions that Ysolde has taught you to brew."),
        };
    }
}
