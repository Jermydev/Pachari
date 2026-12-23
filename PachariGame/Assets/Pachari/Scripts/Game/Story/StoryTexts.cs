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
                "You have been walking since spring, north, all by yourself. In your pocket you have your father’s flint, and in your head one question. You do not know the name of the person you want to ask. You only know the voice.\n\n"
                + "Everybody you meet is walking the other way. They have carts, and children on the carts, and they do not look back.\n\n"
                + "Tonight it is raining, and you have come to a town. It is called Pachari. Most of its houses have fallen down. But the inn still stands, and there is light in the windows.\n\n"
                + "It is warm inside. Fourteen people sit at the tables and eat soup. You put your last coin on the counter, and for that the innkeeper gives you his last loaf. He has flour on his sleeves and a friendly face.\n\n"
                + "Then the door opens.\n\n"
                + "A young woman is standing in the rain. She is very thin, and she has a dented tin cup in her hand.\n\n"
                + "“Come in, come in!” says the innkeeper. “You are quite wet. Come to the...”\n\n"
                + "She steps into the light, and he stops talking.\n\n"
                + "There is a scar on her cheek. It is as big as a coin, pale and shiny, and the skin stands up around it. It is a small flame in a ring of thorns, deeper on one side than on the other. This was no accident. Somebody held her still and pressed hot iron into her face.\n\n"
                + "Everybody here knows those thorns. They are the queen’s. They are on her flour sacks and on her gates. What has the queen’s thorns on it belongs to the queen, and nobody else may touch it.\n\n"
                + "It gets quiet. Fourteen people look into their bowls. The innkeeper says nothing. He only points at a board beside the door. It is quite new. At the top is the same sign, and below it is written:\n\n"
                + "*Whoever wears this sign on the skin: no bread, no bed, no work.*\n\n"
                + "The young woman puts her hand over the scar. “It is all right,” she says. “I was not hungry.”\n\n"
                + "The innkeeper shuts the door in front of her. He does it very slowly, as if that made it better.\n\n"
                + "You know what a door sounds like when it shuts. You put the loaf under your coat, and you go out after her. You leave the door open.\n\n"
                + "### The ring of stones\n\n"
                + "You do not find her. Behind the town there is a wood, and in the wood stands a very old tree, and under it you find a ring of stones. Somebody once had a fire here.\n\n"
                + "Everything is wet. You kneel down in a puddle and strike the flint. The third spark catches.\n\n"
                + "You sit there alone for a while. It is only a small fire, but it burns.\n\n"
                + "Then something moves between the trees. It is so big that you take it for a tree, too. It is a man. He stops where the light ends.\n\n"
                + "“May I?” he asks. His hands are all scars.\n\n"
                + "You make room. He sits down on the other side, very carefully, so that the log does not break. “Bramble,” he says after a while. It takes you a moment to understand that this is his name.\n\n"
                + "You put wood on, and the fire flares up. Now you can see that there is somebody else. She has been standing there for some time, right at the edge, with her tin cup, and she keeps the cheek with the scar in the dark. It is the young woman from the inn.\n\n"
                + "You hold the loaf out to her.\n\n"
                + "“I was not hungry,” she says again. She says it to the bread.\n\n"
                + "“Sit down.”\n\n"
                + "That was a third voice, behind you. A tall woman comes out of the rain, with a wet blanket over her armor. She takes the loaf out of your hand and breaks it, and breaks it once more. That makes four pieces. She puts one of them down beside the tin cup.\n\n"
                + "You sit quite still. It is not a young voice anymore, and it does not shake. But you know it.\n\n"
                + "That is the voice from behind the gate.\n\n"
                + "The blanket has slipped off her shoulder. There is a sign on the steel, and somebody has tried to scratch it out. You can still see the thorns, and the flame in the middle.\n\n"
                + "The young woman sees it, too. Her hand flies up to the scar.\n\n"
                + "“I know that symbol anywhere,” she says, and there is a knife in her other hand. “I see it even in my dreams. I guess she sent you?”\n\n"
                + "“Nobody sent me here,” says the tall woman. “Not anymore.”\n\n"
                + "Bramble gets up. He sits down again exactly between the two of them, and the log groans.\n\n"
                + "“It is raining,” he says. “Tomorrow.”\n\n"
                + "Nobody says anything more that night. You put a piece of wood on the fire. You have come all this way to ask one question. You do not ask it.",
                "Ghelbak sits down in the grass and laughs until he coughs. Under the loud voice he is thin, and so is everybody behind him. You tell them about it at the inn. Tobin picks up his pot and carries it out of the door and all the way down to the road. The goblins stand in line for it. They have never done that before.\n\n"
                + "So nobody has to stay anymore, and that same evening you pack, all four of you. It does not take long. Wren is ready first. She has nothing to pack. Ashe makes four small heaps out of the gold for the toll, and none of you wants to be the first to take one. “Well, then,” you say to one another.\n\n"
                + "You are carrying the last of the wood to the fence when a rider stops at the door, in black armor. It is cold, and his horse breathes steam. He does not.\n\n"
                + "“Good evening,” he says. He is young. “I am looking for a woman with a scar. A flame in a ring of thorns, burned into her cheek. Have you seen her?”\n\n"
                + "Behind you somebody puts down a tin cup, very quietly.\n\n"
                + "You hardly know her. She has been rude to you for ten days. But you know what it sounds like when somebody asks at a door, and what it sounds like when it stays shut.\n\n"
                + "You shake your head.\n\n"
                + "“Thank you,” says the rider. “The innkeeper has not seen her, either. He salted the soup twice while he told me.” He looks past you to the fire. “I count four bowls,” he says. “And three people.”\n\n"
                + "He waits. Then he takes a board from his saddle and nails it to your fence, with four blows. It is the same one as at the inn. *No bread, no bed, no work.*\n\n"
                + "“That is for all of you now,” he says politely. “Queen Veyra gives you a head start, until the first frost. She likes it when people run.” His eyes find Ashe, who stands very straight beside the fire. “She asks if you are eating well,” he tells her, and rides away.\n\n"
                + "It takes a long time before anybody moves.\n\n"
                + "“Why did you do that?” asks Wren. She has come out from behind the tree. She sounds as if you had taken something away from her.\n\n"
                + "You think about it. “It was cold,” you say.\n\n"
                + "“We cannot take the roads,” says Ashe. “I know where they look.”\n\n"
                + "“How do you know where they look?”\n\n"
                + "Ashe picks up the bowls.\n\n"
                + "Bramble goes to the fence and pulls the board off with one hand. The log at the fire has been wobbling since the first evening. He pushes the board under it, and sits down, and tries it. It does not wobble anymore.\n\n"
                + "Then he unrolls his blanket again. Ashe pushes the four small heaps of gold together. Nobody says “Well, then” now."),
            [2] = ("Under the Hill",
                "In the evening Wren stands at the edge of the wood and counts the lit windows of the town. Since the rider was there, there are fewer every day. People have closed their shutters. When you go down and ask for work, they give it to you through a gap in the door.\n\n"
                + "She has done the other sum, too. One woman alone is hard to find. Four people and a fire are easy. The riders will come with the first frost, and that is not far away.\n\n"
                + "“By then we must be somewhere where no horses go,” says Ashe. She is always right. It makes Wren feel sick how right she is.\n\n"
                + "Then she hears the pan. One blow: somebody is coming.\n\n"
                + "It is Hale, and she has been running, with that knee. “The mine,” she says. “The gate came down at noon. The whole day shift is behind it, eight people. I need somebody with a back.” She looks at Bramble. “I cannot order you. I am only asking.”\n\n"
                + "Nobody has said yes. But Bramble is on his feet already, and he is looking for his boots.\n\n"
                + "So in the morning you all stand in front of the old mine. The gate is half buried, and deep behind it there is a light. It does not flicker. The families sit in the grass and wait. When Wren comes, a woman pulls her child to the other side. She does not look at Wren. She looks at the flame and the thorns that are burned into her face.\n\n"
                + "Wren turns that cheek away, and then she is gone. There is a gap beside the gate, as wide as a cat.\n\n"
                + "After a while she crawls out again, black all over.\n\n"
                + "“They are alive,” she says. “All eight. There is a man with a lantern in there, and he does not let them go. He says that they must wait. It is not safe yet.”\n\n"
                + "“How long has he been waiting?” asks Oakes, the carpenter.\n\n"
                + "Wren thinks of the moss on the man’s shoulders. “It is cold in there,” she says. “You can see your breath. You cannot see his.”\n\n"
                + "There is one thing that she does not tell them. The gap goes on, to the other side of the hill. She could be through tonight, alone. Over there is a road that nobody watches.\n\n"
                + "At supper Bramble gives her the end of the loaf. She likes the end best. She has no idea how he knows that.",
                "The man is on his knees, and he still holds the lantern up. “Not yet,” he says. “Two are still missing.” The gate does not move, and the water is rising. It has reached Bramble’s belt. He has two of the miners on his shoulders.\n\n"
                + "There is the gap.\n\n"
                + "Wren is through it before anybody has said her name. Then she stands in the dark, where it divides. To the left, somebody is calling the names of the day shift. To the right lies the road that nobody watches. It is quite easy. She has done it all her life.\n\n"
                + "She only counts because she always counts. Eight, she thinks. Eight and three and the sergeant.\n\n"
                + "“For Bramble,” she says aloud, so that there is no misunderstanding, and goes to the left.\n\n"
                + "Marla’s big hammer lies on the cart. The wall is the one that Oakes knocked on. She hits it where he said that nobody should touch it. At the fourth blow the stones breathe in, and then the water goes, all of it at once, down the other side and into the valley. It sounds like people clapping.\n\n"
                + "Bramble lifts the gate with his back, and they come out one after the other. Wren counts them. You are kneeling in the frost already, with your flint. When the third one comes out, it burns.\n\n"
                + "One of the miners stops in front of her. He has a small bottle in his hand, an empty one. He knows her voice. Now he sees her face for the first time, and the thorns that are burned into it. He looks at them for quite a while. Then he gives her the bottle.\n\n"
                + "“It was dark in there,” he says. “I have not seen anything.” He goes to the others, and he does not turn around.\n\n"
                + "The man with the lantern has followed them to the gate. The water runs away around his feet. He looks at Wren.\n\n"
                + "“Everybody is out,” she says.\n\n"
                + "“The last two as well?”\n\n"
                + "She has no idea who they are. “Yes,” she says. “They are waiting for you.”\n\n"
                + "He breathes out. This time you can see it, a small white cloud. Then there is only an old coat on the stones, and something black beside it, no bigger than a plum stone.\n\n"
                + "“Go on ahead,” says Ansel. “I will put out the light.”\n\n"
                + "Bramble stands in front of Wren and drips. He looks for words. Then he takes the end of a loaf out of his pocket. It is completely wet.\n\n"
                + "“It was on my way,” says Wren.\n\n"
                + "“Quiet,” says Hale.\n\n"
                + "Below them, in the dark, the water is still running. Now there are lights down there, too. They move about quickly, this way and that.\n\n"
                + "It is the farm. It is the only one with smoke."),
            [3] = ("The Farm",
                "The shovel is too small for Bramble. He digs all the same.\n\n"
                + "You could all be at home by now, at your own fire in the wood. The riders have been there, Hale says, and found cold stones. “They will come back,” says Ashe every morning, “and we are digging a ditch.” Then she takes off her gloves and digs, too.\n\n"
                + "The water from the mine stands knee-deep in Joren’s field. It has taken the winter wheat and all the hens. Joren has not said anything about that. Hild said: “You could have knocked.” Then she showed you the barn.\n\n"
                + "There is a board on it, like everywhere now. *Whoever wears this sign on the skin: no bread, no bed, no work.* Hild has hung her apron over it, to dry.\n\n"
                + "Wren works for three and looks at nobody. “It was my hammer,” she says once.\n\n"
                + "“It was our necks,” says Bramble.\n\n"
                + "On the second evening Hild comes out with a bowl of flour and a cloth. She does not ask. She takes Wren’s chin in her hand, as you do with a child, and turns the cheek to the lamp. The scar is quite white tonight, because of the cold. You can see every thorn. Hild looks at it for as long as she likes. Then she dips the cloth into the flour and pats it on, until there is nothing left to see.\n\n"
                + "“There,” says Hild. “Now I have looked. And there was nothing.”\n\n"
                + "Wren keeps quite still. Bramble has never seen her do that.\n\n"
                + "He sees the flour sack, too, in the kitchen door. The queen’s thorns are on it.\n\n"
                + "“One more night,” says Joren. “The ditch is not finished.” It is finished. Everybody can see it.\n\n"
                + "Bramble looks at Ashe. She has her gloves in her hand. She looks at the road, and then at Wren, who has flour on her nose and does not know it.\n\n"
                + "“One more night,” says Ashe.",
                "Karn sits beside his anvil, and still his left hand feels for the hammer. On the anvil lies a breastplate, half finished. Marla picks it up. She turns it to the light, first one side, then the other, and takes her time.\n\n"
                + "“It is good,” she says.\n\n"
                + "He breathes out, and it is a small white cloud, in all that heat. “You always held it too far forward,” he tells her. Then he sees Wren, and the scar on her cheek.\n\n"
                + "“That is my work,” he says slowly. “I cut it for a ring. The day after she burned you with it, I went to the queen and asked if I could melt it down. She said that I should not work so much.” He looks at the scar as he has looked at the breastplate, first at the deep side, then at the other one. “You moved,” he says.\n\n"
                + "Then he hears what he has said. He does not say anything more.\n\n"
                + "Marla puts out the fire herself. Bramble and the five miners bring the water, bucket after bucket.\n\n"
                + "On the back wall hang shoulders made of wood, one pair for each knight, so that the armor fits. Under each pair there is a name. At the very top hangs one pair alone. Ashe looks up at it, only once, and then she goes and stands so that Wren cannot see it.\n\n"
                + "Bramble cannot read. He does not need to. For twenty years he has looked at people’s shoulders before the bell rang, to see what was coming. He looks at the wooden pair, and he looks at Ashe.\n\n"
                + "She looks back.\n\n"
                + "He carries the next two buckets past her and says nothing. But he takes the wooden shoulders down from the wall, and he puts them into the last of the fire.\n\n"
                + "Outside it is evening, and the snow is melting. None of you has noticed that the winter is over. For the first time in three winters there is no smoke over the crater. People can see that from far away, even from a window in the north.\n\n"
                + "“Now she will come herself,” says Marla. “For the four of you. You should not be sitting in that wood when she does.”\n\n"
                + "“Where do we go?” asks Wren.\n\n"
                + "“To the sea,” says Ashe, much too quickly. “To the bay. There is a village.”\n\n"
                + "“Why there?” Wren looks at the boot.\n\n"
                + "“There are boats,” says Ashe.\n\n"
                + "Bramble puts down the buckets. He knows that village. He has never told anybody that he comes from there."),
            [4] = ("Five Boats",
                "**Bramble** sees the hut before the others do. The door is open. There is only sand inside, and a nail for the nets. He walks past it, with three people behind him who would like to know if he has been here before.\n\n"
                + "“Once,” he says.\n\n"
                + "**Wren** pulls her scarf up over the scar, as she does before every village. An old woman sits on an upturned boat and guts fish. She does it on a board. It is a new board, with the thorns on it, and it says the same as everywhere.\n\n"
                + "“It is a good size,” says the old woman. Her name is Wenna. She looks at the scarf. “You will have to take that down, child. Nobody can eat through wool.”\n\n"
                + "So Wren takes it down. Wenna looks at the thorns that are burned into her cheek, and then she looks at how thin the cheek is. “Two bowls for this one,” she says over her shoulder.\n\n"
                + "**Ashe** counts. Sixty-one people. Nine are old, and two cannot walk. There is no wall, and only one road. If riders come down it, there is only the sea left. Something in her boot presses against her ankle. She sends you home to the town, two days there and two days back, and you bring her Oakes, the carpenter, with all his saws.\n\n"
                + "“We need five boats,” says Ashe.\n\n"
                + "“There are four of you,” says Oakes.\n\n"
                + "“Five. How fast can you do it?”\n\n"
                + "He looks at her for quite a while. Then he goes and asks the first tree if it minds.\n\n"
                + "**You** find the place for the fire. It is on the beach, where you can see it from the water, and there is a ring of stones there already.\n\n"
                + "It is the first warm evening of the year. “The fire is for whoever is still out,” says Wenna. “It has not gone out for forty years.” She thinks about it. “Once. It rained.”\n\n"
                + "You put wood on. That night somebody with very heavy steps gets up and puts more on, and tries to do it quietly. You keep your eyes shut.\n\n"
                + "After that, for the first time since the farm, all four of you sleep.",
                "**Bramble** ships his oars in the middle of the bay, while the waves come in from two sides.\n\n"
                + "“What are you doing?” shouts Oakes.\n\n"
                + "“Waiting,” says Bramble. He holds out his hand over the water. “Get in,” he says. “There is room.”\n\n"
                + "A hand comes up and takes hold of the boat. It holds on for a moment, like somebody who has made it after all. Then the bay lets go of everything that it has held for three years, all at once.\n\n"
                + "**Wren** lies down on the water like on a bed that belongs to somebody else. It works. She even has time to be proud of it. Then the bed is gone, and it is as black as the cistern, and the line runs, and runs, and nobody is holding it.\n\n"
                + "**Ashe** has no line. She opens her buckles from the top down, as soldiers learn it. The breastplate goes over the side, and the shoulder with the scratched thorns. Then she jumps.\n\n"
                + "**You** are the first on land. You put everything that burns on the fire, even the oars. You stand beside it until morning, so that they can see where the beach is.\n\n"
                + "They come in one after the other. Four of the boats are only wood now. Bramble has the end of a line around his hand, and it has gone through the glove. At the other end, in one blanket, sit two people with blue lips.\n\n"
                + "“Ashe,” says Wren.\n\n"
                + "It is the first time. Ashe turns her head very slowly. “What?”\n\n"
                + "“Nothing. I only wanted to see if it works.”\n\n"
                + "One boat still floats. Oakes knocks on it from all sides. “Twelve,” he says. “Fifteen, if nobody breathes in.”\n\n"
                + "Everybody looks at Wren, and she looks at the boat. On the other side of the water nobody has ever seen one of those boards.\n\n"
                + "“The old ones,” she says. “And the ones who cannot run.”\n\n"
                + "So Wenna sits down in the bow, with her fish knife in her lap. “Tam,” she says to Bramble, very quietly. “Your father’s knot.”\n\n"
                + "“It held,” says Bramble. He pushes the boat out until the water is up to his chest. He does not say what did not hold.\n\n"
                + "The young ones go up into the hills, with cork on their cheeks. Up on the cliff the rider turns his horse. He has seen who jumped last night, and for whom.\n\n"
                + "“Come,” says Ashe. “We are going home.” She stops, as if somebody else had said that. She means a ring of stones in a wood."),
            [5] = ("The Crossroads",
                "Ashe has not been without armor for ten years. She still walks as if she had it on. It is so hot that the resin runs down the trees.\n\n"
                + "“Ashe,” says Wren beside her. “Root.”\n\n"
                + "Ashe steps over it.\n\n"
                + "“Ashe. Stone.”\n\n"
                + "She has been doing that since the storm. A name that you do not use gets rusty, she says. The four of you are carrying the empty bowls to the town wall, as you do every evening. Tobin’s basket stands there already, and beside it a second one, and a third.\n\n"
                + "“Those are not for us,” says Wren. “Nobody is that bad at sums.”\n\n"
                + "Then you hear it, far away, over the hills: a clock. It strikes once, very low. On the road a man with a cow stops and looks at the ground until it is quiet again.\n\n"
                + "“What was that?” asks Wren.\n\n"
                + "“Somebody’s hour is over,” says the man. “She gives them an hour’s head start. Old Tock counts it, down at the ford. When it strikes, the riders get on their horses.” He pulls at the rope, and the cow goes on. “It strikes nearly every day now.”\n\n"
                + "They need four minutes, thinks Ashe. Four minutes from the bell to the gate, if the horses have been fed. It used to be seven. Somebody had practiced it with them, the whole winter, until it was four.\n\n"
                + "The cloth on the third basket was loose. She ties it again. Then the one on the second, which was not loose.\n\n"
                + "When it is dark, Hale comes for you. She takes all four of you to the back of the inn, to the cellar door, and lifts her lamp.\n\n"
                + "People are sitting there, on sacks and between barrels, close together, old people, and women with children, and all of them look into the light. They come from the villages that have burned. A small girl is holding one of Tobin’s bowls.\n\n"
                + "“Two hundred,” says Tobin. “There are some in every cellar of the town. Since the spring. By day we shut the doors. We have always been good at that.” He tries to laugh. “Business is good.”\n\n"
                + "“They must get across the ford before that clock strikes for them,” says Hale. “Over there are the hills, and in the hills the young ones from the bay. No horse gets up to them.” She has come up close to Ashe. “There is no other way. Where would you wait for us?”\n\n"
                + "“On the right, among the trees,” says Ashe. “At night. When everybody is in the water.”\n\n"
                + "“Yes,” says Hale. “I was afraid so.”\n\n"
                + "Later Wren puts her blanket down beside Ashe’s. It is because of the wind, she says. There is no wind.\n\n"
                + "Ashe lies awake for a long time and keeps still, so that nothing changes.",
                "The spring breaks, and it is so quiet that everybody in the cellar can hear the river. Old Tock looks at the pendulum. Then he looks at the door.\n\n"
                + "“Supper, Father,” says the young woman there.\n\n"
                + "He gets up. He has to look up to her a little. “You have grown,” he says, astonished. “When was that?”\n\n"
                + "She catches him. She is strong enough for it.\n\n"
                + "“Now,” says Ashe to the others. “While nobody counts.”\n\n"
                + "They take the two hundred across in the dark, the old ones on the rafts, the others along the ropes, one hand on the shoulder in front. The big rope is Bramble’s. He does not let go of it, not for as long as one breath. The water is up to Tobin’s chest. He carries the pot on his head. They have half of them over when there is a whistle in the trees on the right, three notes, the last one a little too high.\n\n"
                + "Ashe knows that whistle. She taught it to him.\n\n"
                + "They come out exactly where she would have come out. In front rides the polite one, who nailed the board to your fence and stood on the cliff in the bay. Kester. Beside him rides a boy of nineteen without a helmet. He is beaming, and he waves to her. He has brought her somebody she was sure to be glad to see.\n\n"
                + "“Four minutes?” asks Hale.\n\n"
                + "“Three,” says Ashe. “He has gotten better.”\n\n"
                + "Hale looks at the people in the water, and at the narrow place where the bank begins. She takes a shield from the cart. Then she takes you by the sleeve and pulls you aside.\n\n"
                + "“Listen, Spark. What I told you last night, on the watch. The cellar, the three men in the yard, the page on the stairs. Her cup.”\n\n"
                + "You nod.\n\n"
                + "“If I cannot do it, you tell her. She will never do it herself. She will only tell the bad half.” Hale lets go of your sleeve. “Three minutes,” she says loudly to nobody. “That is nothing with a bad knee.”\n\n"
                + "“Sergeant,” says Ashe.\n\n"
                + "“Go, Com...” says Hale, and does not cough. “Go.”\n\n"
                + "From the other bank you can see her for quite a long time. She stands where there is room for one, and she shouts at them as she shouts at recruits. The last child is across. Then you cannot hear her anymore. They put her on a horse. She is sitting very straight.\n\n"
                + "“They were waiting for us,” says Wren. She is dripping and shaking. “How did they know? *Ashe.* How did they know that?”\n\n"
                + "Ashe looks across the water at a boy who has stopped waving.\n\n"
                + "“I do not know,” she says.\n\n"
                + "It is the first lie since the storm. The ones before that were easier.\n\n"
                + "Tobin sets down the pot. He looks into it, and then across the river. He puts the lid on, and does not wash it."),
            [6] = ("Commander",
                "On every door in the town hangs a letter, in a very beautiful hand. *I’d so like to know where the four of them sleep. Ten sacks of flour for one sentence. V.*\n\n"
                + "“Nobody has said anything,” Tobin tells you at the town wall. “But the winter is coming, and ten sacks are a winter. I have seen how they read it.” He gives you the basket. “I have read it twice myself.”\n\n"
                + "“They would be stupid not to do it,” says Wren at the fire. She is not even angry. She knows what it is like to be hungry.\n\n"
                + "“Then they must not know it,” says Ashe.\n\n"
                + "So the four of you roll up your blankets and go into the Spiritwood, so that nobody has to be better than they can be.\n\n"
                + "You carry two things in there, and neither of them weighs anything. One is Hale’s tin badge. You found it in your sleeve after the ford. The other one is a sentence. *You tell her. She will never do it herself.* You have tried it out on the way, in front of a mule. It always comes out wrong.\n\n"
                + "There is no path in the Spiritwood. After an hour Bramble walks into the same tree for the second time.\n\n"
                + "“Toll!” says the tree.\n\n"
                + "Something slides down the trunk, with a hat, and with a very old spoon behind its ear. There is more laughter overhead than there are birds.\n\n"
                + "“Ghelbak,” says Wren. “We have nothing.”\n\n"
                + "“I know,” says Ghelbak. “Riders were here. They pay for you. For four. Good money.” He takes the spoon from behind his ear and looks at it from all sides. Forty goblins sit in the branches and hold their breath.\n\n"
                + "“You could have a new spoon for that,” says Wren.\n\n"
                + "“Do not like new spoons,” says Ghelbak.\n\n"
                + "So the goblins take you where nobody has ever come of his own free will, through a stream, under a fallen oak, and three times around a rock, only to be on the safe side. There is a clearing. There are leaves on the ground, all of them yellow. For the first time in a year, Ashe does not say at once where the way out is.\n\n"
                + "“Nobody finds that,” says Ghelbak.\n\n"
                + "That evening Wren sits down beside you. “You have something,” she says. “You have been putting wood on for an hour, and it is burning quite well.”\n\n"
                + "You put wood on.\n\n"
                + "“All right,” says Wren. “Nobody asks.” But she stays there, shoulder to shoulder, until the fire is low.",
                "He fights like Ashe. He does everything that she does, only half a breath sooner. You have brought him to his knees, and he has stood up again, as if nothing hurt. Now it is evening, and Ashe lies on the ground, and his boot is on her sword.\n\n"
                + "“Come home,” says Kester. His face is calm. “Please.”\n\n"
                + "She looks up at him. She has a hand free. You have seen what she can do with one hand. She does not do it.\n\n"
                + "He lifts his arm.\n\n"
                + "There is a gap there, as wide as a hand. Somebody showed it to Wren, on a spoon.\n\n"
                + "She does not make a sound. She is simply there, and then her knife is not in her hand anymore.\n\n"
                + "Kester sits down in the leaves, very much astonished. The helmet rolls away. He has freckles, and he is hardly older than Wren. The frost on his lashes melts. He looks past her, at Ashe, like somebody who has overslept.\n\n"
                + "“Commander,” he says. “You came back.”\n\n"
                + "You can see his breath, a small white cloud. No second one comes. Something black rolls out into the leaves.\n\n"
                + "“Yes, Kester,” says Ashe.\n\n"
                + "A leaf falls, and then another one.\n\n"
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
                + "She nods, like somebody whose sum has come out right. She bends down and wipes her knife on the leaves, first one side and then the other. She unties the scarf from Ashe’s arm, where it is caught, and she is careful not to touch her.\n\n"
                + "Bramble digs. You put your coat over the boy. Ashe goes to his horse. Under the saddle lies a blanket, folded very small. She knows it. She lays it over his knees, and she puts the whistle into his hand.\n\n"
                + "Nobody counts that evening. Nobody says where anybody should sit. When it is dark, something cold falls on your hand. It is the first snow.\n\n"
                + "Bramble collects all the knives and lies down on them. Later, in the dark, he counts them.\n\n"
                + "One is missing."),
            [7] = ("The Knife",
                "Late that night Wren kneels in the snow beside Ashe, with a knife at her throat. The fire is low. Bramble sleeps at last, and his hand has slipped off the knives. Nobody else is awake, not even you.\n\n"
                + "“Well?” says Ashe. Her eyes are open.\n\n"
                + "“How long have you been awake?”\n\n"
                + "“Since you stood up.” Her sword lies beside her hand. She does not reach for it.\n\n"
                + "“Then say something,” whispers Wren. “Say that you only did what you were told.”\n\n"
                + "“I gave the orders,” says Ashe. She speaks up into the snow, and the blade moves a little with every word. “I was sixteen when I swore to her. She had thrown the keys of the old dungeons into the moat. In two hungry years she fed the north from her own kitchen. That was my kingdom, and it was real.”\n\n"
                + "“I scrubbed its floors.”\n\n"
                + "“I know. It did not change in one day. First came a wall, against robbers. Then the North Gate was shut. Then came a list. Every order was only a little worse than the one before, and I put my name under each of them. One winter a family knocked. Nobody passes, that was the order. In the morning there were footprints, going away. Two of them were small.”\n\n"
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
                + "“I had to say thank you to you,” says Wren. Her free hand has gone to her cheek, to the scar. “It was still hot.”\n\n"
                + "“I know. I stood there.”\n\n"
                + "“You let me say it.”\n\n"
                + "“Yes.”\n\n"
                + "Wren has to change her grip on the knife. Her hand is wet. “He only wanted to take you home,” she says. “That boy. He said please. And I...”\n\n"
                + "“I taught him to lift his arm like that,” says Ashe. “And I showed you the gap. That was not you, Wren. Both of those were me.”\n\n"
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
                + "He tries to get up, and he cannot. So Bramble picks him up, as you pick up a child, and carries him the few steps. He is light. He is almost only ice.\n\n"
                + "Hroth looks down for a long time. His lips move. He is counting them himself.\n\n"
                + "“Forty-four,” he says. “My sister’s house. Behind the hill.” He shuts his eyes and sniffs, too. “She burns everything.” He does not open them again.\n\n"
                + "You lay him where he can see it.\n\n"
                + "Then you all look north. It is dark there already, the fields, the roads, the woods. Only the castle is bright. There is a light in every window.\n\n"
                + "“She did that when guests came,” says Ashe. “You could see it from three valleys. Everybody was glad.”\n\n"
                + "“And now?” asks Oakes.\n\n"
                + "“Now it means that she is looking forward to us.”\n\n"
                + "Ansel stands a little to one side with his hat in his hands. The light falls on his face, and he looks like a man who sees his own house.\n\n"
                + "“There is a side door,” he says. “By the kitchen. I still know the way.”\n\n"
                + "Wren stands beside you. She looks at the wall, and at the small dark place in it. “Which of the two were you?” she asks. “The bigger one or the smaller one?”\n\n"
                + "“The smaller one,” you say.\n\n"
                + "She thinks about that. Somebody who sits at your fire tells the queen everything, and nobody has said yet that it is not you. Then she winds the long end of her green scarf around your neck. It is still warm.\n\n"
                + "“Come on, Spark,” says Wren."),
            [8] = ("Are You Warm Enough?",
                "On the second day somebody comes down from the pass behind you, and he clatters. It is Tobin, with the black pot on his back. After him come Marla and Ysolde, and the eight miners of the day shift, and Hale’s biggest mule.\n\n"
                + "“Go home,” says Ashe.\n\n"
                + "“She is *our* sergeant,” says Tobin.\n\n"
                + "“Who is looking after the town?”\n\n"
                + "“Idda,” says Marla. “She has the pan.”\n\n"
                + "At every mile a lantern stands beside the road down to the castle, freshly filled, with a card on it. “Nearly there. V.” Tobin puts them out, one after the other. “A waste of oil,” he says. His hands shake.\n\n"
                + "Wren walks beside Ashe. It does not mean anything. It is only easier to ask from there.\n\n"
                + "Behind the last bend stands the North Gate, two wings of black oak, as high as a mill. The riders use another one, by the stables. This one was for everybody else. Over it hangs a lantern that nobody has lit for years. The wood is scratched, low down, on the outside, where people have knocked.\n\n"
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
                + "Wren turns her head away quickly. She does not want to like this woman again. Nobody has asked her about it.",
                "He is on his knees, and he still wants to get to Wren.\n\n"
                + "He has torn down a curtain. He holds it out to her with both hands, as you hold a blanket for a child, and it is burning from one end to the other.\n\n"
                + "“Are you warm enough?” he asks.\n\n"
                + "“Get back!” shouts Bramble. Ashe has lifted her sword.\n\n"
                + "Wren goes toward him. It is so hot that she has to shut one eye, and the scar on her cheek pulls. She has asked herself all this time what she would say to him, since the moment when he took off his hat. She had a great deal. She had a whole list.\n\n"
                + "He looks at her. There is somebody in there. He is waiting for the answer.\n\n"
                + "“Yes,” says Wren. “I am warm enough.”\n\n"
                + "“Really?”\n\n"
                + "“Yes, Ansel. You can go to bed.”\n\n"
                + "He breathes out. It is a big white cloud, in all that heat. The curtain falls on the stones and goes out, and beside it lies an old man in a coat that is much too big. Something black rolls under the table.\n\n"
                + "Nobody cries. Wren kneels down and buttons up his coat, because it is open, and in the pocket there is something hard. It is the silver matchbox. She has seen it every evening for a year. She opens it. In the lid, on the gold, is the crooked V, and after it, much fainter, there are four more letters. When she learned the first one, she did not see that there were others.\n\n"
                + "*VEYRA*, reads Wren.\n\n"
                + "“It was in the small chest, in her room,” she says. “He took it out again, and then they came for me. *That* is what I stole.”\n\n"
                + "She sits there and holds it in her lap. “I told him to do it,” she says. “Last night. I said: whatever she has done.”\n\n"
                + "You fetch the black thing out from under the table, with the fire tongs, and she lets you put it into the box.\n\n"
                + "At the head of the table a chair has been pushed in, neatly. The queen has not stayed until the end. Hale is gone, too. Only the chain still swings. On the queen’s plate lies a card.\n\n"
                + "*Now I’m alone. So I’ll begin at the top of my list.*\n\n"
                + "You carry him out yourselves. Bramble digs. Oakes makes a board out of the chair, and Wren writes the name on it, all five letters. Tobin has taken off his cap, and so have the eight of the day shift. Ansel knew each of them by name. In the evening you all sit around a fire in the castle yard, and it gets dark, and it gets darker, and it takes a while before anybody notices what is wrong.\n\n"
                + "Nobody has lit the lamp."),
            [9] = ("Who Lights the Lamp?",
                "Bramble sits where the wind comes from. It is dark in the castle yard, and nobody does anything about it. The lamp stands on the ground in the middle, and everybody looks at it as if it had said something.\n\n"
                + "“When did you see it?” asks Ysolde.\n\n"
                + "“What?” asks Tobin.\n\n"
                + "“With her. That something was wrong.”\n\n"
                + "It takes a while.\n\n"
                + "“She drank tea,” says Ysolde. “My teacher had already closed the curtains. I was sixteen. I wrote down that the patient was well.”\n\n"
                + "“I sold her nails,” says Marla. “Then more nails. Then locks.”\n\n"
                + "“She came down to us once and shook hands with everybody,” says one of the day shift. “Our hands were black. The next time she had gloves on.”\n\n"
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
                + "Then somebody does answer. It is you, and you have to clear your throat first.\n\n"
                + "“I told him the way,” you say. “Into the Spiritwood. He wanted to know where he should hang the lamp. I told nobody else.”\n\n"
                + "The fire is very loud.\n\n"
                + "“He asked me if I was warm enough,” says Wren after a while. “I said yes. Every time.”\n\n"
                + "Bramble moves over. It is the windy side, but there is room for two. You come around the fire and sit down beside him.\n\n"
                + "Then there is a knock on the open gate, very polite, and everybody jumps up. A man in house shoes is standing in the snow.\n\n"
                + "“I beg your pardon,” he says. “I believe that I have run away.”",
                "The king has sat down against the door, and his crown is crooked. There is no cloud in front of his mouth. “I cannot hear it,” he says. “She was holding my hand. She said something, the whole time, and I was so tired.”\n\n"
                + "Pell takes off his cap. “I stood beside the bed, Majesty,” he says. “With the candle. She said: Stay. Night after night. It was only that.”\n\n"
                + "“Oh,” says the king. “Only that.” He takes off the crown and puts it down beside him, like a cap that you do not need indoors. “I would have liked to,” he says.\n\n"
                + "Behind the door there is no bed anymore. There is Ansel’s table, and everything on it is in order. The last sheet has no address. Wren reads it aloud. *I found it in the mine. It keeps them alive for the last thing that they wanted, and nothing else is left of them. It lets go when they have it. But she wanted me never to leave her, and that is never finished. If somebody takes it out of them, they are themselves again, for one minute. Only gold holds it. Never touch it with the bare hand: it takes hold of whatever you are missing. I could not do it.*\n\n"
                + "“Gold,” says Oakes. “Not what is on the coins.” Wren looks into the lid of the matchbox. “And not this,” she says. “It is as thin as a breath.”\n\n"
                + "From the window you can see everybody, that is what the tower was built for. The town is no bigger than a hand, and beside it lies the wood.\n\n"
                + "“There is no smoke,” says Wren.\n\n"
                + "It is four days’ walk. You do it in two.\n\n"
                + "The whole town is standing between the trees, and nobody has a hat on. They have waited for you. Somebody has laid a blanket around Idda’s shoulders. The loom is still moving a little, because of the wind. She has put her head on her arm, as if she were tired. On the cloth there is a fire, and four people around it, and behind them, quite small, a town with a light in every window. Two of the four do not have a face yet.\n\n"
                + "In the snow there are tracks, light ones, small ones. They go to the east.\n\n"
                + "“Idda sent her the wrong way,” says Ysolde. She has to say it twice.\n\n"
                + "Bramble digs. He says the names while he does it, aloud this time, one for each shovel, and Hild, and Joren, and Ansel. Then: “Idda.” He lifts the shovel again. He opens his mouth, and nothing comes, and he stands there with the shovel in the air. It begins at his hands. Then all of him shakes, all that there is of him, and he makes a sound that nobody has ever heard.\n\n"
                + "Somebody has him by the left arm. Somebody has him by the right one. They are much too small for it, both of them. They hold on to him all the same.\n\n"
                + "“Salt,” says Bramble. “They called him Salt. He wanted it on everything. He got up again and again. *Once more,* he said. I broke his leg.”\n\n"
                + "Tobin has carried the pot out here, because he did not know what else he could do. It falls into the snow.\n\n"
                + "“His ear,” says Tobin. “The left one.”\n\n"
                + "“A piece was missing.”\n\n"
                + "“That was a dog,” says Tobin. “He was six.” He comes up to Bramble. He is half as wide. Everybody holds their breath. “And then?”\n\n"
                + "“I carried him. Until it got light. Until I found a healer.”\n\n"
                + "Tobin nods. He goes on nodding. Then he picks up the pot, and fills a bowl out of what is left in it, and he takes the salt, a whole handful, and another one. He holds it out to him with both hands, and the tears are running down into his collar.\n\n"
                + "“Eat,” says Tobin.\n\n"
                + "It must taste terrible. Bramble eats all of it. Wren and Ashe have not let go of him yet. Across his back they are holding each other’s sleeves, too, and neither of them has noticed."),
            [10] = ("The Gold",
                "The last house before the desert has a red door, and you can smell the bread half a mile away.\n\n"
                + "Tobin has come along with you, because of that door. He has been walking faster and faster since the morning. Now, thirty steps away from it, he stops. “You go,” he says to you. “I have forgotten how to do it.”\n\n"
                + "You knock. It has become easier.\n\n"
                + "A man opens, with flour up to his elbows and a bad leg. A piece of his left ear is missing. He looks at you, and then at Wren, and at the thorns that are burned into her cheek. There is a board on his wall, too. He reads it, as if to make sure. Then he limps to the shelf and begins to count out loaves.\n\n"
                + "“That is six,” says Wren. “There are five of us.”\n\n"
                + "“I can count,” says the baker. “Somebody always comes later.”\n\n"
                + "Then he sees who is standing behind her.\n\n"
                + "It gets very quiet in the shop. Bramble has taken off his cap. He turns it around in his hands, once, and once again. His mouth moves, but there is nothing in it.\n\n"
                + "“Once more?” says the baker slowly.\n\n"
                + "Bramble shakes his head.\n\n"
                + "“It hurts when it rains,” says the baker. “It never rains here. That is why I live here.” He holds the first loaf out to him, over the counter. “You carried me the whole night and did not say one word. I have always wanted to know what you are called.”\n\n"
                + "“Tam,” says Bramble.\n\n"
                + "You have never heard him say that to anybody else.\n\n"
                + "The door opens a second time. Tobin stands there, with the black pot under his arm, as if he had only been out for water. His eyes are red. “It does need salt,” he says. “The soup. I have thought about it.”\n\n"
                + "Perrin looks at him from top to bottom.\n\n"
                + "“And for that,” he says, “you needed ten years?”\n\n"
                + "“I wrote you a letter,” says Tobin, and holds it out to him. It has only three words. Perrin reads them for a long time.\n\n"
                + "The sixth loaf is still lying on the counter. You go outside, because the shop is small. You leave the door open.",
                "Neferis sits on the steps of her own grave, very upright. One of her hands is shaking. She holds it tight with the other one.\n\n"
                + "“I beg your pardon,” she says. “That was not I. Or it was. One never quite knows, that is the difficulty.”\n\n"
                + "“What did you do?” asks Ashe. “When you noticed it?”\n\n"
                + "“I had a girl beaten. She had broken a jug. It did me good.” Neferis says it as you give a date. “I ordered all this the same evening. It is not hard, if one does it the same evening.”\n\n"
                + "Ashe looks at the floor.\n\n"
                + "“We need the gold,” says Wren. “All of it.”\n\n"
                + "“For another one?”\n\n"
                + "“Yes.”\n\n"
                + "Neferis looks at the scar on her cheek. “So she did not do it the same evening,” she says. “If you take it, there will be nothing left that holds me.” Her hand has come loose. It is moving toward Pell’s throat, slowly, and she fetches it back, as if she were ashamed of it. “Take it,” says Neferis. “Quickly. And then you shut the door. There is a good one, of stone.”\n\n"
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
                + "On the way home a sheet of paper hangs on the red door. *Gone home. Perrin.* Wren reads it aloud twice, because it is such a good sentence.\n\n"
                + "Then you come over the last hill, at night, and there is the town. On all thirty poles lamps are burning. There is a light in every window, for the first time, in every single one. Wren stands still and counts them, and then she takes hold of Ashe’s sleeve. “All of them!” she says. “Look! All of them!”\n\n"
                + "She is glad for as long as one breath.\n\n"
                + "Nobody hits the pan.\n\n"
                + "The town wall has been swept clean, and in the middle lies a card. *Welcome home.* In the bakery the dough is still rising. In the inn the soup is warm, and all the chairs have been pushed in, neatly. On every door hangs another one, with a name, and below that: *Supper on the summit.*\n\n"
                + "In the smithy the crucible stands in the coals, red-hot and empty. On the anvil lie the smallest hammer and a strip of paper. *Thin. Slowly. Count.*\n\n"
                + "The last card hangs in the wood, beside your fire, on the pole with the lamp. The oil was for nine nights, and they are long past. Somebody has filled it up again. You take the card down.\n\n"
                + "*What a lovely idea, that lamp. I’ve fetched everybody you love. Do come. V.*\n\n"
                + "You read it until Wren takes it out of your hand. It was your idea.\n\n"
                + "She goes back to the smithy. She has never held that hammer. You can hear it the whole night, thin and slow, and a voice that counts."),
            [11] = ("The Gate",
                "A table stands beside the road to the summit, in the middle of the snow. It is laid. The soup is still warm, and in front of every plate stands a card with a name. There are four of them. *Wren. Bramble. Spark.* Ashe’s chair has armrests.\n\n"
                + "“None for me,” says Pell. He sounds almost offended.\n\n"
                + "Two miles farther up stands the next one. Fish, this time. The candles have not even burned down.\n\n"
                + "You all walk past it without a word. Then you hear it, from behind, a quiet and very thorough noise. Since the pass Ghelbak has been following you again, ten steps behind, with all forty, and with Hale’s big mule, because nobody else was left to feed it. Now the goblins have gone from place to place, and there is nothing left on the first table, not even the cards.\n\n"
                + "“Not poisoned,” says Ghelbak after the third plate. “Needs salt.”\n\n"
                + "Wren laughs until she has to hold on to the pot on Bramble’s back. It does all of them good. Then she stops very suddenly, because she has thought of who always says that.\n\n"
                + "Toward evening you see the gate.\n\n"
                + "Ashe knows gates. Her family kept one for five generations. This one is as big as a hill, it stands across the whole summit, and something is wrong with it. It takes her a moment. She has never seen that before.\n\n"
                + "“The bolts are on the outside,” she says. “And somebody has beaten them flat. Nobody can draw them again.”\n\n"
                + "It is not there to keep anybody out.\n\n"
                + "You have gone up to it. Ashe sees how you put your hand on a beam, and then on the next one. All of them are of one odd length.\n\n"
                + "“That is maple,” you say. “From the Spiritwood. I cut that.” You go on a few steps. “And this is Oakes’s road.” Somebody has taken it up on the pass, plank by plank. You do not take your hand away. “It was for bridges.”\n\n"
                + "“Yes,” says Ashe. “My wall was against robbers.”\n\n"
                + "And now you can hear them, on the other side, a good many voices. They are singing. It is a song for somebody’s birthday, and they get stuck in the same place every time, and begin again from the start.\n\n"
                + "Wren shuts her eyes. Her lips move. “Fifty-three,” she says. “That is all of them.”\n\n"
                + "“She makes them do that,” says Pell. “As long as they sing, nobody can leave the table.”\n\n"
                + "Ashe looks at her own hands. She has commanded three hundred people. She has always known what to do with a gate.\n\n"
                + "“Tell me what I am to do,” she says to the others.\n\n"
                + "That is new. Everybody begins to talk at once.",
                "The nine heads lie side by side in the snow. “We have to tell you something, Majesty,” says the one with the beard, all by itself, very clearly. “It cannot go on like this.” There is a small white cloud, and then eight others, one after the other, each a little different.\n\n"
                + "Behind the gate they are singing. They get to *high on the left*. This time they do not begin again.\n\n"
                + "It is quite still. Then you hear a hammer, once, and the peg flies out as if it had been waiting for it.\n\n"
                + "“Now!” shouts Wren. Bramble and the goblins hang on the vine and pull. Down in the corner, everywhere at the same time, half a year of very bad knots comes undone.\n\n"
                + "The cloth falls down like snow off a roof. Behind it Ashe has her back against the gate already. It groans, and it moves, and it opens as wide as a person.\n\n"
                + "“You first,” she says to you, between her teeth. “Get them.”\n\n"
                + "It is a long table. On top of it, between the plates, stands Oakes, with a hammer from Marla’s apron. There are fifty-three people, and all of them have paper hats on. And every one of them has a flame in a ring of thorns on the cheek, drawn with the soot of the candles. They look at you with their eyes wide open, and nobody dares to get up.\n\n"
                + "You go to the nearest one and pull out his chair for him. You have flour on your sleeve then. It is Tobin.\n\n"
                + "“It is open,” you say.\n\n"
                + "That is all it takes. A chair falls over, and then all the others. They run, and stumble, and carry one another. An aunt of Marla’s has a fish fork in her hand and looks as if she would use it. Perrin limps out into the snow and says to everybody he meets: “It *did* need salt. All of it.” Over their heads the last griffins come in, and land.\n\n"
                + "“Forty,” counts Wren beside the gate. “Forty-one.” She touches each of them on the shoulder. Now she has seen the thorns. She looks from one cheek to the next, and she loses count. That has never happened to her before.\n\n"
                + "“Forty-two, forty-three,” says one of the day shift, very quietly, in passing.\n\n"
                + "“Is Hale there?” asks Wren. She has to clear her throat. “Has anybody seen Hale?”\n\n"
                + "“She has to hold the ladle,” says an old man. “Up in the house.”\n\n"
                + "“Fifty-one,” says Wren. “Fifty-two.” The gate is getting heavier. Ashe’s boots slide back, a hand’s breadth, and she pushes them forward again. She has once held a gate shut, for one night, and it was not nearly so hard as this."),
            [12] = ("The Top Button",
                "“What color was the dress?” asks Wren.\n\n"
                + "“Blue,” says Ashe.\n\n"
                + "“How many tries did you need for the bow?”\n\n"
                + "“Five. It was a crooked bow all the same.”\n\n"
                + "Wren nods. She writes nothing down. She keeps looking at the hole in the steel, and at what comes and goes behind it.\n\n"
                + "It is the third morning. The old ones and the children have been taken down into the valley, with the goblins, and with one drum. The others are still sitting around your fire, below the last slope, and nobody has asked them to: Tobin and Perrin, Marla, Oakes and his father, Ysolde, Pell, the day shift. Up there you can see a house, a small one, with a lamp in the window.\n\n"
                + "“We have nothing anymore,” says Oakes. “I only want to say it once. The gold is gone.”\n\n"
                + "Everybody looks somewhere else, so as not to look at Wren.\n\n"
                + "“I did that,” says Wren. “I would do it again.” Her voice is rough. “I will never hear that sentence now. I have thought about it for three nights, and I have noticed something.” She pokes about in the embers. “I would have liked to hear it. But I am not waiting for it anymore.”\n\n"
                + "“The queen has Hale,” says Tobin.\n\n"
                + "“She will write a new list,” says Ysolde.\n\n"
                + "“She will stand up again,” says Bramble. “Every time. I know how that is.” He looks into his bowl. “I do not know what to do then.”\n\n"
                + "It is quiet. Marla has something wrapped in a cloth on her knees. She unwraps it. It is a breastplate, plain, without thorns, and high up in the middle it has a small round window of glass, set in silver.\n\n"
                + "“So that it can see,” says Marla.\n\n"
                + "Ashe takes off the old one. It is dirty, and the blood has dried on it, and it has a hole in it. She does not throw it away. She lays it in the snow, next to Wren’s bag, and puts on the new one, and Wren does up the buckles for her, over, under, and through. She does that as quick as a shuttle.\n\n"
                + "“Well, then,” says Wren.\n\n"
                + "Nobody has said that since the first autumn, when all four of you had packed, and then you stayed. Everybody gets up.",
                "You have beaten her three times. She gets up, and not one hair is out of place.\n\n"
                + "“That was really quite good,” says Veyra to you. “Once more?”\n\n"
                + "“Do not hit her anymore,” says Bramble.\n\n"
                + "He has gone pale. He looks at her as he must once have looked at a boy with half an ear. “She cannot stay down,” he says. “It does not let her. You can hit until it gets light.” He drops his fists. He walks over to her and puts his arms around her, from behind, and holds her. He does not squeeze. He just does not let go. That is what he did the very first time, when he was eleven and so afraid.\n\n"
                + "“How funny,” says Veyra.\n\n"
                + "Then the lights go out. The candles go, one after the other, from the door to the table, and the stove, and last of all the lamp in the window. It is so dark that Wren cannot see her own hand.\n\n"
                + "“I hate that,” says a voice. It is a small one.\n\n"
                + "One light has not gone out.\n\n"
                + "It is purple, behind a little round window, and it comes and goes. It moves through the dark. It comes nearer.\n\n"
                + "“What have you got there?” asks the queen. “That’s mine.”\n\n"
                + "“No,” says Ashe. “Yours is cold.”\n\n"
                + "Two hands feel for it. They lie down on the glass, as you lay your hands on a stove when you come in from the snow. Then it is dark, because the light is underneath.\n\n"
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
                "A woman stands in the dark and scratches at the sign on her steel shoulder, until the flame in it can hardly be seen anymore.\n\n"
                + "A boy is supposed to keep watch outside her room. He has fallen asleep. She lays a blanket over his knees, very slowly, so that her armor does not creak. Then she goes to the horses.\n\n"
                + "She has never left a post before. She does not look back."),
        };
        public const string PrologueEnd = "Four people, and four doors. It takes some years, and a great deal of rain, until they sit at the same fire.";

        public static readonly Dictionary<string, (string title, string text)> Quests = new()
        {
            // Act 1
            ["quest.woodcutting.first-chips"] = ("Wet Wood",
                "In the morning everybody goes on, each one alone. You walk behind the tall woman and practice your question. You do not get far. There is only one road, and a goblin chief sits on it with his band. He wants a toll, a thousand gold a head. None of you has that. An hour later you are all back at the fire.\n\n"
                + "“Then we stay here until the road is free,” says the tall woman. Her name is Ashe. She has counted the gaps between the trees. “We need a fence before dark. Goblins come at night.”\n\n"
                + "“I can build one,” says Bramble. “I need twenty pine logs for it. Pine is straight.” He looks at the nearest tree as if he were sorry already. “Can you cut them for me?”"),
            ["quest.mining.first-vein"] = ("The Smithy in the Rain",
                "The fence holds. In the night something giggles outside, and goes away again.\n\n"
                + "“Now we need gold for the toll,” says Ashe. “The town pays for work. One of us has to go down and ask.”\n\n"
                + "The young woman points at the scar on her cheek. She is called Wren. Bramble looks at his hands. Ashe pulls the blanket over her shoulder. Then all three of them look at you.\n\n"
                + "So you go into the town. In front of a smithy without a roof stands Marla Flint, the smith. The rain has washed out her hearth.\n\n"
                + "“With twenty-five stones I can build a new one,” she says. “No hearth, no nails, no roofs. Take them from the hill. The ones from the creek burst. I cannot pay much, but I pay.”"),
            ["quest.act1.first-fight"] = ("Something in the Grass",
                "The watchtower stands halfway between the town and your wood. Sergeant Hale keeps watch there, with four people, one bad knee, and a voice that opens doors.\n\n"
                + "“Scouts,” she says to you. “There, in the high grass. They are counting us for their chief. If they tell him how few of us can hold a shield, he will be here tonight, and then the whole town pays. Chase away five of them for me, and he has to guess.”\n\n"
                + "Something giggles. A pine cone flies into the wood.\n\n"
                + "“Ow,” says the wood.\n\n"
                + "Between two trees stands Wren, with the pine cone in her hair. Hale sees her, and forgets what else she wanted to say."),
            ["quest.fishing.cast-and-catch"] = ("Two for Everybody",
                "The loaf is gone, and there are four of you at the fire.\n\n"
                + "Bramble sits by the creek and fishes. He used to fight in the pits, and people walk around him in a wide circle. When he thinks that you are not listening, he says sorry to a trout.\n\n"
                + "“Two for everybody,” he says. “That is eight. And seventeen for the inn. They pay for fish there.” He turns the trout over in his big hands. “I went down myself. They closed the shutters.” He moves over, so that there is room for you. “Twenty-five. Will you carry them?”\n\n"
                + "In the evening Ashe counts the gold for the toll. It is enough for one. Nobody asks which one."),
            ["quest.herbalism.first-bundle"] = ("The Healer’s Question",
                "After the rain half the town is coughing. In the apothecary Ysolde Fenn, the healer, counts her jars twice and gets the same bad number.\n\n"
                + "“I need twenty bunches of mint,” she says. “Then everybody gets hot tea tonight, before the cough turns into a fever. It grows along the creek.” She puts a small bag aside. “That is enough for four cups. I do not know for whom.”\n\n"
                + "At the door she calls you back. “The young woman with the burn on her cheek. Ask her something for me. Does the scar still pull when it is cold?”\n\n"
                + "You ask. Wren waits for the joke. It does not come. Nobody has ever wanted to know that.\n\n"
                + "“Yes,” she says."),
            ["quest.farming.first-harvest"] = ("No Thorns on the Sack",
                "Tobin Reed, the innkeeper, pays you for the fish and does not look at you. He is the one who shut the door.\n\n"
                + "“Does the rain come through, out there?” he asks the fish.\n\n"
                + "“Yes,” you say.\n\n"
                + "He wipes the counter. It is clean already. “Queen Veyra’s thorns are on every sack of flour,” he says. “Whoever bakes with it may only feed the people she allows. I want flour from a field of my own. Three sheaves of wheat are enough for the first bread. Then nobody can tell me whom I may feed.”\n\n"
                + "His field is full of stones. Get good enough with the pickaxe to break them, and plant his wheat. It grows by itself."),
            ["quest.cooking.first-supper"] = ("Eighteen Bowls",
                "“Eighteen bowls,” says Tobin. “Fourteen people eat at the inn tonight, and I have one pot and two hands. Can you help me cook?”\n\n"
                + "“Fourteen,” you say.\n\n"
                + "“I have never been good at sums.” He fills four bowls first, up to the brim, and puts them into a basket with a cloth over it. That is against the law. The fourteen look at him, and then they go on eating, a little louder.\n\n"
                + "“You bring them back tonight,” says Tobin. “House rule. The pot is washed when the last one is back.”\n\n"
                + "It is midnight when you bring back the bowls. He is still sitting beside the pot."),
            ["quest.act1.scout-hoods"] = ("The Old Man With the Lamp",
                "Every evening Ansel, the town’s lamplighter, goes from lamp to lamp with his silver matchbox. He hangs the last one on the old tree beside your fire.\n\n"
                + "“So that whoever is still out there finds us,” he says. “My girl hates the dark.” Then he looks at the four of you. “The rain runs down your necks. You need chicken leather hoods, one for each, and fifteen cotton cloths to line them. And forty chicken feathers, that is a pillow for everybody.” He coughs a little. “But those big mushrooms, the duskcaps, knock over my light. If you could chase away six of them?”\n\n"
                + "“He lit the lamps in the castle,” says Wren later. “He is all right. He was the only one who cried.” She does not say when."),
            ["quest.smithing.first-shift"] = ("Which Way Should It Open?",
                "Your fence is finished, but it has a hole in it, where everybody goes in and out.\n\n"
                + "“That needs a door,” says Marla at the smithy. “Twelve copper bars, for the hinges and the bolt. And two copper helmets for Hale’s people, then you owe me nothing. Copper is all that I have. Iron is for people you want back.” Eight mind goblins sit on the way to the copper. They have to go first. “Which way should it open?”\n\n"
                + "“Ashe says: Out.”\n\n"
                + "“And what do you say?”\n\n"
                + "“In,” you say.\n\n"
                + "Marla looks at you for a while. Then she makes hinges that go both ways."),
            ["quest.act1.bows-for-the-wall"] = ("Iron Boots",
                "In the market sits Idda, the weaver. She is very old and can hardly see, but at night she hears everything that goes past.\n\n"
                + "“Iron boots,” she says. “And nobody breathing in them. Everybody who runs away from the queen comes down this road. She knows that, too.”\n\n"
                + "“Hale has four people on watch,” says Idda. “Bring them four pine spears for what comes close, and four roughwood bows for what does not. And bring me twelve linen cloths, so that I can wrap the grips. They slip when it rains.”\n\n"
                + "Then she gives you a green scarf. “For the one who stops in front of every house at night. She walks like a question. One end is longer, so that somebody else can have it, too.” She listens. “You are standing on one leg, child. Go on, go home.”"),
            ["quest.act1.medics-shelf"] = ("Good Bottles",
                "In the morning a box of old bottles stands on the town wall. Somebody has washed them, twice. Nobody has seen who it was.\n\n"
                + "“Those are good bottles,” says Ysolde, and puts both arms around the box. “Tell her that.”\n\n"
                + "Then she gets serious. “Somebody will have to go to that goblin on the road, and he will not listen. Before that I want fifteen minor health potions on my shelf. Twelve common fillets for broth, because whoever loses blood has to eat. And water and glass, twenty of each, so that I can fill new bottles when these are empty.”\n\n"
                + "You tell Wren what Ysolde said.\n\n"
                + "“I do not know what she is talking about,” says Wren. Her sleeves are wet."),
            ["quest.combat.goblins-at-the-gate"] = ("Twenty in the Bushes",
                "“About twenty goblins sneak around between the town and your wood,” says Hale at the watchtower. “If you go for the chief on the road, they will stand behind you. So they have to go first. Keep a potion where you can reach it.”\n\n"
                + "Then Ashe comes out of the trees with a bucket, and Hale’s heels knock together, all by themselves.\n\n"
                + "Ashe shakes her head, only a little.\n\n"
                + "“My knee,” says Hale, and talks about the weather.\n\n"
                + "In the evening Ashe counts the gold for the toll again. Now it is enough for three. Nobody asks which three."),
            ["quest.act1.three-ways"] = ("Three Ways to Fight",
                "“One of the chief’s people has a shield, one of them flies, and one of them laughs at steel,” says Hale. “You must learn three ways to fight before you meet him. Ten wins with a blade, ten with a bow, ten with a spell. And learn to take a blow.”\n\n"
                + "It is broad daylight, and Wren has come out of the wood. She holds the dented tin cup under Hale’s nose. “You gave me this,” she says. “Down there, when I woke up. You can have it back.”\n\n"
                + "“Keep it,” says Hale. “It is not mine.”\n\n"
                + "“Whose is it, then?”\n\n"
                + "“Blade, bow and spell!” shouts Hale at you, so loud that the crows fly up. You have not done anything."),
            ["quest.act1.last-stand"] = ("The Toll on the Road",
                "This morning Ghelbak, the goblin chief from the road, stands in the inn. He slams one of the queen’s boards on the counter. He cannot read, but he knows what it pays for a burned cheek.\n\n"
                + "“A thousand gold a head!” he roars. “Or give me the girl with the scar, and the road is free! For the whole town!”\n\n"
                + "For three weeks no flour has come through, and no salt. Everybody looks into their bowls. It is quiet for much too long.\n\n"
                + "“No,” says Tobin, and nobody is more surprised than he is.\n\n"
                + "So there is only one way. Fight through Ghelbak’s Camp and beat him. Then the road is free, for the town and for the four of you."),
            // Act 2
            ["quest.act2.deep-veins"] = ("Which Wall Holds?",
                "“Eight people are behind that gate,” says Marla. She has come up from the smithy with all her hammers. “But if we pull at it, the hill comes down on them. First I must know which walls still hold. Dig along the gate, forty times, a little everywhere. Where it sounds hollow, nobody may stand.”\n\n"
                + "“Crooked shafts,” says Oakes, and straightens the first prop.\n\n"
                + "In one wall there is a black vein that Marla has never seen before. She takes her hand away from it.\n\n"
                + "“Not that one,” she says."),
            ["quest.act2.fertile-ground"] = ("Two Carrots Too Many",
                "Below the hill lies a farm, the only one with smoke over the roof. You tell Hild, the farmer, about the eight people.\n\n"
                + "“What fits through a gap as wide as a cat? A small bottle. Bring me twenty of them, and ten carrots, then I will make soup, and that one can carry it in.” She means Wren, but she looks at the stove. “I have not looked at your cheek, girl. So nobody can say that I have.”\n\n"
                + "Then she puts in two of her own.\n\n"
                + "The bottles need corks, so practice carving. And soup without meat is only hot water, so practice with your snares.\n\n"
                + "“They said thank you,” says Wren afterward. “It was dark in there.”"),
            ["quest.act2.clear-the-highway"] = ("Clear the High Road",
                "“The families want to bring blankets to the mine,” says Hale. “But there are bandits on the road, about twenty, and they take the blankets away from them. Clear the road for me.”\n\n"
                + "The bandits wear a tin badge inside their coats. They used to be road guards. Now Queen Veyra pays them for every burned cheek that they report. Hale has the same badge, and she takes no pleasure in this.\n\n"
                + "“I was lucky on a road once,” says Wren. “There was a horse behind me, at a crossroads. It stopped. Then it went the other way.”\n\n"
                + "“Lucky,” says Ashe, and is busy with a strap."),
            ["quest.act2.palisade"] = ("Props and Rope",
                "“When the gate goes up, the hill will want to sit down,” says Oakes. “So I need props, a hundred and fifty birch logs. The town pays for every one. Birch groans before it breaks. And Idda needs a hundred flax for the rope that Bramble will pull on. It must be cut well, or the rope will be bad. Practice both.”\n\n"
                + "You sleep in the empty miners’ houses now. At night something walks around them and tries the doors. In the morning there is frost in its footprints.\n\n"
                + "“Nobody passes,” says Ashe to the watch. Then she looks as if the words tasted bad.\n\n"
                + "You are carrying a log past her, and you drop it."),
            ["quest.act2.winter-coats"] = ("The First Frost",
                "In the night there was frost, two weeks too early. So the head start is over. Everybody knows it, and they all dig a little faster.\n\n"
                + "“The day shift went in there in their shirts,” says Marla. “When they come out, they are wet, and it freezes. Eight pig leather hoods, one for each of them. And ten of linen, for us out here. My own tools have to stay at the gate, so make two bone awls first, for the sewing.”\n\n"
                + "The woman who pulled her child away hands out the linen ones. The last one she puts down in front of the gap, and looks the other way.\n\n"
                + "In the evening Wren counts aloud who is at the fire. “Three,” she says.\n\n"
                + "“You have forgotten one,” says Bramble.\n\n"
                + "“No,” says Wren. Ashe goes on eating."),
            ["quest.act2.marsh-wings"] = ("Wings over the Marsh",
                "“Your birch logs do not get to the mine,” says Hale. “The carts come through the marsh, and the marsh has teeth. Bloodwings, about twenty. I have lost two mules there. Without props nobody can lift that gate. Can you clear the way before dark?”\n\n"
                + "Bramble sat with the third one for an hour, until it stopped shaking.\n\n"
                + "“It was tired,” he says.\n\n"
                + "In the evening Wren crawls out of the gap with eight empty bottles. “One of them asks me every day what I look like,” she says.\n\n"
                + "“And what do you say?” asks Bramble.\n\n"
                + "“Busy,” says Wren."),
            ["quest.act2.potions-for-the-watch"] = ("One Loaf",
                "At night a man comes out of the marsh and knocks at Ysolde’s door, with a lantern in his hand. “The queen gave it to me, and an hour’s head start,” he says. “She was so polite. Thank you.” He says thank you after everything, and his fingers do not open anymore.\n\n"
                + "“What have you done?” asks Ysolde, the healer.\n\n"
                + "“I sold a woman a loaf. I did not see the thorns burned into her cheek. One has to look.”\n\n"
                + "“Sixty chamomile, so that he can sleep,” says Ysolde. “And twenty small health potions for the mine. Fill a cauldron. It brews by itself.”\n\n"
                + "You tell it at the fire. Wren gets up and goes. You find her at the gap in the hill, with her bag on her knees, and you sit down beside her."),
            ["quest.act2.hot-meal"] = ("The Lamp on the Pole",
                "“Twelve people sit in front of that mine and will not go home without their own,” says Tobin at the inn. “They have to eat. One harvest medley for each. Twenty bass for the ones who dig. And two hazel rods, so that they can fish and have something to do with their hands. Hazel splits easily, so practice with the axe first.”\n\n"
                + "In the market Ansel, the lamplighter, is cleaning his best lamp. He is going to hang it on a pole at the mine. “For whoever comes after us,” he says.\n\n"
                + "“A lamp also shows where people are,” says Idda at her loom, and twists her rope.\n\n"
                + "“That is what it is for, dear,” says Ansel, and trims the wick."),
            ["quest.act2.dam-wolves"] = ("Wolves on the Dam",
                "Above the mine the water stands as high as a house, behind an old wall. “It is dripping into the mine already,” says Oakes. “I have to know if that wall holds. But there are fifteen wolves up there, and I cannot look at a wall while something bites me.” When they are gone, he knocks on the stones. “It holds. As long as nobody touches it here.”\n\n"
                + "Halfway across Wren turns around. Ashe is standing at the very back already, with her sword drawn, and behind her come the wolves.\n\n"
                + "“You could have said something!”\n\n"
                + "“You would have run,” says Ashe. “On wet stones.” She is right again."),
            ["quest.act2.stormglass-finale"] = ("The Man With the Lantern",
                "The props stand. Bramble pulls the rope, and the gate goes up as high as his shoulders. The four of you run in, and Hale after you. Then it comes down again.\n\n"
                + "A man stands in black water up to his knees, and his lantern does not shake. Behind him, on a ledge, sits the day shift, eight people in a row.\n\n"
                + "“Not yet,” he says. “Two are still missing.”\n\n"
                + "Hale looks for the small cloud in front of his mouth. There is none. “He died a long time ago,” she says quietly. “He just has not noticed.”\n\n"
                + "He will not let anybody out, not in a hundred years. So beat The Lantern Warden, and bring the eight home."),
            // Act 3
            ["quest.act2.watch-bows"] = ("How Deep It Is",
                "The day shift has come out to the farm, all eight, with shovels. It is because of the field, they say. None of them looks at Wren’s scar, and each of them says good morning to her.\n\n"
                + "“Something came out of the mine with the water,” says Joren, the farmer. “It lives in my ditch now. Nobody digs there alone. I need eight birch bows, one for each of them, and three hundred copper arrows. Six long hazel rods, so that we can feel how deep it is. And a hundred and fifty turkey hides for the boots. That water is ice.”\n\n"
                + "In the morning Ashe’s wet boots stand on a dry stone. Somebody has put them there. Bramble looks at the sky."),
            ["quest.act2.road-kits"] = ("A Light for the Door",
                "“There are six of us in this house now,” says Hild. She counts Joren and herself, and the four of you. “Six pig leather coats, then, and six linen robes to wear under them. Three geode picks, the kind that Wren thought up. The old ones have gone down the valley, with the hens. And forty small health potions, because you stand in ice water the whole day.”\n\n"
                + "She gives Wren a pair of gray socks. “They scratch,” she says.\n\n"
                + "In the evening Ansel comes by with his lamps. He hangs one of the good ones over the door and lights it with his silver matchbox.\n\n"
                + "“So that you have a light when you come home,” he says."),
            ["quest.act2.ridge-watch"] = ("Bow and Spell on the Ridge",
                "Hale has come to the farm. “No rider for four days,” she says. “I do not like that. They must be somewhere. From the ridge you can see the whole north road. Will you go up and look?”\n\n"
                + "“Up there everything stays out of reach of a sword,” she says. “So 25 wins with a bow, and 25 with a spell. Nothing below level 8, that is only chasing crows. Learn to take a blow, and practice with the pickaxe. The path is full of rocks.”\n\n"
                + "From the top you see the bridge. Black riders stand on it, in a row. They are not looking for tracks. They are waiting.\n\n"
                + "“For what?” asks Wren.\n\n"
                + "Ashe is running already."),
            ["quest.act2.forge-armor"] = ("Where the Armor Comes From",
                "For the first time since the fish Bramble walks through the town by day. One shutter after the other closes. This time he does not notice it. He goes to the smithy.\n\n"
                + "“Where do the queen’s riders get their armor?” he asks. He has washed his hands three times.\n\n"
                + "“From one forge,” says Marla. “In the crater.”\n\n"
                + "“Then we put it out,” says Bramble.\n\n"
                + "Marla clears her anvil. “Iron is for people you want back,” she says. “Thirty iron bars, that is armor for the four of you. Iron boots, four pairs. Ten bottles of Clear Mind, for whoever keeps watch.” Then she looks at a paper on the wall. “And sixty iron ore for the queen. If the town does not send it, her riders fetch it. Ansel keeps that list. It is for her bridges, she says.”"),
            ["quest.act2.before-the-mine"] = ("One Cabbage",
                "The town has come to the burial, but only to the far end of the field. They see Wren, and nobody has put flour on the scar today.\n\n"
                + "Then an old man walks to the middle, puts a cabbage on the ground, and goes back without a word.\n\n"
                + "Tobin picks it up as if it were made of glass. “I need ten more of these, for soup,” he says. “Twelve hand pies, for the four of you and the eight from the mine. And water. The mine has spoiled every well in the town but one, and that one is deep. So two hundred hemp for a longer rope, and two hundred and fifty cow hides for waterskins.” He looks across the field. “Today we eat together. Even if they stay over there.”"),
            ["quest.act2.reed-lurkers"] = ("Something in Your Boot",
                "At your fire in the wood Wren draws a map of the way to the crater. It goes through the bog. She has marked every place where something moved. She holds it out to Ashe. “Is it right?” she asks.\n\n"
                + "“Yes. Twenty-five of them,” says Ashe. “Marla’s cart cannot get past as long as they sit there. They have to go first.”\n\n"
                + "“You have something in your boot,” says Wren.\n\n"
                + "“A stone.”\n\n"
                + "“Since Tuesday?”\n\n"
                + "Then the reeds get up. You know that shape from Joren’s ditch. The Bog Lurkers used to live down by the sea, and they look as if they were running from something."),
            ["quest.act3.ash-cloaks"] = ("Ten People",
                "“I am coming with you,” says Marla. “The man at that forge is called Karn. He is left-handed, and he burns his porridge. When I was twelve, he put me on a box, so that I could reach the anvil.” She has never said so much about anybody.\n\n"
                + "“Behind his door the air burns,” she says. “So everybody needs a cow leather hood, and one of hemp under it, ten of each. Twenty oak staves, two for each, because the ground is thin there. And thirty medium health potions against the burns, three for each. One cauldron is slow. The shop sells a second one.”\n\n"
                + "“We are five,” you say.\n\n"
                + "Marla points over her shoulder with her thumb. There stand five of the day shift, with their hats in their hands. Nobody has asked them."),
            ["quest.act2.cave-stingers"] = ("Forty-One, Forty-Two",
                "The way to the crater goes through the Ancient Caves, and crystal golems stand in it. “Twenty,” says Marla. “They were not here when I was small. The five with the water buckets cannot come through as long as they stand there.”\n\n"
                + "Then the lamp goes out. It is quite dark, and something scrapes over the stone. Somebody begins to count under her breath, to have something to hold on to. “Forty-one. Forty-two.”\n\n"
                + "Somebody else is counting, too, on the other side, exactly the same numbers.\n\n"
                + "When the lamp burns again, Wren and Ashe look at each other. They both shut their mouths. Then the big crystal beside them gets up."),
            ["quest.act3.kiln_king"] = ("Only This One",
                "He stands at the anvil with his back to you. For three winters he has not put the hammer down. Every knight who rode over that bridge wears his steel.\n\n"
                + "“Only this one,” says Karn. “Then I am done. It is not good yet.” Along the wall lie three hundred that were not good, either.\n\n"
                + "“Master,” says Marla.\n\n"
                + "He does not hear her. He will not stop by himself, and as long as his fire burns, the queen has armor for every man."),
            // Act 4
            ["quest.act2.steel-and-silk"] = ("Twelve in Each",
                "“Sixty oak logs for each boat,” says Oakes. “That makes three hundred. And fifty hemp cloths for five sails.” He has never built a boat. He draws one in the sand in one night, and it is right. “Six oak rods, one for every boat, and one for Bramble, or he will take mine.”\n\n"
                + "“And eight iron breastplates,” says Ashe, “for the ones who watch the road while we build.” Then she asks how many people fit into a boat.\n\n"
                + "“Twelve,” says Oakes.\n\n"
                + "“Fifteen?”\n\n"
                + "“If nobody breathes in.” He waits, but she does not tell him why she asks."),
            ["quest.act3.crater-camp"] = ("Tea With Honey",
                "At night bells ring under the water, and people get up in their sleep and walk toward them. Ysolde has come from the town to help. She sits on the beach with a rope and holds on to whoever comes past.\n\n"
                + "“Twenty every night,” she says. “When they wake up, they need a hot goat curry. Thirty medium health potions, because they walk over the rocks. And I burn two hundred thyme against the bells.” That wants a big fire, so practice with your axe.\n\n"
                + "You stay up with her. “My teacher once gave a queen one night to live,” she tells you. “In the morning she sat up in bed and drank tea. With honey. He never understood it.”"),
            ["quest.act3.crater-wings"] = ("Behind the Leg",
                "Karn’s fire is out, and what lived in its warmth is hungry now. The Ash Drakes come down as far as the goats. “About thirty,” says Wenna. “Today they take the goats, and tomorrow the children. Go up there and chase them away, will you?”\n\n"
                + "Bramble stands in front of the huts with an oar. Something holds on to his trousers. It is a boy, quite a small one, and he has not run away from him. He has run behind him.\n\n"
                + "When you come back, the drakes have been gone for an hour, and Bramble is still standing there. He does not dare to move his leg."),
            ["quest.act3.silk-road"] = ("A Line to Hold",
                "“Whoever is out on the water must feel that somebody holds the other end,” says Idda at her loom in the market. “Bring me fifty silk cloths. I will twist lines for them, ten for each boat.”\n\n"
                + "“And an anchor for each,” says Marla across the street. “Sixty steel bars, twelve for each.”\n\n"
                + "When you come back to the bay, the first boat is floating. Twelve people go out in it to try the lines. They want a cow leather coat each, and twenty-five people on the beach want venison skewers, because it will be late.\n\n"
                + "Bramble will hold Wren’s line. Ashe says that she does not need one, and they leave it at that."),
            ["quest.act3.living-ash"] = ("It Is Looking for Its Smith",
                "When you come into the town, nobody is in the street. Karn’s ash has risen and come down the road from the crater. It walks from house to house and stops in front of every stove.\n\n"
                + "“It is looking for its smith,” says Marla. She goes to meet it, alone, with her biggest hammer over her shoulder. She does not need it. “He has finished,” she tells it.\n\n"
                + "Some of it lies down then.\n\n"
                + "“The others do not believe me,” says Marla. “I count thirty-five. If they find a stove with a fire in it, the whole street burns. Can you help me?” It is the first time that she has asked anybody for something that she did not pay for."),
            ["quest.act3.tidal-boat"] = ("Somebody Else’s Bed",
                "“Three boats float now,” says Oakes. “But they have no masts and no oars. For that I need four hundred yew logs. Three people stand at the front of each boat, against the serpents. That is fifteen yew spears, and fifteen pairs of deer boots, which do not slip. And a hundred silk cocoons for more rope.”\n\n"
                + "Wren cannot swim. When she was small, she had to scrub the cistern under the queen’s kitchen, and sometimes nobody held the rope. Now she lies down on the water between the rocks, as stiff as a plank, and sinks.\n\n"
                + "“You fight it,” says somebody above her. “Lie down on it like on a bed that belongs to somebody else.”\n\n"
                + "When Wren looks up, there is nobody there.\n\n"
                + "“You floated for ten breaths,” you say, when she comes out."),
            ["quest.act3.deep-provisions"] = ("V",
                "“Nobody goes to sea hungry,” says Wenna. “Twenty-five forgefire pies, five for each boat. Four hundred deer hides to cover the boats. Ten silk hoods for the ones at the oars. And sixty eels, one for everybody.”\n\n"
                + "“There are sixty-one of you,” you say.\n\n"
                + "“I do not like eel,” says Wenna.\n\n"
                + "Ansel has come, too, because boats need a light. In the evening he teaches Wren to read. In the lid of his silver matchbox, on the gold inside, somebody has scratched a crooked letter, very low, as a child does it.\n\n"
                + "“V,” says Wren. “For what?”\n\n"
                + "“For very old,” says Ansel, and shuts the box.\n\n"
                + "Then she writes a name on every pie. One says ASH. Ashe looks at it for a long time, and then she eats around the letters."),
            ["quest.act3.harpy-cliff"] = ("A Village Full of Thorns",
                "For three days the rider has stood on the cliff. Now he comes down, very politely, and asks for a woman with a flame and a ring of thorns burned into her cheek.\n\n"
                + "They are all on the beach, sixty-one people, and everybody has a flame in a ring of thorns on the cheek, drawn with a burnt cork. The boy has one on each side. Wenna goes on gutting fish.\n\n"
                + "He looks along the whole row. For a moment his mouth moves, as if he had once laughed at such things. Then he looks at the boats. “Five,” he says to Ashe. “I would not wait for better weather.”\n\n"
                + "Up on the cliff he wakes the harpies.\n\n"
                + "“Thirty-five,” counts Ashe. “They have to go, or no boat gets out.”"),
            ["quest.act3.drowned_crown"] = ("Wait for Me",
                "“No ship has left this bay in three years,” says Wenna. “It is not the weather. It is Maris.”\n\n"
                + "She used to run the ferry. When they shut the gate in the north, she took people across at night and never asked for a name. One evening a very friendly woman came on board, and that night the boat went on without Maris. “Wait for me,” she called. They could hear it up in the huts.\n\n"
                + "There is a voice under the water. It still says that, and it holds on to every boat. “Somebody has to go down and make her let go,” says Wenna."),
            // Act 5
            ["quest.act3.water-through-fire"] = ("The Wrong Shoulder",
                "Marla has come out to your fire, with a measuring string. She measures Ashe twice. “More steel,” she says. “And ten people go into the ford first and hold the ropes. They need ten steel breastplates, and ten Stoneskin Draughts, because the river throws stones. Sixty quartz to mark the way, it shines in the dark. And twenty goose stews for the cellar.”\n\n"
                + "A boy from the bay has come, two days on foot, with something that was in his father’s net. It is Ashe’s old shoulder piece, with the scratched flame and thorns on it, and he gives it to Wren by mistake. She weighs it in her hand. The creek is right there.\n\n"
                + "“Here,” says Wren, and gives it to Ashe. “It is yours.”"),
            ["quest.act3.reef-watch"] = ("Low Tide",
                "“Hale wants me for the big rope at the ford,” says Bramble. “First I have to go to the bay.” You and Wren go with him.\n\n"
                + "In the hut he hangs the rest of the line on the nail where the nets used to hang. Then he goes out to the reef and looks at the water. Wren sits down beside him.\n\n"
                + "“I let go of the line,” he says at last. “One moment.”\n\n"
                + "“I know,” says Wren. “And then you did not.”\n\n"
                + "In the drowned tower the bells are ringing again. A few of Wenna’s people have come back to their huts, and they cannot sleep. “It is only crabs,” says Bramble. “About thirty. Will you help me? Then they can sleep.”\n\n"
                + "At home he goes to Hale’s cart and takes the big rope."),
            ["quest.act5.long-weave"] = ("So Much, and So Politely",
                "“Twenty people will stand in the water the whole night and carry the old ones across,” says Idda in the market. “Silk trousers next to the skin and deer chaps on top, then they do not freeze.” The path down to the ford is full of rocks, so practice with your pickaxe, too.\n\n"
                + "Then she sighs. “And a thousand boar hides for the queen. It is on Ansel’s list, for the bridges in the north.” She sews covers out of them until her fingers shake. “Bad work,” she says to each of them, a little hoarse. “No heart in it.” And in every one she ties a knot, down in a corner, where nobody looks.\n\n"
                + "“That is wrong,” you say.\n\n"
                + "“Yes,” says Idda. “I have woven before for somebody who ordered so much and so politely.”"),
            ["quest.act5.cold-ford"] = ("Warm Enough",
                "Today the clock has struck twice, and in the evening there is no bed left in Ysolde’s back room. “Half of them have burns,” she says. “They cannot go through cold water like that. I need a hundred large health potions, and two hundred and fifty rosemary for the salve. And two hundred people need firewood, and something green to eat. Get better at both.”\n\n"
                + "When their village burned, a rider asked them if it was warm enough. “The queen would like to know,” he said.\n\n"
                + "Wren has carried the rosemary in. A woman with two children looks at the scar on her cheek. Then she moves over, so that there is room on the bench.\n\n"
                + "“Does it hurt?” asks the smaller one.\n\n"
                + "“Only when it is cold,” says Wren."),
            ["quest.act5.black-riders"] = ("Stop",
                "“Thirty-five tide serpents in the river,” says Hale at the ford. “I cannot send anybody into the water.”\n\n"
                + "While you fight them, Ashe walks along the bank, among the trees on the right. She finds a scout there, alone. Then he lies on his back, and his helmet rolls away, and he is nineteen years old and breathing like a horse.\n\n"
                + "“I ran,” he says. “I ran the whole night. You never said stop.”\n\n"
                + "Ashe has her sword at his throat. Nobody sees them.\n\n"
                + "“Stop,” she says, and puts it away. “Go home.”\n\n"
                + "He laughs, and he is crying, too. He runs off between the trees as if he had been given a present."),
            ["quest.act3.springs-and-oil"] = ("Supper, Father",
                "Beside the ford stands the house with the clock. As long as it strikes, the riders know when to come. Old Tock has locked himself in with it. His daughter wants to stop it.\n\n"
                + "“For that I need new cogs, eighty silver bars,” she says to you. “A hundred silver ore for the weights. And it takes eight people to hold the pendulum. It swings as high as a head, so eight silver helmets. Silver lies deep. Practice with your pickaxe.”\n\n"
                + "Then she puts his supper in front of the door, as she has done every evening since she was small. “I had the fever,” she says. “He asked the queen for one more hour with me. She gave it to him.” She straightens the spoon. “I am eighteen now. He has not noticed yet.”"),
            ["quest.act5.short-days"] = ("Three Nights Without a Lamp",
                "“The old ones cannot walk through that river,” says Oakes. “I am building rafts, out of a thousand yew logs. And Tobin wants twenty-five smoked boar ribs and thirty corn, for the last evening in the cellar. The ten Plant Food are for his empty field.”\n\n"
                + "Ansel has a fever. For three nights nobody hangs up a lamp, and nobody thinks of it. They are quiet nights. No boots, no frost. Even Ashe sleeps, sitting up, with her mouth open.\n\n"
                + "On the fourth evening he stands at the old tree again, as white as a sheet. “One has to keep on,” he says.\n\n"
                + "“Go to bed!” says Wren. “Anybody would think that they pay you for it.” Everybody laughs, Ansel, too."),
            ["quest.act3.clock_king"] = ("One More Hour",
                "“Tonight,” says the daughter. She has the silver cogs in her apron, and she opens the cellar door for you. “I can only get at the clock when he lets go of it. He winds himself up again, so you will have to do it three times. Please do not hurt him more than you must.”\n\n"
                + "“Not now,” says Old Tock without turning around. “I am with my daughter. We still have an hour.” There is nobody with him. On the chair beside him hangs a child’s coat.\n\n"
                + "He winds up the clock, and then he winds up himself. “Only one more hour,” he says. “She is so small still.” Beat him three times, until the spring breaks."),
            // Act 6
            ["quest.act3.hollow-lanterns"] = ("Light That Nobody Sees",
                "You still go to the town for bread, and Idda can hear from your steps that you have leaves in your boots. “It must be dark where you are now,” she says. “I will weave you a cover for the lamp. Nobody can see it from ten steps away. For that I need sixty frostlace cloths, and a hundred frostlace for the thread. Marla can make the frames out of six silver breastplates. And take twenty pepper sausages to the goblins. They took you in.”\n\n"
                + "Ansel strokes the cloth with his thumb. “But then nobody will find you,” he says unhappily. “Where should I hang the lamp now?”\n\n"
                + "You tell him the way. He is the only one you tell."),
            ["quest.act6.thorns"] = ("Thorns That Walk",
                "The trees at the edge of the Spiritwood have pulled up their roots.\n\n"
                + "“Goblins may pass,” says Ghelbak. “Deer may pass. You not.” He counts on his fingers, and then on somebody else’s. “Forty trees. No hole, no bread. No bread, no soup.” He looks at you very seriously. “Make a hole.”\n\n"
                + "“They were good trees,” says Bramble. He goes along behind you and says sorry to each one of them."),
            ["quest.act6.goblin-guests"] = ("Boots for Guests",
                "“Forty goblins?” says Tobin at the inn. “And not one of them has shoes on? In this cold?” He rolls up his sleeves. “They hide you, so they are my guests, even if it is their wood. I pay. Thirty fletcher’s pasties. Eighty pike, two for each. Forty pairs of fox boots, small ones, and wide in front. And maple rods, six of them, you said that they want to learn to fish.”\n\n"
                + "They were afraid of Bramble for one whole day. Now the small ones sit on his boots at the stream. When one of them catches something, all of them say sorry to it, in a chorus."),
            ["quest.act6.black-line"] = ("In Front of Your Feet",
                "Every time you come back with the bread, arrows come out of the undergrowth. Every one of them lands in front of your feet.\n\n"
                + "“Nobody misses that well,” says Ashe. “They want us to go away.”\n\n"
                + "“They want us to stay alive,” says Wren. “That is not the same.”\n\n"
                + "The rangers have been sending people out of this wood for years, before the riders come. They have forgotten how you do that with words.\n\n"
                + "“About forty,” says Ashe. “They only listen to somebody who has beaten them. I would rather have them beside us than behind us.”\n\n"
                + "The next morning one arrow stands in the ground beside your fire. A hare is tied to it."),
            ["quest.act3.winter-store"] = ("Nearly Finished",
                "“It is on Ansel’s list again,” says Oakes in the market. “Fifteen hundred maple logs for the queen’s bridges, all beams of one odd length. She does not pay, but I do. And I need sixty obsidian bars for saws, because maple eats iron. They must be forged well, so practice first.”\n\n"
                + "In the evening he has a letter from his father on his left knee and the list on his right one. “My father writes that they need beams up there,” he says to you. “For his tower. Of an odd length.” He laughs, but not as if it were funny. “There must be a good many people who need beams.”\n\n"
                + "Then he folds up both of them. Good work is good work."),
            ["quest.act6.light-in-jars"] = ("What the Stag Wants",
                "The white stag has not lain down in more than ten years. He runs through the wood in a circle. You tell Ysolde about it.\n\n"
                + "“Tie something over my eyes,” she says. “Then I cannot tell anybody the way.”\n\n"
                + "In the clearing she takes off the cloth and feels along his side, very slowly. Something black sits there, no bigger than a plum stone. “Somebody tried it out on an animal first,” she says. “A thousand lavender, picked well, so that he sleeps for once. Fifty greater health potions for the wound. Fifteen frostlace hoods for whoever holds him, against the thorns.”\n\n"
                + "“What does it hold him by?” asks Bramble.\n\n"
                + "“What does a stag want?” says Wren. “To get away.” She pulls her blanket tighter."),
            ["quest.act6.moonlit-herd"] = ("It Is Out Before She Can Stop It",
                "The herd runs behind the white stag, because it has never learned anything else, and last night it ran through the place where the small goblins sleep. “Thirty,” counts Wren from a tree. “Somebody has to stop them before it gets dark.”\n\n"
                + "Then the branch breaks, and Ashe catches her by the scarf.\n\n"
                + "“Thank you,” says Wren. It is out before she can stop it.\n\n"
                + "You would think that nobody could be frightened by that. But Ashe lets go of the scarf as if it had burned her. “Do not say that,” she says. “Not to me.”"),
            ["quest.act3.antler_saint"] = ("Good Morning",
                "In the morning no bird sings. The white stag has broken out of the thicket and stands trembling in the clearing, and behind him, between the trees, stand the black knights, shoulder to shoulder.\n\n"
                + "“Good morning,” says Kester. He speaks to Ashe as you speak to somebody whose name you have forgotten on purpose. “The queen says that you may come home, deserter. The others may go. The one with the scar stays with me.”\n\n"
                + "“No,” says Ashe.\n\n"
                + "“No,” says Bramble.\n\n"
                + "“No,” says Ghelbak up in his tree, and nobody is more surprised than he is.\n\n"
                + "Kester draws his sword. He will not go away without the two of them."),
            // Act 7
            ["quest.act7.black-glass"] = ("One Question a Day",
                "You are back at the old ring of stones. “There is no sense in hiding,” says Ashe. “Somebody tells her every time.” The road to Hale goes north, and golems of black glass stand on it and turn everybody back. “Forty of them,” she says to you. “They have to go, or Oakes’s cart cannot get through.”\n\n"
                + "Wren does not speak to her. But once a day she asks her one question, and goes away with the answer, like a dog with a bone.\n\n"
                + "“Kester,” she says today. “What was he like?”\n\n"
                + "“He laughed at everything,” says Ashe. “I put him on the night watch, so that the others stayed awake.” For a moment she almost smiles. “He could not whistle. He always got the last note too high.”\n\n"
                + "Wren nods."),
            ["quest.act3.lowland-winter"] = ("No Smoke in the Lowlands",
                "A woman from the lowlands stands in the inn and asks what it costs to warm her hands. The riders have taken the fire out of all the stoves there. “Nobody stays warm without her,” she says. “That is what they told us.” She says it as if it were a bill that you have to pay.\n\n"
                + "“It costs nothing,” says Tobin. Then he takes you aside. “Fifteen houses. Fifteen fox coats and fifteen pairs of frostlace leggings, so that one from each can go out and fetch wood. A hundred and fifty pieces of hawk leather for the roofs. And twenty-five roasted hawks. They have eaten nothing hot for a week.”\n\n"
                + "You take your flint and go from stove to stove. Ashe carries the wood. She has not asked if she may."),
            ["quest.act7.ash-road"] = ("A Road on Top of the Snow",
                "The snow on the pass is as high as a house, and behind it is Hale.\n\n"
                + "“We cannot dig through,” says Oakes in the market. “So we go over it. Fifteen hundred ash logs, then I can lay a road on top. A hundred pieces of obsidian under the planks, like teeth, or they slide. And ten obsidian shields to walk behind, with a hundred and fifty pieces of owl leather between them. The wind takes people along up there.”\n\n"
                + "He has asked Ansel about those beams of one odd length. “There is a river as wide as that,” said Ansel, and drew it for him, with every stone. Oakes was so ashamed that he drew him the bridge for it. It hangs on one peg, high on the left. He tells everybody about that peg."),
            ["quest.act7.fever"] = ("Seven Oranges",
                "The winter fever is in the town. “Seven are ill,” says Ysolde. “Eighty taimen for broth. Sixty moonweave cloths, to cool them. Twenty-five fish platters for the people who nurse them. And ten Hunter’s Draughts for those who hunt in this cold, or I will have seventeen.”\n\n"
                + "In the morning a basket stands on the step of the inn, with a card in a beautiful hand: “Do get well. It’s no fun otherwise.” There are oranges in it. Seven.\n\n"
                + "“She guesses well,” says Oakes. Nobody looks at you, and they take a good deal of trouble over it.\n\n"
                + "Every night somebody washes the bowls of the sick, behind the inn. Wren looks out of the window. It is Ashe, on her knees in the snow, with red hands. Wren does not mention it."),
            ["quest.act7.last-camp"] = ("What Was She Like?",
                "Tomorrow you go up to the pass, the four of you, Oakes with his planks, and Ansel, who knows the castle.\n\n"
                + "“After this there is only ice,” says Tobin. “So take twenty-five bear roasts. Fifteen hundred moonreed for mats, and two hundred pieces of bear leather on top, or you sleep in the snow. And six briar rods, for the fish under the ice.” He salts the soup twice.\n\n"
                + "“What was the queen like, before?” asks Wren. Today she asks everybody.\n\n"
                + "“She always put her hand into the wool,” says Idda.\n\n"
                + "“She sang when she thought that nobody heard her,” says Ashe from the door. “It was terrible.”\n\n"
                + "“We had to sing on her birthday,” says Wren. “*High in our hearts.* Every year.”\n\n"
                + "“She hated the dark,” says Ansel, and trims the wick."),
            ["quest.act7.gargoyles"] = ("Mind the Step",
                "“They sit on both sides of the path, all the way up,” says Oakes. He has a plank on each shoulder. “Forty of them. When somebody goes past, they push. I have no hand free. Can you go ahead?”\n\n"
                + "From the ridge you can see it for the first time: a wall, and in the wall a gate, very small from here. You stand there a little too long.\n\n"
                + "“Is that it?” asks Wren. It is the first thing that she has said to you alone since the stairs.\n\n"
                + "You nod.\n\n"
                + "Around you stone heads turn. “Mind the step,” says one, in a friendly voice. “It would be such a pity.” Wren takes hold of your sleeve, and does not let go of it until you are down again."),
            ["quest.act3.winter_king"] = ("Nobody Gets Through",
                "In the pass lies a king under the ice, with his whole guard around him. The queen once asked him for soldiers. He said no, and when she came to fetch them, he lay down here, in the snow, across the only road to his valley. It is also the only road to Hale.\n\n"
                + "“Nobody gets through,” says Hroth, and gets up. His beard breaks like glass.\n\n"
                + "“We do not want to go to your people,” says Ashe.\n\n"
                + "“They all said that,” says Hroth.\n\n"
                + "She takes you aside. “I know this kind,” she says. “He will get up again. And once more. You will have to beat him three times.”"),
            // Act 8
            ["quest.act8.marching-supper"] = ("Guests With a Drum",
                "Forty goblins, farmers from the lowlands, a few old road guards: they have all come along behind you, and nobody has told them to. “Nobody paid us, either,” says Ghelbak.\n\n"
                + "“An army marches on its stomach, and goblins have two,” says Tobin, and puts the pot on your fire. It has not been washed since the ford. “Thirty elk dumplings for tonight. Thirty pumpkins, that is soup for two days. And a hundred superior health potions for Ysolde, because then somebody will hit back.”\n\n"
                + "“Pumpkin soup,” says Ansel. “My girl always liked that.” He is cheerful today, and he has combed his hair. He would like forty pieces of topaz, for forty small lamps. “Goblins are afraid of the dark,” he tells you quietly. “They just do not like to say it.”"),
            ["quest.act8.blackguards"] = ("Two Pairs of Boots",
                "The guard in front of the castle salutes Ashe, and then it fights. “Forty-five of them stand between here and the kitchen door,” she says to you. “When they lie down, stop.” Before every fight she says a name. She knows them all.\n\n"
                + "Two of them do not fight. They take off their helmets, and they are young, and they lay their swords in the snow. “We would like to go home, Commander,” says one of them. His name is Oswin. The other one is called Marten.\n\n"
                + "“Then go,” says Ashe.\n\n"
                + "In the morning two pairs of boots stand on the castle wall, side by side, very well polished."),
            ["quest.act3.eclipse-glass"] = ("She Wants to Be Looked At",
                "At night there is a light in every window of the castle. Whoever looks at it for a long time gets up and walks toward it, and smiles. Ysolde has tied four people to the cart.\n\n"
                + "“Do not look her in the face,” says Marla. “Bring me fifteen hundred obsidian. I grind it, until you can look through it and see nothing but windows. Everybody gets a piece. Sixty stormweave cloths, to hang in front of the tents. Twenty-five bear hoods for the watch, they pull them down over their eyes.” She looks up at the lowest row of lights. “And twenty ash bows. What we can reach, we put out.”\n\n"
                + "One window down there is dark already. Every night somebody blows out the candle, from the inside. “Hale,” says Tobin."),
            ["quest.act3.three-weapons"] = ("Because Hale Would See It",
                "Last night the candle in the lowest window burned until morning. Everybody has seen it.\n\n"
                + "Nobody shouts “Blade, bow and spell!” anymore. So Ashe says it, much too quietly.\n\n"
                + "“In that hall you will not have time to think,” she says. “Fifty wins with a blade, fifty with a bow, fifty with a spell. Take nothing below level 25, that is only sweeping the yard. And I want you to be able to take a blow. Defence 50.”\n\n"
                + "You do it, one after the other, every morning, in the snow. You put your left foot too far forward. You always do that.\n\n"
                + "Hale’s mule stands beside the cart and looks at you. It is the big one, Captain, and it looks exactly like her.\n\n"
                + "You pull back your foot."),
            ["quest.act8.light-for-the-lost"] = ("Paid Out of Her Wages",
                "In the guardhouse all the queen’s orders hang on one nail. Wren reads them, down to the first. “Whoever knocks in winter is let in and fed, and nobody asks. Veyra.” In between hangs a small bill. *One stove for the maids’ room. To be paid out of the commander’s wages.*\n\n"
                + "She finds Ashe outside with you. “Two thousand moonpetals along the road,” Ashe is saying. “They shine. Twelve scouts go out at night, and I want twelve back. Each gets moonweave leggings, bear chaps, and a sapphire ring that the others can see.”\n\n"
                + "“I asked you about it,” says Wren, and holds the bill under her nose. “In the snow!”\n\n"
                + "“That is why,” says Ashe. “It would have been a bribe.”\n\n"
                + "Wren opens her mouth, and shuts it. Then she takes half of the moonpetals."),
            ["quest.act8.wraiths"] = ("One Too Few",
                "What walks around the castle kitchen at night was once a guard, and it has forgotten how to stop. “Forty-five of them,” says the old housekeeper. “I used to fry eggs for them. Could you see to it that they can lie down?” Behind her a stove is burning. She has kept it burning for strangers, because nobody ever took back the first order.\n\n"
                + "In the evening she counts her maids. “Two too few,” she says, as she does every night.\n\n"
                + "“Here,” says Wren at the door.\n\n"
                + "The old woman puts her hand over her mouth. Then she touches the scar on Wren’s cheek, once around the whole ring, very lightly, as if the burn were still fresh. She looks behind her. “And Lise?” she asks.\n\n"
                + "Wren looks at the floor. “No,” she says."),
            ["quest.act3.eclipse_queen"] = ("His Hat",
                "He burns. That is the worst of it. He is as warm as a stove, and everything that he touches catches fire, the chairs, the curtains, the table with the plates. He goes from one to the other, as he did every evening, and he bends down to each of them.\n\n"
                + "“Is everybody warm?” he asks with Ansel’s voice.\n\n"
                + "Nobody can say anything to that.\n\n"
                + "“He must not go on like this,” says Wren to you. “Not him. Please.”"),
            // Act 9
            ["quest.act9.cold-stove"] = ("It Is Only Your Fire Now",
                "The town has gone home, because somebody has to keep the stoves burning. Thirty poles stand along the streets, and nobody has lit a lamp on any of them.\n\n"
                + "“Nobody wants to be the next one who does that,” says Tobin at the inn. “Bring me thirty sapphires, one for each pole. They shine by themselves. And eight sapphire necklaces for the day shift, the road to the mine is the darkest. Nobody comes out in the evening, so I carry supper to the doors. Twenty-five moonpetal roasts, and eighty snapper for tomorrow.”\n\n"
                + "He pays you. Marla scratches one of the coins with a nail. “Copper,” she says. “With a thin skin of gold.”\n\n"
                + "“It is only your fire now, Spark,” says Tobin. “When you are home, it is the only one that we can see from here.”"),
            ["quest.act9.rift-watchers"] = ("Eyes on the Road",
                "Between the castle and the town there are eyes on the road at night, a great many of them, and no faces. They float from one old fire to the next. They look for lamps.\n\n"
                + "“They have always found one,” says Ashe slowly. “Every night. Wherever we were.”\n\n"
                + "Tonight they go right past you, a hand’s breadth over the snow, and find nothing. For the first time in a year everybody is glad that it is dark.\n\n"
                + "“You are on this road more than anybody else,” she says to you. “I have counted forty-five. Put them out, before they learn to look for people.”"),
            ["quest.act9.pell"] = ("Empty Hands",
                "The man in the house shoes is called Pell. His ears are red, and he holds out two empty hands. “I carried the candles,” he says. “Nobody looks at somebody who carries a candle.”\n\n"
                + "Twelve of them have run away from the queen. The others stand behind the wall, because he is the brave one. “They want to go home, over the pass. Twelve moonweave robes and twelve bear coats, would that be too much? Ten Frostward Draughts. Two of us come from the mountains and laugh at the cold. Your eight miners know the way. With a bloodstone sword each they would come up once more and take them across.”\n\n"
                + "Then he sees the scar on Wren’s cheek, the flame and every thorn, and stops talking. He held the candle for that.\n\n"
                + "Bramble puts a bowl into his hands, because somebody has to."),
            ["quest.act9.stalkers"] = ("The Lamp Room",
                "“He had a room in the tower,” says Pell. “Ansel. Quite high up. He wrote there. He always locked it. If anybody knew how you get that thing out of her, he did.”\n\n"
                + "The tower stands behind the castle, and you cannot see where it ends. The queen has been having it built for years, so that she can see everybody from up there.\n\n"
                + "“Something hunts around it at night,” says Pell. “It goes for anything that carries a light. I have counted them, from the window. Forty-five. They must be gone before anybody gets to the door.”\n\n"
                + "So you go without a light. Pell walks in the middle and holds on to Bramble’s coat. He has not noticed yet whose coat it is."),
            ["quest.act3.summit-ropes"] = ("His Father’s Hand",
                "The lower stairs are gone, so Oakes has come up from the town. “I build ladders,” he says. “Two thousand redwood logs. A hundred and fifty pieces of eagle leather for the rungs. Twelve ash rods, to pull things up. And twenty-five pairs of eagle boots, the steps eat the soles. Four for each of the six of us, and one more for Pell. He will drop something.”\n\n"
                + "Then he puts his thumb on a broken step. It is planed in a particular way, from left to right, and then once back.\n\n"
                + "“That is how my father taught me,” he says.\n\n"
                + "For three days he does not ask any tree if it minds. “Beams of an odd length,” he says from above. “For the bridges. There was no river, was there?”\n\n"
                + "It is quiet below."),
            ["quest.act4.ridge-packs"] = ("Somebody Has to Stay Here",
                "You are home for one evening, to pack. Something black grows on the tower steps and eats through your boots.\n\n"
                + "“A thousand nightshade, that kills it,” says Ysolde. “A hundred and fifty bloodstone, to lay under your blankets, it does not grow there. And eighty sea bream and thirty silverbeet, for six people and four days.”\n\n"
                + "At your fire sits Idda, with her small loom. She has never been out here before. “If there is no smoke, everybody can see that you are away. I do not climb towers at eighty-two. But I can put wood on.”\n\n"
                + "Wren hangs Ansel’s lamp on the old tree beside her, full.\n\n"
                + "“What should I do with a lamp, child?” Idda pulls Wren’s scarf straight, first the short end, then the long one. “Well, go on,” she says."),
            ["quest.act3.above-the-clouds"] = ("Hush",
                "“His room is behind the twentieth floor,” says Pell. “It is only stairs.” He has never climbed any without a candle.\n\n"
                + "On the nineteenth floor an old man is planing a step. “It is nearly finished,” he says without looking up.\n\n"
                + "Oakes takes the plane out of his hand. He strokes the wood with his thumb, from left to right, and then once back. “It is finished, Father,” he says. “You can come down.”\n\n"
                + "One floor higher, in front of a bedroom door, stands a man in a nightshirt and a crown. He has his ear against the wood. “Hush,” says the king. “She is saying something.” Nobody gets past him to that door. You have to beat him first."),
            // Act 10
            ["quest.act10.sand-boots"] = ("Cooked by Day, Frozen by Night",
                "“Nobody goes in there for fun,” says Perrin. “By day it cooks you, and by night it freezes you.” He counts it on his fingers. “Fifteen stormweave hoods. Three for each of you, the sand eats one every two days. A thousand pieces of lynx leather, for a tent with two walls. And ten bottles of Crafter’s Tonic for whoever has to sew a thousand pieces. Then you need six redwood rods, long ones. You push them into the sand. Where the end comes up damp, you dig.”\n\n"
                + "“The sand is supposed to be yellow,” says Pell. He has read everything about it, and he cannot wait.\n\n"
                + "Tomorrow the brothers go home, both of them. In the town there is an oven that nobody lights."),
            ["quest.act10.magus"] = ("Friendly Letters",
                "The Veil Magi carry the queen’s post. She has sent them out in all directions, with letters for the five of you, and in every one there is something that is true. Bramble cannot read his. “Good,” he says. Ashe does not open hers.\n\n"
                + "Wren reads hers aloud. *Dear child, you count everybody in the evening, and then you count the windows. So do I. We’d get on so well.* She does not say anything for a while. Then she lights the fire with it.\n\n"
                + "“None of them may fly home and tell her where he found us,” says Ashe to you. “She must believe in that lamp. I have seen forty-five.”"),
            ["quest.act10.wells"] = ("One Sentence",
                "“Six days for five people, that is thirty lynx chilis,” reads Pell. “Fifteen stormweave leggings against the sun, fifteen eagle chaps against the thorns. And a hundred grand health potions, because all the books stop at this place, and none says why.”\n\n"
                + "Bramble puts his ear to the sand. “Here,” he says, and Wren and you dig for water.\n\n"
                + "“Do you know what I want the gold for?” she asks. “Not so that she drops dead. If you take that thing out of her, she is herself again. For one minute, Ansel wrote. That is enough.” She throws out a shovelful of sand. “She only has to look at my face and say it. *It was not you.* Four words. I have an answer, too. I have practiced it.”\n\n"
                + "She does not tell you what it is."),
            ["quest.act10.night-drakes"] = ("One of Them Wears a Cushion",
                "Night Drakes follow you from dune to dune. “They wait,” says Bramble. “Until one of us gets tired. Fifty.” He looks at Pell, who is asleep while he walks. “Will you help me?”\n\n"
                + "One of them wears a saddle with a small embroidered cushion on it, and nobody sits there.\n\n"
                + "“For Ashe,” says Bramble. “In case she gets tired.”\n\n"
                + "Everybody laughs. Then Ashe looks at the stirrups. They are exactly the right length for her."),
            ["quest.act4.deep-ore"] = ("The Smallest Hammer",
                "“For that gold I need a crucible,” says Marla, when you come home for goods. “Two thousand cobalt ore. Ten pairs of cobalt boots for those who pour, that is the day shift, Oakes and me. And twelve eagle coats, because the two Reeds will stand beside us whatever I say.”\n\n"
                + "Somebody must carve the mold. “Practice, until your hand is steady,” she says. “Oakes does not touch any wood now.” He sits beside his father, and both look at their hands.\n\n"
                + "She puts the smallest of her seven hammers down in front of Oakes. “My Joss and I made it. For a child. None came. It has never hit anything. That is not good for a hammer.”\n\n"
                + "She picks up his pencil from the floor and puts it behind his ear. He leaves it there.\n\n"
                + "From the door you can see the lamp over the wood. “Nobody has come yet,” she says. “The queen looks for a lamp, not for houses. Ashe said so.” She knocks on the wall, twice. “Hurry up out there.”"),
            ["quest.act10.map"] = ("The Queen Under the Sand",
                "Pell has come home with you, because of the library. There he has found the temple, in a cookbook, on the back of a recipe. His hand shakes with joy when he draws the map.\n\n"
                + "“It is dark down there,” he says. “So we need ten Moonwort Draughts, two each, then you can see. And it is cold. Fifteen stormweave robes, three on top of each other. Twenty-five wolf jerkies for the five days there and back. And a hundred and fifty pieces of direwolf leather, to pack the gold in.”\n\n"
                + "He turns the recipe around. “Neferis had herself buried in it. The books say that it was out of vanity. But it says here that she counted the bolts herself. From the inside. Who does that out of vanity?”"),
            ["quest.act10.neferis"] = ("Is It Still Shut?",
                "Somebody has been here before you. The doors have been broken open, with a great deal of patience, and half of the gold lies on the steps. Beside it stands a small folding chair with an embroidered cushion.\n\n"
                + "“Is it still shut?” asks a voice in the dark. “Please. Say that it is still shut.”\n\n"
                + "Nobody can say it. Then something comes up the steps, very quickly, and it is crying while it comes.\n\n"
                + "“That gold is all that helps against her,” says Wren. She means the other one, in the north. “We are not going back without it.”"),
            // Act 11
            ["quest.act4.ridge-fires"] = ("So That They See Us",
                "“They must see that somebody is out here,” says Wren. “So we light a fire on every rock.”\n\n"
                + "She keeps a book now, and in the evening she reads out of it what everything is for. “Twelve goblins look after the fires. So we need twelve pairs of moose boots, and twelve pairs of spidersilk shoes over them, then nobody hears them. Eight cobalt swords, because Ghelbak says that eight of his can hold one without cutting themselves. And twenty-five wayfarer’s stews, for whoever comes down at midnight.” She looks up. “There are no secret lists anymore. I do not care if you are bored.”\n\n"
                + "You light them, one after the other, up to the last rock. Behind the gate the singing stops for a moment. Then it goes on, a good deal louder."),
            ["quest.act11.weavers"] = ("A Wall of Thread",
                "Something spins a wall across the ridge, thread by thread, and it does not even look up while it does it. “Forty-five,” counts Wren. “By tomorrow they will be finished, and then we will not get to the gate at all. Can you stop them?”\n\n"
                + "She lays a finger on the web. “Bad work,” she says. Then she stops. That was somebody else’s sentence. She has even said it in the same voice, a little hoarse.\n\n"
                + "“No heart in it,” says Bramble after a while, because somebody has to say how it goes on."),
            ["quest.act4.ward-cloth"] = ("Down in the Corner",
                "The gate is hung with cloth from top to bottom. So much, and so politely ordered. Wren climbs up at night and feels along the hem, with her eyes shut, down in the corners, where nobody looks. She finds the first one with her thumb. It is a very bad knot.\n\n"
                + "“Idda has done it everywhere!” says Wren from above. You can hear that she is crying, and that she is laughing. “In every single one!”\n\n"
                + "When she is down again, she counts on her fingers. “A thousand spidervine, that is a rope through all the knots. Two hundred griffin feathers for the arrows that carry it up. And six long cedar rods, for the corners that I cannot reach. Up here the cedars are as hard as bone. Practice with the axe first.”"),
            ["quest.act4.cold-stars"] = ("They Only Want to Land",
                "The Dawn Griffins have their nests up there, behind the gate. For years they have not been allowed back to them. They circle over the summit, day and night, and go for whoever stands below.\n\n"
                + "Bramble looks up for a long time. “Sixty,” he says. “They are just tired.” Then he looks at Wren, who hangs on the gate with her rope. “But she is up there every night. Will you help me?” He is holding your boots already."),
            ["quest.act4.ward-bars"] = ("The Peg",
                "Every evening they get stuck in the same place. Tonight Wren sits up in the snow. “That is wrong!” she says. “I had to sing that every year. It goes: *high in our hearts.* They sing: *high on the left!* That is for me! It is Oakes’s peg! The whole gate hangs on it, and he is sitting right under it.”\n\n"
                + "“When he knocks it out, everything falls on us,” says Ashe. “Five hundred cedar logs to prop it, and fifteen cedar bows to cover us. And her candles shine through every crack. Whoever sleeps in that light gets up and walks toward it. An emerald keeps it out, one for each of thirty tents, and ten emerald necklaces for the watch.”\n\n"
                + "“Goblins sing back,” says Ghelbak. “Then he knows.” And forty goblins do it. It is terrible. Behind the gate somebody laughs."),
            ["quest.act11.many-heads"] = ("All of One Opinion",
                "In front of the gate lies something with nine heads. “That is the council,” says Pell. “They all told her the truth, one evening, at one table. She said that they should stay together, since they agreed so well.”\n\n"
                + "Ghelbak looks into the pot. “What would Tobin do?”\n\n"
                + "“He would ask if they have eaten,” says Wren.\n\n"
                + "So Ghelbak counts. “Thirty basilisk stews. Thirty emberroot in it, makes big heads sleepy. But you must brew it right, or it goes bang. Practice first. And a thousand griffin leather, for my goblins, to put on.” He thinks about it. “They carry the plates. Nine heads, much teeth.”\n\n"
                + "He carries the first plate himself. Then all thirty stand there. The nine heads look at them, and then all nine say the same word: “More.”"),
            ["quest.act3.astral_hydra"] = ("Nine at One Table",
                "The plates are empty. The nine heads lift themselves up in front of the gate, all of them at the same time and to the same height.\n\n"
                + "“Nobody leaves the table,” they say, with one voice. It is quite a friendly voice. One of them has a small white beard, and tears are running into it. It says it all the same.\n\n"
                + "“As long as they lie there, that gate cannot open, not from inside and not from outside,” says Ashe. “I do not think that they want to. They cannot say so anymore.”"),
            // Act 12
            ["quest.act4.long-dark"] = ("The Patient Is Well",
                "“Whatever sits up there drinks the strength of everybody who comes near,” says Ysolde. “I need a thousand voidlotus. I boil them for three days, and that is our tea against it. And a hundred royal health potions, the best that there is. Fifteen of us are coming up to that house with you. So fifteen moose hoods and fifteen spidersilk leggings, or we are frozen before she says good evening.”\n\n"
                + "Beside her lies an old book from the castle, the one from her time as a pupil. At sixteen she wrote into it: *The patient is well.* Now she takes up the pen and writes it once more, underneath, with today’s date and another name.\n\n"
                + "“This time it is true,” she says."),
            ["quest.act12.tyrants"] = ("They Have Knelt So Long",
                "They were lords once. They came to pay their respects, and she said that they need not get up on her account. Now they have ice on their shoulders, and crowns on, and they go for everybody who is standing upright.\n\n"
                + "“They kneel on both sides of the path, forty-five of them,” says Ashe to you. “The others have no armor. They cannot come after us as long as those sit there.”\n\n"
                + "“You can get up,” she says to each of them, before she draws. Not one of them remembers how you do that."),
            ["quest.act12.ruby-road"] = ("Everybody",
                "It is so bright on the last slope, from the snow, that people walk in circles. Bramble wants to lay a red line. “Sixty rubies,” he says. “One every ten steps. So that everybody finds the way back.”\n\n"
                + "Where the line ends, he puts up a tent, out of two hundred pieces of wyvern leather. “Twelve moose coats,” he says. “Three of the fifteen have one. The others she fetched from supper, in their aprons. And thirty wyvern steaks. Hot. For afterward.” It is good to hear somebody say that word.\n\n"
                + "“She will not come down with us,” says Wren. “If that is what you mean.”\n\n"
                + "Bramble puts down the next ruby. “Somebody should lay it for her, too,” he says."),
            ["quest.act4.every-weapon"] = ("Left Foot",
                "“She hits harder than anybody you know,” says Ashe. “A hundred wins with a blade, a hundred with a bow, a hundred with a spell, and nothing below level 50. And Defence 90. I want you to be on your feet when it is over.”\n\n"
                + "So you do it once more, all of it, in the snow, in the order in which Hale taught it to you. Ashe stands opposite you, with the new breastplate and the light in it. Hale’s mule stands at the side.\n\n"
                + "“Left foot,” says Ashe.\n\n"
                + "You have not put it too far forward. You look down. It is exactly where it belongs.\n\n"
                + "“I know,” says Ashe. “I only wanted to have said it for her.” The mule turns around and goes back to its hay."),
            ["quest.act4.last-supper"] = ("One Place More",
                "“Tomorrow we go up there,” says Tobin. “So today everybody eats properly, and sitting down. I need thirty manticore kebabs and a hundred and fifty swordfish. Fifteen hundred ironwood logs for the table, Oakes says. And sixty voidweave cloths to lay on it.”\n\n"
                + "“It has to last,” says Oakes. It is his first work since the peg, and a long one, for the whole town.\n\n"
                + "Tobin cooks, and Perrin salts, and each of them pours away what the other one has done, until it is right.\n\n"
                + "They have laid places for Idda, and for Hild and Joren, and at the very end one for Ansel. Nobody has said who did that last one. Wren sees it, and goes away. Then she comes back, with a candle end, and puts it on the plate."),
            ["quest.act4.sentinel-ledger"] = ("It Is Finished",
                "“Eighty,” says Oakes’s father. “I know every one of them. We built all that together.” Nobody ever sent them home, so they are still standing around it with their tools, and they let nobody pass who does not work there.\n\n"
                + "He walks up to the first one, with his plane under his arm. He looks at the joints in the steps, very closely, and he takes his time. “That is finished,” he says. “That is good. You can go home.”\n\n"
                + "One of them puts down his hammer. He sits down in the snow and looks at his hands.\n\n"
                + "The others do not believe it yet. “You must tell them, too,” says the old man to you. “A little louder than I can.”"),
            ["quest.act4.hollow-throne"] = ("This One Stays Open",
                "It is only a small house. *Lamp House*, it says over the door, in a child’s crooked letters.\n\n"
                + "“A whole set of armor,” says Marla to you. “From the helmet to the boots, level 70, or you stay outside. And the best health potions that Ysolde has taught you to brew.” She knocks on your breastplate, twice. “That one holds.”\n\n"
                + "The door falls shut by itself. It is the hinges. Marla puts her foot in it, and Oakes his shoulder, and Tobin the pot. Behind them the whole day shift stands and pushes.\n\n"
                + "“This one stays open,” says Tobin.\n\n"
                + "“There you are at last,” says Veyra. “Who would like to begin?”\n\n"
                + "Everybody looks at you. You go in."),
        };
    }
}
