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
                "You’ve been walking north since spring, all by yourself. In your pocket is your father’s flint, and in your head is one question. You don’t know the name of the person you want to ask. You only know the voice.\n\n"
                + "Everybody you meet is walking the other way. They have carts, and children on the carts, and they don’t look back.\n\n"
                + "Tonight it’s raining, and you’ve come to a town. It’s called Pachari. Most of its houses have fallen down. But the inn is still standing, and there’s light in the windows.\n\n"
                + "It’s warm inside. Fourteen people are sitting at the tables, eating soup. You put your last coin on the counter, and the innkeeper gives you his last loaf for it. He has flour on his sleeves and a friendly face.\n\n"
                + "Then the door opens.\n\n"
                + "A young woman is standing in the rain. She’s very thin, and she has a dented tin cup in her hand.\n\n"
                + "“Come in, come in!” says the innkeeper. “You’re soaked. Come over to the...”\n\n"
                + "She steps into the light, and he stops talking.\n\n"
                + "There’s a scar on her cheek, as big as a coin, pale and shiny, with the skin raised around it. It’s a small flame in a ring of thorns, deeper on one side than the other. This was no accident. Somebody held her still and pressed a hot iron into her face.\n\n"
                + "Everybody here knows those thorns. They’re the queen’s. They’re on her flour sacks and on her gates. Anything with the queen’s thorns on it belongs to the queen, and nobody else may touch it.\n\n"
                + "It gets quiet. Fourteen people look into their bowls. The innkeeper doesn’t say a word. He just points at a board beside the door. It’s brand-new. At the top is the same sign, and underneath it says:\n\n"
                + "*Whoever wears this sign on the skin: no bread, no bed, no work.*\n\n"
                + "The young woman puts her hand over the scar. “It’s all right,” she says. “I wasn’t hungry.”\n\n"
                + "The innkeeper shuts the door on her. He does it very slowly, as if that made it any better.\n\n"
                + "You know what a door sounds like when it shuts. You put the loaf under your coat and go out after her. You leave the door open.\n\n"
                + "### The ring of stones\n\n"
                + "You can’t find her. Behind the town are the woods. In the woods stands a very old tree, and under it you find a ring of stones. Somebody had a fire here once.\n\n"
                + "Everything is wet. You kneel down in a puddle and strike the flint. The third spark catches.\n\n"
                + "You sit there alone for a while. It’s only a small fire, but it burns.\n\n"
                + "Then something moves between the trees. It’s so big that you take it for one of them. It’s a man. He stops where the light ends.\n\n"
                + "“May I?” he asks. His hands are nothing but scars.\n\n"
                + "You make room. He sits down on the other side, very carefully, so the log won’t break. “Bramble,” he says after a while. It takes you a moment to realize that’s his name.\n\n"
                + "You put more wood on, and the fire flares up. Now you can see there’s somebody else. She’s been standing there for some time, right at the edge of the light, with her tin cup, keeping the cheek with the scar in the dark. It’s the young woman from the inn.\n\n"
                + "You hold the loaf out to her.\n\n"
                + "“I wasn’t hungry,” she says again. She says it to the bread.\n\n"
                + "“Sit down.”\n\n"
                + "That’s a third voice, behind you. A tall woman comes out of the rain with a wet blanket over her armor. She takes the loaf out of your hand and breaks it, and then she breaks it again. That makes four pieces. She puts one of them down beside the tin cup.\n\n"
                + "You sit very still. It’s not a young voice anymore, and it isn’t shaking. But you know it.\n\n"
                + "It’s the voice from behind the gate.\n\n"
                + "The blanket has slipped off her shoulder. There’s a sign on the steel, and somebody has tried to scratch it out. You can still see the thorns, and the flame in the middle.\n\n"
                + "The young woman sees it, too. Her hand flies up to the scar.\n\n"
                + "“I’d know that symbol anywhere,” she says, and there’s a knife in her other hand. “I see it even in my dreams. I guess she sent you?”\n\n"
                + "“Nobody sent me here,” says the tall woman. “Not anymore.”\n\n"
                + "Bramble gets up. He sits back down exactly between the two of them, and the log groans.\n\n"
                + "“It’s raining,” he says. “Tomorrow.”\n\n"
                + "Nobody says anything more that night. You put a piece of wood on the fire. You’ve come all this way to ask one question. You don’t ask it.",
                "The last beam is the big one. Eight people try to lift it, and then it gets dark, and they go home.\n\n"
                + "In the morning it’s up there. Oakes measures the nails, and they’re all exactly the same distance apart. In the mud below there’s a footprint as long as Marla’s arm.\n\n"
                + "“Must have been the wind,” says Marla.\n\n"
                + "That evening eleven people sit in the new hall. They have their hands on the table, and nobody knows what to do with them.\n\n"
                + "“It’s cold in here,” says Tobin at last. “Who’s for a stove?”\n\n"
                + "They look at each other. One hand goes up, and then another one, and then all of them.\n\n"
                + "At the edge of the woods Wren counts the lit windows. She gets one more than yesterday, and starts over.\n\n"
                + "The hall has a roof, and the road is free. So nobody has to stay anymore, and that same evening you pack, all four of you. It doesn’t take long. Wren is ready first. She has nothing to pack. Ashe divides the gold for the toll into four small piles, and none of you wants to be the first to take one. “Well, then,” you say to each other.\n\n"
                + "You’re carrying the last of the wood to the fence when a rider stops at the door, in black armor. It’s cold, and his horse is breathing steam. He isn’t.\n\n"
                + "“Good evening,” he says. He’s young. “I am looking for a woman with a scar. A flame in a ring of thorns, burned into her cheek. Have you seen her?”\n\n"
                + "Behind you somebody puts down a tin cup, very quietly.\n\n"
                + "You hardly know her. She’s been rude to you for weeks. But you know what it sounds like when somebody asks at a door, and what it sounds like when the door stays shut.\n\n"
                + "You shake your head.\n\n"
                + "“Thank you,” says the rider. “The innkeeper has not seen her, either. He salted the soup twice while he was telling me.” He looks past you at the fire. “I count four bowls,” he says. “And three people.”\n\n"
                + "He waits. Then he takes a board from his saddle and nails it to your fence, with four blows. It’s the same one as at the inn. *No bread, no bed, no work.*\n\n"
                + "“That is for all of you now,” he says politely. “Queen Veyra gives you a head start, until the first frost. She likes it when people run.” His eyes find Ashe, who’s standing very straight beside the fire. “She asks if you are eating well,” he tells her, and rides away.\n\n"
                + "It’s a long time before anybody moves.\n\n"
                + "“Why did you do that?” asks Wren. She has come out from behind the tree. She sounds as if you’d taken something away from her.\n\n"
                + "You think about it. “It was cold,” you say.\n\n"
                + "“We can’t take the roads,” says Ashe. “I know where they look.”\n\n"
                + "“How do you know where they look?”\n\n"
                + "Ashe starts picking up the bowls.\n\n"
                + "Bramble goes to the fence and pulls the board off with one hand. The log by the fire has been wobbling since the first evening. He shoves the board under it, sits down, and tries it out. It doesn’t wobble anymore.\n\n"
                + "Then he unrolls his blanket again. Ashe pushes the four small piles of gold back together. Nobody says “Well, then” now."),
            [2] = ("Under the Hill",
                "In the evening Wren stands at the edge of the woods and counts the lit windows of the town. Ever since the rider came, there have been fewer every day. People have closed their shutters. When you go down and ask for work, they hand it to you through a crack in the door. The hall has its new roof, and nobody goes in.\n\n"
                + "She’s worked out the rest, too. One woman alone is hard to find. Four people and a fire are easy. The riders will come with the first frost, and that isn’t far off.\n\n"
                + "“By then we have to be somewhere horses can’t go,” says Ashe. She’s always right. It makes Wren sick how right she is.\n\n"
                + "Then she hears the pan. One bang: somebody’s coming.\n\n"
                + "It’s Hale, and she’s been running, on that knee. “The mine,” she says. “The gate came down at noon. The whole day shift is behind it, eight people. I need somebody with a back.” She looks at Bramble. “I can’t order you. I’m just asking.”\n\n"
                + "Nobody has said yes. But Bramble is already on his feet, looking for his boots.\n\n"
                + "So in the morning you’re all standing in front of the old mine. The gate is half buried, and deep behind it there’s a light. It doesn’t flicker. The families sit in the grass and wait. When Wren comes, a woman pulls her child to the other side. She doesn’t look at Wren. She looks at the flame and the thorns burned into her face.\n\n"
                + "Wren turns that cheek away, and then she’s gone. There’s a gap beside the gate, as wide as a cat.\n\n"
                + "After a while she crawls back out, black all over.\n\n"
                + "“They’re alive,” she says. “All eight. There’s a man with a lantern in there, and he won’t let them go. He says they have to wait. It’s not safe yet.”\n\n"
                + "“How long has he been waiting?” asks Oakes, the carpenter.\n\n"
                + "Wren thinks of the moss on the man’s shoulders. “It’s cold in there,” she says. “You can see your breath. You can’t see his.”\n\n"
                + "There’s one thing she doesn’t tell them. The gap goes on, to the other side of the hill. She could be through tonight, alone. Over there is a road that nobody watches.\n\n"
                + "At supper Bramble gives her the end of the loaf. She likes the end best. She has no idea how he knows that.",
                "The man is on his knees, still holding the lantern up. “Not yet,” he says. “Two are still missing.” The gate won’t move, and the water is rising. It’s up to Bramble’s belt. He has two of the miners on his shoulders.\n\n"
                + "That leaves the gap.\n\n"
                + "Wren is through it before anybody can say her name. Then she’s standing in the dark, where it splits. To the left, somebody is calling the names of the day shift. To the right is the road that nobody watches. It’s so easy. She’s done it all her life.\n\n"
                + "She’s only counting because she always counts. Eight, she thinks. Eight and three and the sergeant.\n\n"
                + "“For Bramble,” she says out loud, so there’s no misunderstanding, and goes left.\n\n"
                + "Marla’s big hammer is lying on the cart. The wall is the one Oakes knocked on. She hits it right where he said nobody should touch it. On the fourth blow the stones breathe in, and then the water goes, all of it at once, down the other side and into the valley. It sounds like people clapping.\n\n"
                + "Bramble lifts the gate with his back, and they come out one after the other. Wren counts them. You’re already kneeling in the frost with your flint. By the time the third one comes out, the fire is burning.\n\n"
                + "One of the miners stops in front of her. He has a small bottle in his hand, an empty one. He knows her voice. Now he’s seeing her face for the first time, and the thorns burned into it. He looks at them for quite a while. Then he gives her the bottle.\n\n"
                + "“It was dark in there,” he says. “I didn’t see a thing.” He goes over to the others, and he doesn’t turn around.\n\n"
                + "The man with the lantern has followed them to the gate. The water is running away around his feet. He looks at Wren.\n\n"
                + "“Everybody’s out,” she says.\n\n"
                + "“The last two as well?”\n\n"
                + "She has no idea who they are. “Yes,” she says. “They’re waiting for you.”\n\n"
                + "He breathes out. This time you can see it, a small white cloud. Then there’s only an old coat on the stones, and something black beside it, no bigger than a plum pit.\n\n"
                + "“Go on ahead,” says Ansel. “I will put out the light.”\n\n"
                + "Bramble stands in front of Wren, dripping. He looks for words. Then he takes the end of a loaf out of his pocket. It’s soaked through.\n\n"
                + "“It was on my way,” says Wren.\n\n"
                + "“Quiet,” says Hale.\n\n"
                + "Below them, in the dark, the water is still running. Now there are lights down there, too. They’re moving fast, this way and that.\n\n"
                + "It’s the farm. The only one with smoke."),
            [3] = ("The Farm",
                "The shovel is too small for Bramble. He digs with it anyway.\n\n"
                + "You could all be home by now, at your own fire in the woods. The riders have been there, Hale says, and found cold stones. “They’ll come back,” says Ashe every morning, “and we are digging a ditch.” Then she takes off her gloves and digs, too.\n\n"
                + "The water from the mine is knee-deep in Joren’s field. It took the winter wheat and all the hens. Joren hasn’t said anything about that. Hild said: “You could have knocked.” Then she showed you the barn.\n\n"
                + "There’s a board on it, like everywhere now. *Whoever wears this sign on the skin: no bread, no bed, no work.* Hild has hung her apron over it, to dry.\n\n"
                + "Wren does the work of three and doesn’t look at anybody. “It was my hammer,” she says once.\n\n"
                + "“It was our necks,” says Bramble.\n\n"
                + "On the second evening Hild comes out with a bowl of flour and a cloth. She doesn’t ask. She takes Wren’s chin in her hand, the way you do with a child, and turns the cheek to the lamp. The scar is very white tonight, because of the cold. You can see every thorn. Hild looks at it for as long as she likes. Then she dips the cloth in the flour and pats it on, until there’s nothing left to see.\n\n"
                + "“There,” says Hild. “Now I’ve looked. And there was nothing there.”\n\n"
                + "Wren keeps perfectly still. Bramble has never seen her do that.\n\n"
                + "He sees the flour sack, too, in the kitchen doorway. The queen’s thorns are on it.\n\n"
                + "“One more night,” says Joren. “The ditch isn’t finished.” It is finished. Everybody can see that.\n\n"
                + "Bramble looks at Ashe. She has her gloves in her hand. She looks at the road, and then at Wren, who has flour on her nose and doesn’t know it.\n\n"
                + "“One more night,” says Ashe.",
                "Karn is sitting beside his anvil, and his left hand is still feeling for the hammer. On the anvil lies a breastplate, half finished. Marla picks it up. She turns it to the light, first one side, then the other, and takes her time.\n\n"
                + "“It’s good,” she says.\n\n"
                + "He breathes out, and it’s a small white cloud, in all that heat. “You always held it too far forward,” he tells her. Then he sees Wren, and the scar on her cheek.\n\n"
                + "“That’s my work,” he says slowly. “I cut it for a ring. The day after she burned you with it, I went to the queen and asked if I could melt it down. She said I shouldn’t work so much.” He looks at the scar the way he looks at a breastplate, first at the deep side, then at the other one. “You moved,” he says.\n\n"
                + "Then he hears what he just said. He doesn’t say another word.\n\n"
                + "Marla puts the fire out herself. Bramble and the five miners bring the water, bucket after bucket.\n\n"
                + "On the back wall hang shoulders made of wood, one pair for each knight, so the armor fits. Under each pair there’s a name. At the very top one pair hangs all alone. Ashe looks up at it, only once, and then she goes and stands so that Wren can’t see it.\n\n"
                + "Bramble can’t read. He doesn’t need to. For twenty years he looked at people’s shoulders before the bell rang, to see what was coming. He looks at the wooden pair, and he looks at Ashe.\n\n"
                + "She looks back.\n\n"
                + "He carries the next two buckets past her and says nothing. But he takes the wooden shoulders down from the wall and puts them in the last of the fire.\n\n"
                + "Outside it’s evening, and the snow is melting. None of you has noticed that winter is over. For the first time in three winters there’s no smoke over the crater. People can see that from far away, even from a window in the north.\n\n"
                + "“Now she’ll come herself,” says Marla. “For the four of you. You shouldn’t be sitting in those woods when she does.”\n\n"
                + "“Where do we go?” asks Wren.\n\n"
                + "“To the sea,” says Ashe, much too quickly. “To the bay. There is a village.”\n\n"
                + "“Why there?” Wren is looking at the boot.\n\n"
                + "“There are boats,” says Ashe.\n\n"
                + "Bramble puts down the buckets. He knows that village. He’s never told anybody that he comes from there."),
            [4] = ("Five Boats",
                "**Bramble** sees the hut before the others do. The door is open. There’s only sand inside, and a nail for the nets. He walks past it, with three people behind him who would like to know if he’s been here before.\n\n"
                + "“Once,” he says.\n\n"
                + "**Wren** pulls her scarf up over the scar, the way she does before every village. An old woman is sitting on an upturned boat, gutting fish. She does it on a board. It’s a new board, with the thorns on it, and it says the same thing as all the others.\n\n"
                + "“It’s a good size,” says the old woman. Her name is Wenna. She looks at the scarf. “You’ll have to take that down, child. Nobody can eat through wool.”\n\n"
                + "So Wren takes it down. Wenna looks at the thorns burned into her cheek, and then she looks at how thin the cheek is. “Two bowls for this one,” she says over her shoulder.\n\n"
                + "**Ashe** counts. Sixty-one people. Nine are old, and two can’t walk. There’s no wall, and only one road. If riders come down it, there’s nowhere left to go but the sea. Something in her boot presses against her ankle. She sends you home to the town, two days there and two days back, and you bring her Oakes, the carpenter, with all his saws.\n\n"
                + "“We need five boats,” says Ashe.\n\n"
                + "“There are four of you,” says Oakes.\n\n"
                + "“Five. How fast can you do it?”\n\n"
                + "He looks at her for a while. Then he goes and asks the first tree if it minds.\n\n"
                + "**You** find the place for the fire. It’s on the beach, where you can see it from the water, and there’s already a ring of stones there.\n\n"
                + "It’s the first warm evening of the year. “The fire’s for whoever’s still out there,” says Wenna. “It hasn’t gone out in forty years.” She thinks about it. “Once. It rained.”\n\n"
                + "You put wood on. That night somebody with very heavy steps gets up and puts more on, and tries to do it quietly. You keep your eyes shut.\n\n"
                + "After that, for the first time since the farm, all four of you sleep.",
                "**Bramble** ships his oars in the middle of the bay, while the waves come in from two sides.\n\n"
                + "“What are you doing?” shouts Oakes.\n\n"
                + "“Waiting,” says Bramble. He holds out his hand over the water. “Get in,” he says. “There’s room.”\n\n"
                + "A hand comes up and takes hold of the boat. It holds on for a moment, like somebody who’s made it after all. Then the bay lets go of everything it has held for three years, all at once.\n\n"
                + "**Wren** lies down on the water as if it were a bed that belongs to somebody else. It works. She even has time to be proud of it. Then the bed is gone, and it’s as black as the cistern, and the line runs, and runs, and nobody’s holding it.\n\n"
                + "**Ashe** has no line. She opens her buckles from the top down, the way soldiers are taught to. The breastplate goes over the side, and so does the shoulder piece with the scratched thorns. Then she jumps.\n\n"
                + "**You** are the first one back on land. You put everything on the fire that will burn, even the oars. You stand beside it until morning, so they can see where the beach is.\n\n"
                + "They come in one after the other. Four of the boats are nothing but wood now. Bramble has the end of a line around his hand, and it has gone right through the glove. At the other end, in one blanket, sit two people with blue lips.\n\n"
                + "“Ashe,” says Wren.\n\n"
                + "It’s the first time. Ashe turns her head very slowly. “What?”\n\n"
                + "“Nothing. I just wanted to see if it works.”\n\n"
                + "One boat still floats. Oakes knocks on it from all sides. “Twelve,” he says. “Fifteen, if nobody breathes in.”\n\n"
                + "Everybody looks at Wren, and she looks at the boat. On the other side of the water, nobody has ever seen one of those boards.\n\n"
                + "“The old ones,” she says. “And the ones who can’t run.”\n\n"
                + "So Wenna sits down in the bow, with her fish knife in her lap. “Tam,” she says to Bramble, very quietly. “Your father’s knot.”\n\n"
                + "“It held,” says Bramble. He pushes the boat out until the water is up to his chest. He doesn’t say what didn’t hold.\n\n"
                + "The young ones go up into the hills with cork on their cheeks. Up on the cliff the rider turns his horse. He saw who jumped last night, and who she jumped for.\n\n"
                + "“Come,” says Ashe. “We are going home.” She stops, as if somebody else had said that. She means a ring of stones in the woods."),
            [5] = ("The Crossroads",
                "Ashe hasn’t been without armor in ten years. She still walks as if she had it on. It’s so hot that the resin is running down the trees.\n\n"
                + "“Ashe,” says Wren beside her. “Root.”\n\n"
                + "Ashe steps over it.\n\n"
                + "“Ashe. Stone.”\n\n"
                + "She’s been doing that since the storm. A name gets rusty if you don’t use it, she says. The four of you are carrying the empty bowls to the town wall, as you do every evening. Tobin’s basket is there already, and beside it a second one, and a third.\n\n"
                + "“Those aren’t for us,” says Wren. “Nobody’s that bad at sums.”\n\n"
                + "Then you hear it, far away, over the hills: a clock. It strikes once, very low. On the road a man with a cow stops and looks at the ground until it’s quiet again.\n\n"
                + "“What was that?” asks Wren.\n\n"
                + "“Somebody’s hour is up,” says the man. “She gives them an hour’s head start. Old Tock counts it, down at the ford. When it strikes, the riders get on their horses.” He pulls on the rope, and the cow moves on. “It strikes nearly every day now.”\n\n"
                + "They need four minutes, thinks Ashe. Four minutes from the bell to the gate, if the horses have been fed. It used to be seven. Somebody drilled them, all winter long, until it was four.\n\n"
                + "The cloth on the third basket is loose. She ties it again. Then she ties the one on the second, which isn’t loose at all.\n\n"
                + "When it’s dark, Hale comes for you. She takes all four of you around the back of the inn, to the cellar door, and lifts her lamp.\n\n"
                + "There are people in there, sitting on sacks and between barrels, close together, old people, and women with children, all of them looking into the light. They come from the villages that burned. A small girl is holding one of Tobin’s bowls.\n\n"
                + "“Two hundred,” says Tobin. “There are some in every cellar in town. Since the spring. By day we keep the doors shut. We’ve always been good at that.” He tries to laugh. “Business is good.”\n\n"
                + "“They have to get across the ford before that clock strikes for them,” says Hale. “There are hills on the other side, and the young ones from the bay are up there. No horse can get to them.” She has come up close to Ashe. “There’s no other way. Where would you wait for us?”\n\n"
                + "“On the right, in the trees,” says Ashe. “At night. When everybody is in the water.”\n\n"
                + "“Yes,” says Hale. “I was afraid of that.”\n\n"
                + "Later Wren puts her blanket down beside Ashe’s. It’s because of the wind, she says. There is no wind.\n\n"
                + "Ashe lies awake for a long time and keeps very still, so that nothing changes.",
                "The spring breaks, and it’s so quiet that everybody in the cellar can hear the river. Old Tock looks at the pendulum. Then he looks at the door.\n\n"
                + "“Supper, Father,” says the young woman standing there.\n\n"
                + "He gets up. He has to look up at her a little. “You’ve grown,” he says, astonished. “When did that happen?”\n\n"
                + "She catches him. She’s strong enough for it.\n\n"
                + "“Now,” says Ashe to the others. “While nobody is counting.”\n\n"
                + "They take the two hundred across in the dark, the old ones on the rafts, the others along the ropes, each with a hand on the shoulder in front. The big rope is Bramble’s. He doesn’t let go of it, not for the length of one breath. The water is up to Tobin’s chest. He’s carrying the pot on his head. Half of them are over when there’s a whistle in the trees on the right, three notes, the last one a little too high.\n\n"
                + "Ashe knows that whistle. She taught it to him.\n\n"
                + "They come out exactly where she would have come out. In front rides the polite one, who nailed the board to your fence and stood on the cliff at the bay. Kester. Beside him rides a boy of nineteen without a helmet. He’s beaming, and he waves to her. He has brought her somebody she’s sure to be glad to see.\n\n"
                + "“Four minutes?” asks Hale.\n\n"
                + "“Three,” says Ashe. “He has gotten better.”\n\n"
                + "Hale looks at the people in the water, and at the narrow place where the bank begins. She takes a shield from the cart. Then she takes you by the sleeve and pulls you aside.\n\n"
                + "“Listen, Spark. What I told you last night, on watch. The cellar, the three men in the yard, the page on the stairs. Her cup.”\n\n"
                + "You nod.\n\n"
                + "“If I can’t do it, you tell her. She’ll never do it herself. She’ll only tell the bad half.” Hale lets go of your sleeve. “Three minutes,” she says loudly, to nobody. “That’s nothing with a bad knee.”\n\n"
                + "“Sergeant,” says Ashe.\n\n"
                + "“Go, Com...” says Hale, and doesn’t cough. “Go.”\n\n"
                + "From the other bank you can see her for quite a long time. She stands where there’s room for one, and she shouts at them the way she shouts at recruits. The last child is across. Then you can’t hear her anymore. They put her on a horse. She’s sitting very straight.\n\n"
                + "“They were waiting for us,” says Wren. She’s dripping and shaking. “How did they know? *Ashe.* How did they know that?”\n\n"
                + "Ashe looks across the water at a boy who has stopped waving.\n\n"
                + "“I do not know,” she says.\n\n"
                + "It’s the first lie since the storm. The ones before that were easier.\n\n"
                + "Tobin sets down the pot. He looks into it, and then across the river. He puts the lid on, and he doesn’t wash it."),
            [6] = ("Commander",
                "There’s a letter on every door in town, in a very beautiful hand. *I would so like to know where the four of them sleep. Ten sacks of flour for one sentence. V.*\n\n"
                + "“Nobody’s said anything,” Tobin tells you at the town wall. “But winter’s coming, and ten sacks will get you through it. I’ve seen the way they read it.” He gives you the basket. “I’ve read it twice myself.”\n\n"
                + "“They’d be stupid not to,” says Wren at the fire. She isn’t even angry. She knows what it’s like to be hungry.\n\n"
                + "“Then they must not know,” says Ashe.\n\n"
                + "So the four of you roll up your blankets and go into the Spiritwood, so that nobody has to be better than they can be.\n\n"
                + "You carry two things in there with you, and neither of them weighs anything. One is Hale’s tin badge. You found it in your sleeve after the ford. The other is a sentence. *You tell her. She’ll never do it herself.* You tried it out on the way, in front of a mule. It always comes out wrong.\n\n"
                + "There’s no path in the Spiritwood. After an hour Bramble walks into the same tree for the second time.\n\n"
                + "“Toll!” says the tree.\n\n"
                + "Something slides down the trunk, with a hat on, and with a very old spoon behind its ear. There’s more laughter overhead than there are birds.\n\n"
                + "“Ghelbak,” says Wren. “We don’t have anything.”\n\n"
                + "“I know,” says Ghelbak. “Riders were here. They pay for you. For four. Good money.” He takes the spoon from behind his ear and looks at it from all sides. Forty goblins sit in the branches and hold their breath.\n\n"
                + "“You could get a new spoon for that,” says Wren.\n\n"
                + "“Do not like new spoons,” says Ghelbak.\n\n"
                + "So the goblins take you where nobody has ever gone of their own free will, through a stream, under a fallen oak, and three times around a rock, just to be on the safe side. There’s a clearing. The ground is covered with leaves, all of them yellow. For the first time in a year, Ashe doesn’t say right away where the way out is.\n\n"
                + "“Nobody finds that,” says Ghelbak.\n\n"
                + "That evening Wren sits down beside you. “Something’s bothering you,” she says. “You’ve been putting wood on for an hour, and it’s burning just fine.”\n\n"
                + "You put wood on.\n\n"
                + "“All right,” says Wren. “Nobody asks.” But she stays there, shoulder to shoulder, until the fire is low.",
                "He fights like Ashe. He does everything she does, only half a breath sooner. You’ve brought him to his knees, and he has stood up again as if nothing hurt. Now it’s evening, and Ashe is lying on the ground, and his boot is on her sword.\n\n"
                + "“Come home,” says Kester. His face is calm. “Please.”\n\n"
                + "She looks up at him. She has a hand free. You’ve seen what she can do with one hand. She doesn’t do it.\n\n"
                + "He lifts his arm.\n\n"
                + "There’s a gap there, as wide as a hand. Somebody showed it to Wren, on a spoon.\n\n"
                + "She doesn’t make a sound. She’s simply there, and then her knife isn’t in her hand anymore.\n\n"
                + "Kester sits down in the leaves, astonished. The helmet rolls away. He has freckles, and he’s hardly older than Wren. The frost on his lashes melts. He looks past her, at Ashe, like somebody who’s overslept.\n\n"
                + "“Commander,” he says. “You came back.”\n\n"
                + "You can see his breath, a small white cloud. There’s no second one. Something black rolls out into the leaves.\n\n"
                + "“Yes, Kester,” says Ashe.\n\n"
                + "A leaf falls, and then another one.\n\n"
                + "“What did he call you?” asks Wren.\n\n"
                + "Ashe closes his eyes. It takes her a long time. Then she turns around. “Commander,” she says.\n\n"
                + "Wren laughs. It’s a very small laugh. “No,” she says. “The commander was much taller.”\n\n"
                + "Nobody says anything.\n\n"
                + "“The commander had a voice like...” She stops. She looks at Ashe’s mouth. You can see her putting the helmet on Ashe in her mind. The commander had a few blond strands that always hung out under the rim. “Say it,” says Wren.\n\n"
                + "“Wren.”\n\n"
                + "“Say it!”\n\n"
                + "“Put her out,” says Ashe. You can hardly hear it. “Out of the kingdom, with nothing.”\n\n"
                + "Wren takes a step back. There’s blood on her hand, and she looks at it. “I killed him,” she says. “He was going to take you home, and I killed him. For you.”\n\n"
                + "Then Bramble is standing between them. He always stands there. Wren looks up into his face, and she sees it.\n\n"
                + "“You knew,” she says.\n\n"
                + "He opens his mouth. Nothing comes out.\n\n"
                + "And then she turns to you.\n\n"
                + "“I told you about it,” says Wren. “In front of the mine. In the dark. I’d never told anybody.” She’s speaking softly. “And you lay there beside me, and you knew who that was.”\n\n"
                + "You look at the ground. Then you look at her, because you owe her that.\n\n"
                + "She nods, like somebody whose sum has come out right. She bends down and wipes her knife on the leaves, first one side and then the other. She untangles the scarf from Ashe’s arm, where it’s caught, and she’s careful not to touch her.\n\n"
                + "Bramble digs. You put your coat over the boy. Ashe goes to his horse. Under the saddle there’s a blanket, folded very small. She knows it. She lays it over his knees, and she puts the whistle in his hand.\n\n"
                + "Nobody counts that evening. Nobody says where anybody should sit. When it’s dark, something cold falls on your hand. It’s the first snow.\n\n"
                + "Bramble collects all the knives and lies down on them. Later, in the dark, he counts them.\n\n"
                + "One is missing."),
            [7] = ("The Knife",
                "Late that night, Wren kneels in the snow beside Ashe and holds a knife to her throat. The fire is low. Bramble has finally fallen asleep, and his hand has slipped off the knives. Nobody else is awake, not even you.\n\n"
                + "“Well?” says Ashe. Her eyes are open.\n\n"
                + "“How long have you been awake?”\n\n"
                + "“Since you got up.” Her sword lies beside her hand. She doesn’t reach for it.\n\n"
                + "“Then say something,” whispers Wren. “Say you only did what you were told.”\n\n"
                + "“I gave the orders,” says Ashe. She says it up into the falling snow, and the blade moves a little with every word. “I was sixteen when I swore to her. She’d thrown the keys to the old dungeons into the moat. For two hungry years she fed the north from her own kitchen. That was my kingdom, and it was real.”\n\n"
                + "“I scrubbed its floors.”\n\n"
                + "“I know. It didn’t change in one day. First came a wall, against robbers. Then the North Gate was shut. Then came a list. Every order was only a little worse than the one before, and I put my name under every one. One winter a family knocked. Nobody passes, that was the order. In the morning there were footprints, going away. Two of them were small.”\n\n"
                + "“Where did they go?”\n\n"
                + "“I never asked.” For the first time, her voice isn’t steady. “I’ve known since yesterday. One of them is lying over there, on the other side of the fire.”\n\n"
                + "Wren doesn’t turn to look. But the blade goes still.\n\n"
                + "“And me?” she says. “Did you know I was down there?”\n\n"
                + "“I heard laughter under the floor. I went down. You were lying on the stones, and you weren’t moving.”\n\n"
                + "“You *saw* me.”\n\n"
                + "“Yes.”\n\n"
                + "“And then?”\n\n"
                + "“Then I went back up,” says Ashe.\n\n"
                + "It’s so quiet that the snow makes a sound on the leaves.\n\n"
                + "“I had to say thank you. To you,” says Wren. Her free hand has gone to her cheek, to the scar. “It was still hot.”\n\n"
                + "“I know. I was standing there.”\n\n"
                + "“You let me say it.”\n\n"
                + "“Yes.”\n\n"
                + "Wren has to shift her grip on the knife. Her hand is wet. “He only wanted to take you home,” she says. “That boy. He said please. And I...”\n\n"
                + "“I taught him to lift his arm like that,” says Ashe. “And I showed you the gap. That was not you, Wren. That was me, both times.”\n\n"
                + "The snow falls on both of them. The knife stays where it is.\n\n"
                + "“There was a stove in the maids’ room,” says Wren after a long time. “It was the only good thing in that house. I always wanted to know who put it there.”\n\n"
                + "Ashe doesn’t say anything to that.\n\n"
                + "“You should have told me. All of it.”\n\n"
                + "“Yes.”\n\n"
                + "“I could still do it.”\n\n"
                + "“Yes,” says Ashe. “I won’t call for anybody.”\n\n"
                + "Wren breathes in, and out. Then she drives the knife into the snow, one finger’s breadth from Ashe’s ear, and stands up.\n\n"
                + "“I’m not done with you,” she says.",
                "He’s on his knees for the third time, and he still spreads his arms, from one wall of rock to the other. “Nobody,” he says. There’s no cloud in front of his mouth. “They’re asleep down there. They have children.”\n\n"
                + "Bramble raises his fist, and lets it drop again.\n\n"
                + "Wren climbs past the two of them, to where you can look down the far side. His valley lies there, white and blue in the evening light, and she starts to count, because she always counts.\n\n"
                + "“Forty-three,” she says.\n\n"
                + "The king turns his head.\n\n"
                + "“Chimneys,” says Wren. “All of them are smoking.” She sniffs. “Cabbage, I think.”\n\n"
                + "He tries to get up, and he can’t. So Bramble picks him up, the way you pick up a child, and carries him the last few steps. He’s light. There’s hardly anything left of him but ice.\n\n"
                + "Hroth looks down for a long time. His lips move. He’s counting them himself.\n\n"
                + "“Forty-four,” he says. “My sister’s house. Behind the hill.” He shuts his eyes and sniffs, too. “She burns everything.” He doesn’t open them again.\n\n"
                + "You lay him where he can see it.\n\n"
                + "Then you all look north. It’s already dark there, the fields, the roads, the woods. Only the castle is bright. There’s a light in every window.\n\n"
                + "“She did that when guests were coming,” says Ashe. “You could see it from three valleys away. Everybody was glad.”\n\n"
                + "“And now?” asks Oakes.\n\n"
                + "“Now it means she’s looking forward to us.”\n\n"
                + "Ansel stands a little to one side with his hat in his hands. The light falls on his face, and he looks like a man who can see his own house.\n\n"
                + "“There’s a side door,” he says. “By the kitchen. I still know the way.”\n\n"
                + "Wren stands beside you. She looks at the wall, and at the small dark spot in it. “Which of the two were you?” she asks. “The bigger one or the smaller one?”\n\n"
                + "“The smaller one,” you say.\n\n"
                + "She thinks about that. Somebody who sits at your fire tells the queen everything, and nobody has said yet that it isn’t you. Then she winds the long end of her green scarf around your neck. It’s still warm.\n\n"
                + "“Come on, Spark,” says Wren."),
            [8] = ("Are You Warm Enough?",
                "On the second day somebody comes down from the pass behind you, clattering. It’s Tobin, with the black pot on his back. After him come Marla and Ysolde, and the eight miners of the day shift, and Hale’s biggest mule.\n\n"
                + "“Go home,” says Ashe.\n\n"
                + "“She’s *our* sergeant,” says Tobin.\n\n"
                + "“Who’s looking after the town?”\n\n"
                + "“Idda,” says Marla. “She has the pan.”\n\n"
                + "At every mile of the road down to the castle there’s a lantern, freshly filled, with a card on it. “Nearly there. V.” Tobin puts them out, one after the other. “Waste of oil,” he says. His hands are shaking.\n\n"
                + "Wren walks beside Ashe. It doesn’t mean anything. It’s just easier to ask from there.\n\n"
                + "Around the last bend stands the North Gate, two wings of black oak, as high as a mill. The riders use another one, by the stables. This one was for everybody else. Over it hangs a lantern that nobody has lit in years. The wood is scratched, low down, on the outside, where people knocked.\n\n"
                + "You stop.\n\n"
                + "Wren has never seen you like this. You don’t look up at the gate, the way the others do. You look at the scratches.\n\n"
                + "“It was taller,” you say.\n\n"
                + "Beside it there’s a small door for the guard. Ashe feels along the top of the frame. The key is still there. “Wait,” she says, and goes in, and shuts the door behind her.\n\n"
                + "It’s quiet for a long time.\n\n"
                + "“What’s she doing?” asks Oakes.\n\n"
                + "Wren looks at you, and at the gate, and then she understands, before any of the others.\n\n"
                + "“Knock,” she says.\n\n"
                + "You shake your head.\n\n"
                + "“Spark,” says Wren. “Knock.”\n\n"
                + "You lift your hand. It takes a long time to get there. It isn’t a loud knock. Three times, low down, where the scratches are.\n\n"
                + "Then you hear a bolt on the other side, and a second one, and somebody pulling at something much too heavy for one person. Snow falls down from above. The big wings groan, and then they open, both of them, as wide as they’ll go, for the first time since that winter.\n\n"
                + "In the middle stands Ashe with a lantern. She’s out of breath.\n\n"
                + "“Come in,” she says. “It is cold.”\n\n"
                + "Nobody else goes first. They’ve all understood that much. You walk through, and you don’t look left or right.\n\n"
                + "Wren sees Ashe looking at your boots, and at the tracks they make, going in.\n\n"
                + "Wren turns her head away quickly. She doesn’t want to like this woman again. Nobody asked her.",
                "He’s on his knees, and he’s still trying to get to Wren.\n\n"
                + "He has torn down a curtain. He holds it out to her with both hands, the way you hold a blanket for a child, and it’s burning from one end to the other.\n\n"
                + "“Are you warm enough?” he asks.\n\n"
                + "“Get back!” shouts Bramble. Ashe has raised her sword.\n\n"
                + "Wren walks toward him. It’s so hot that she has to shut one eye, and the scar on her cheek pulls. Ever since he took off his hat, she has been asking herself what she would say to him. She had a lot. She had a whole list.\n\n"
                + "He looks at her. There’s somebody in there. He’s waiting for the answer.\n\n"
                + "“Yes,” says Wren. “I’m warm enough.”\n\n"
                + "“Really?”\n\n"
                + "“Yes, Ansel. You can go to bed.”\n\n"
                + "He breathes out. It’s a big white cloud, in all that heat. The curtain falls on the stones and goes out, and beside it lies an old man in a coat that’s much too big for him. Something black rolls under the table.\n\n"
                + "Nobody cries. Wren kneels down and buttons up his coat, because it’s open, and there’s something hard in the pocket. It’s the silver matchbox. She has seen it every evening for a year. She opens it. In the lid, on the gold, is the crooked V, and after it, much fainter, there are four more letters. When she learned the first one, she didn’t see that there were others.\n\n"
                + "*VEYRA*, reads Wren.\n\n"
                + "“It was in the small chest, in her room,” she says. “He took it out of there, and then they came for me. *That’s* what I stole.”\n\n"
                + "She sits there and holds it in her lap. “I told him to do it,” she says. “Last night. I said: whatever she’s done.”\n\n"
                + "You get the black thing out from under the table with the fire tongs, and she lets you put it in the box.\n\n"
                + "At the head of the table a chair has been pushed in, neatly. The queen didn’t stay to the end. Hale is gone, too. Only the chain is still swinging. On the queen’s plate lies a card.\n\n"
                + "*Now I am alone. So I will begin at the top of my list.*\n\n"
                + "You carry him out yourselves. Bramble digs. Oakes makes a board out of the chair, and Wren writes the name on it, all five letters. Tobin has taken off his cap, and so have the eight of the day shift. Ansel knew every one of them by name. In the evening you all sit around a fire in the castle yard, and it gets dark, and it gets darker, and it takes a while before anybody notices what’s wrong.\n\n"
                + "Nobody has lit the lamp."),
            [9] = ("Who Lights the Lamp?",
                "Bramble sits where the wind comes from. It’s dark in the castle yard, and nobody does anything about it. The lamp stands on the ground in the middle, and everybody looks at it as if it had said something.\n\n"
                + "“When did you see it?” asks Ysolde.\n\n"
                + "“What?” asks Tobin.\n\n"
                + "“With her. That something was wrong.”\n\n"
                + "It takes a while.\n\n"
                + "“She drank tea,” says Ysolde. “My teacher had already closed the curtains. I was sixteen. I wrote down that the patient was well.”\n\n"
                + "“I sold her nails,” says Marla. “Then more nails. Then locks.”\n\n"
                + "“She came down to see us once and shook hands with everybody,” says one of the day shift. “Our hands were black. The next time, she had gloves on.”\n\n"
                + "“My father wrote that she was so patient with him,” says Oakes. He doesn’t go on.\n\n"
                + "“She stopped saying good morning,” says Wren. “I was fifteen. It was a Tuesday. We all noticed, in the maids’ room. We put on thicker stockings, so she wouldn’t hear us.” She shrugs. “We thought all of you up there knew, too.”\n\n"
                + "Ashe has a cup in her hand. She hasn’t touched it.\n\n"
                + "“In the cellar,” she says. “That’s when I saw it.”\n\n"
                + "“That was two years later,” says Wren.\n\n"
                + "“Yes.”\n\n"
                + "“Two years!”\n\n"
                + "“I was away,” says Ashe. “I was winning.”\n\n"
                + "The wind turns, and Bramble turns with it. He has just heard somebody ask something, in a low voice, and everybody has gone quiet. It takes him a moment to realize that it was him.\n\n"
                + "“And what did you do?” That’s what he asked.\n\n"
                + "Nobody answers. It’s a good question. He has one of those himself, at every well.\n\n"
                + "Then somebody does answer. It’s you, and you have to clear your throat first.\n\n"
                + "“I told him the way,” you say. “Into the Spiritwood. He wanted to know where to hang the lamp. I didn’t tell anybody else.”\n\n"
                + "The fire is very loud.\n\n"
                + "“He asked me if I was warm enough,” says Wren after a while. “I said yes. Every time.”\n\n"
                + "Bramble moves over. It’s the windy side, but there’s room for two. You come around the fire and sit down beside him.\n\n"
                + "Then there’s a knock on the open gate, very polite, and everybody jumps up. A man in slippers is standing in the snow.\n\n"
                + "“I beg your pardon,” he says. “I believe I have run away.”",
                "The king has sat down against the door, and his crown is crooked. There’s no cloud in front of his mouth. “I can’t hear it,” he says. “She was holding my hand. She kept saying something, the whole time, and I was so tired.”\n\n"
                + "Pell takes off his cap. “I stood beside the bed, Majesty,” he says. “With the candle. She said: Stay. Night after night. Just that.”\n\n"
                + "“Oh,” says the king. “Just that.” He takes off the crown and puts it down beside him, like a cap you don’t need indoors. “I would have liked to,” he says.\n\n"
                + "There’s no bed behind the door anymore. There’s Ansel’s table, and everything on it is in order. The last sheet has no address. Wren reads it aloud. *I found it in the mine. It keeps them alive for the last thing they wanted, and nothing else is left of them. It lets go when they have it. But she wanted me never to leave her, and that is never finished. If somebody takes it out of them, they are themselves again, for one minute. Only gold holds it. Never touch it with your bare hand: it takes hold of whatever you’re missing. I could not do it.*\n\n"
                + "“Gold,” says Oakes. “Not the kind on the coins.” Wren looks into the lid of the matchbox. “And not this,” she says. “It’s as thin as a breath.”\n\n"
                + "You can see everybody from the window, that’s what the tower was built for. The town is no bigger than a hand, and beside it lie the woods.\n\n"
                + "“There’s no smoke,” says Wren.\n\n"
                + "It’s a four-day walk. You do it in two.\n\n"
                + "The whole town is standing between the trees, and nobody has a hat on. They’ve been waiting for you. Somebody has laid a blanket around Idda’s shoulders. The loom is still moving a little, because of the wind. She has put her head down on her arm, as if she were tired. On the cloth there’s a fire, and four people around it, and behind them, quite small, a town with a light in every window. Two of the four don’t have a face yet.\n\n"
                + "There are tracks in the snow, light ones, small ones. They go east.\n\n"
                + "“Idda sent her the wrong way,” says Ysolde. She has to say it twice.\n\n"
                + "Bramble digs. He says the names as he digs, out loud this time, one for each shovelful, and Hild, and Joren, and Ansel. Then: “Idda.” He lifts the shovel again. He opens his mouth, and nothing comes, and he stands there with the shovel in the air. It starts in his hands. Then all of him shakes, all there is of him, and he makes a sound that nobody has ever heard.\n\n"
                + "Somebody has him by the left arm. Somebody has him by the right one. They’re much too small for it, both of them. They hold on to him anyway.\n\n"
                + "“Salt,” says Bramble. “They called him Salt. He wanted it on everything. He kept getting up. *Once more,* he said. I broke his leg.”\n\n"
                + "Tobin has carried the pot out here, because he didn’t know what else to do. It falls into the snow.\n\n"
                + "“His ear,” says Tobin. “The left one.”\n\n"
                + "“A piece was missing.”\n\n"
                + "“That was a dog,” says Tobin. “He was six.” He comes up to Bramble. He’s half as wide. Everybody holds their breath. “And then?”\n\n"
                + "“I carried him. Until it got light. Until I found a healer.”\n\n"
                + "Tobin nods. He keeps on nodding. Then he picks up the pot, and fills a bowl with what’s left in it, and he takes the salt, a whole handful, and another one. He holds the bowl out to him with both hands, and the tears are running down into his collar.\n\n"
                + "“Eat,” says Tobin.\n\n"
                + "It must taste terrible. Bramble eats all of it. Wren and Ashe still haven’t let go of him. Behind his back they’re holding each other’s sleeves, too, and neither of them has noticed."),
            [10] = ("The Gold",
                "The last house before the desert has a red door, and you can smell the bread half a mile away.\n\n"
                + "Tobin has come along with you because of that door. He’s been walking faster and faster since morning. Now, thirty steps away, he stops. “You go,” he says to you. “I’ve forgotten how to do it.”\n\n"
                + "You knock. It’s gotten easier.\n\n"
                + "A man opens the door. He has flour up to his elbows and a bad leg, and a piece of his left ear is missing. He looks at you, and then at Wren, and at the thorns burned into her cheek. There’s a board on his wall, too. He reads it, as if to make sure. Then he limps to the shelf and starts counting out loaves.\n\n"
                + "“That’s six,” says Wren. “There are five of us.”\n\n"
                + "“I can count,” says the baker. “Somebody always turns up later.”\n\n"
                + "Then he sees who’s standing behind her.\n\n"
                + "The shop gets very quiet. Bramble has taken off his cap. He turns it around in his hands, once, and then again. His mouth moves, but nothing comes out.\n\n"
                + "“Once more?” says the baker slowly.\n\n"
                + "Bramble shakes his head.\n\n"
                + "“It hurts when it rains,” says the baker. “It never rains here. That’s why I live here.” He holds the first loaf out to Bramble over the counter. “You carried me all night and didn’t say one word. I’ve always wanted to know your name.”\n\n"
                + "“Tam,” says Bramble.\n\n"
                + "You’ve never heard him say that to anybody else.\n\n"
                + "The door opens again. Tobin is standing there with the black pot under his arm, as if he’d only gone out for water. His eyes are red. “It does need salt,” he says. “The soup. I’ve thought about it.”\n\n"
                + "Perrin looks him up and down.\n\n"
                + "“And that,” he says, “took you ten years?”\n\n"
                + "“I wrote you a letter,” says Tobin, and holds it out to him. It only has three words in it. Perrin reads them for a long time.\n\n"
                + "The sixth loaf is still lying on the counter. You go outside, because the shop is small. You leave the door open.",
                "Neferis sits on the steps of her own tomb, very upright. One of her hands is shaking. She holds it tight with the other one.\n\n"
                + "“I beg your pardon,” she says. “That was not I. Or perhaps it was. One never quite knows. That is the difficulty.”\n\n"
                + "“What did you do?” asks Ashe. “When you first noticed?”\n\n"
                + "“I had a girl beaten. She had broken a jug. It did me good.” Neferis says it the way you’d give a date. “I ordered all this the same evening. It is not hard, if one does it the same evening.”\n\n"
                + "Ashe looks at the floor.\n\n"
                + "“We need the gold,” says Wren. “All of it.”\n\n"
                + "“For another one?”\n\n"
                + "“Yes.”\n\n"
                + "Neferis looks at the scar on her cheek. “So she did not do it the same evening,” she says. “If you take it, there will be nothing left to hold me.” Her hand has come loose. It’s moving toward Pell’s throat, slowly, and she pulls it back as if she were ashamed of it. “Take it,” says Neferis. “Quickly. And then shut the door. There is a good one, of stone.”\n\n"
                + "She looks from one of you to the next. She stops at you.\n\n"
                + "“You have not said anything yet,” she says. “You will do it. And you will not open it, whatever I say. I shall say please.”\n\n"
                + "You haven’t shut a door since that night.\n\n"
                + "It’s heavy. Nobody helps you. It isn’t that kind of door.\n\n"
                + "At first it’s quiet. Then somebody knocks, three times, low down.\n\n"
                + "“Please,” says the voice. “I have changed my mind. It is so dark in here.”\n\n"
                + "You put both hands on the stone.\n\n"
                + "“Is somebody there? I can hear you. Please. It is cold.”\n\n"
                + "You know what that sounds like. You know it from the other side.\n\n"
                + "Ashe comes and stands beside you. She’s as white as chalk. She doesn’t tell you that you’re doing the right thing. She just puts her hand on the stone, next to yours, and leaves it there.\n\n"
                + "It takes until evening.\n\n"
                + "“Is it still shut?” the voice asks then. It’s a different voice.\n\n"
                + "“Yes,” you say.\n\n"
                + "“Good,” says Neferis. You can hear her breathe out. Something small falls on the other side and rolls away.\n\n"
                + "You stay there a while longer. “I didn’t stand there that long,” says Ashe. “Back then.”\n\n"
                + "On the way home there’s a sheet of paper on the red door. *Gone home. Perrin.* Wren reads it out loud twice, because it’s such a good sentence.\n\n"
                + "Then you come over the last hill, at night, and there’s the town. Lamps are burning on all thirty poles. There’s a light in every window, for the first time, in every single one. Wren stands still and counts them, and then she grabs Ashe’s sleeve. “All of them!” she says. “Look! All of them!”\n\n"
                + "She gets to be happy for one breath.\n\n"
                + "Nobody hits the pan.\n\n"
                + "The town wall has been swept clean, and in the middle of it lies a card. *Welcome home.* In the bakery the dough is still rising. In the inn the soup is warm, and there and in the hall all the chairs have been pushed in, neatly. There’s a card on every door, too, with a name on it, and below that: *Supper on the summit.*\n\n"
                + "In the smithy the crucible is sitting in the coals, red-hot and empty. On the anvil are the smallest hammer and a strip of paper. *Thin. Slowly. Count.*\n\n"
                + "The last card is out in the woods, by your fire, on the pole with the lamp. There was oil for nine nights, and those are long gone. Somebody has filled it up again. You take the card down.\n\n"
                + "*What a lovely idea, that lamp. I have fetched everybody you love. Do come. V.*\n\n"
                + "You read it until Wren takes it out of your hand. It was your idea.\n\n"
                + "She goes back to the smithy. She has never held that hammer before. You can hear it all night long, thin and slow, and a voice counting."),
            [11] = ("The Gate",
                "There’s a table beside the road to the summit, in the middle of the snow. It’s been set. The soup is still warm, and in front of every plate is a card with a name. There are four of them. *Wren. Bramble. Spark.* Ashe’s chair has armrests.\n\n"
                + "“None for me,” says Pell. He sounds almost offended.\n\n"
                + "Two miles farther up there’s another one. Fish, this time. The candles haven’t even burned down.\n\n"
                + "You all walk past it without a word. Then you hear something behind you, a quiet and very thorough noise. Ghelbak has been following you again since the pass, ten steps back, with all forty goblins, and with Hale’s big mule, because there was nobody else left to feed it. Now they’ve gone from plate to plate, and there’s nothing left on the first table, not even the cards.\n\n"
                + "“Not poisoned,” says Ghelbak after the third plate. “Needs salt.”\n\n"
                + "Wren laughs until she has to hold on to the pot on Bramble’s back. It does them all good. Then she stops very suddenly, because she remembers who always says that.\n\n"
                + "Toward evening you see the gate.\n\n"
                + "Ashe knows gates. Her family kept one for five generations. This one is as big as a hill, it stretches across the whole summit, and something about it is wrong. It takes her a moment. She’s never seen this before.\n\n"
                + "“The bolts are on the outside,” she says. “And somebody has hammered them flat. Nobody can ever draw them again.”\n\n"
                + "It isn’t there to keep anybody out.\n\n"
                + "You’ve gone up to it. Ashe sees you put your hand on a beam, and then on the next one. They’re all of one odd length.\n\n"
                + "“That’s maple,” you say. “From the Spiritwood. I cut that.” You walk on a few steps. “And this is Oakes’s road.” Somebody has taken it up off the pass, plank by plank. You don’t take your hand away. “It was for bridges.”\n\n"
                + "“Yes,” says Ashe. “My wall was against robbers.”\n\n"
                + "And now you can hear them on the other side, a lot of voices. They’re singing. It’s a birthday song, and they get stuck in the same place every time and start over from the beginning.\n\n"
                + "Wren shuts her eyes. Her lips move. “Fifty-three,” she says. “That’s all of them.”\n\n"
                + "“She makes them do that,” says Pell. “As long as they’re singing, nobody can leave the table.”\n\n"
                + "Ashe looks at her own hands. She has commanded three hundred people. She has always known what to do with a gate.\n\n"
                + "“Tell me what to do,” she says to the others.\n\n"
                + "That’s new. Everybody starts talking at once.",
                "The nine heads are lying side by side in the snow. “We have to tell you something, Majesty,” says the one with the beard, all by itself, very clearly. “This cannot go on.” There’s a small white cloud, and then eight more, one after another, each a little different.\n\n"
                + "Behind the gate they’re singing. They get to *high on the left*. This time they don’t start over.\n\n"
                + "It’s very still. Then you hear a hammer, once, and the peg flies out as if it had been waiting for that.\n\n"
                + "“Now!” shouts Wren. Bramble and the goblins hang on to the vine and pull. Down in the corners, everywhere at once, half a year of very bad knots comes undone.\n\n"
                + "The cloth comes down like snow off a roof. Behind it Ashe already has her back against the gate. It groans, and it moves, and it opens just wide enough for one person.\n\n"
                + "“You first,” she says to you through her teeth. “Get them.”\n\n"
                + "It’s a long table. On top of it, between the plates, stands Oakes, with a hammer from Marla’s apron. There are fifty-three people, all of them in paper hats. And every one of them has a flame in a ring of thorns on the cheek, drawn with candle soot. They look at you with wide eyes, and nobody dares to get up.\n\n"
                + "You go to the nearest one and pull out his chair for him. It leaves flour on your sleeve. It’s Tobin.\n\n"
                + "“It’s open,” you say.\n\n"
                + "That’s all it takes. A chair falls over, and then all the others. They run, and stumble, and carry each other. An aunt of Marla’s has a fish fork in her hand and looks ready to use it. Perrin limps out into the snow and tells everybody he meets, “It *did* need salt. All of it.” Over their heads the last griffins come in, and land.\n\n"
                + "“Forty,” counts Wren beside the gate. “Forty-one.” She touches each of them on the shoulder. Then she sees the thorns. She looks from one cheek to the next, and she loses count. That has never happened to her before.\n\n"
                + "“Forty-two, forty-three,” says one of the day shift, very quietly, as he passes.\n\n"
                + "“Is Hale there?” asks Wren. She has to clear her throat. “Has anybody seen Hale?”\n\n"
                + "“She has to hold the ladle,” says an old man. “Up at the house.”\n\n"
                + "“Fifty-one,” says Wren. “Fifty-two.” The gate is getting heavier. Ashe’s boots slide back a few inches, and she pushes them forward again. She held a gate shut once, for one night, and it wasn’t nearly as hard as this."),
            [12] = ("The Top Button",
                "“What color was the dress?” asks Wren.\n\n"
                + "“Blue,” says Ashe.\n\n"
                + "“How many tries did it take you to tie the bow?”\n\n"
                + "“Five. It was still a crooked bow.”\n\n"
                + "Wren nods. She doesn’t write anything down. She keeps looking at the hole in the steel, and at what comes and goes behind it.\n\n"
                + "It’s the third morning. The old people and the children have been taken down to the valley, with the goblins and one drum. The others are still sitting around your fire, below the last slope, and nobody asked them to: Tobin and Perrin, Marla, Oakes and his father, Ysolde, Pell, the day shift. Up there you can see a house, a small one, with a lamp in the window.\n\n"
                + "“We have nothing left,” says Oakes. “I just want to say it once. The gold is gone.”\n\n"
                + "Everybody looks somewhere else, so as not to look at Wren.\n\n"
                + "“I did that,” says Wren. “I’d do it again.” Her voice is rough. “Now I’ll never hear that sentence. I’ve thought about it for three nights, and I’ve noticed something.” She pokes around in the embers. “I would have liked to hear it. But I’m not waiting for it anymore.”\n\n"
                + "“The queen has Hale,” says Tobin.\n\n"
                + "“She’ll write a new list,” says Ysolde.\n\n"
                + "“She’ll get up again,” says Bramble. “Every time. I know how that is.” He looks into his bowl. “I don’t know what to do then.”\n\n"
                + "It’s quiet. Marla has something wrapped in a cloth on her lap. She unwraps it. It’s a breastplate, plain, no thorns, and high up in the middle she has left it open, narrow and pointed, like a splinter.\n\n"
                + "“So it can see,” says Marla.\n\n"
                + "Ashe takes off the old one. It’s dirty, with dried blood on it, and it has a hole in it. She doesn’t throw it away. She lays it in the snow next to Wren’s bag and puts on the new one, and Wren does up the buckles for her, over, under, and through. She’s as quick as a shuttle.\n\n"
                + "“Well, then,” says Wren.\n\n"
                + "Nobody has said that since the first autumn, when all four of you had packed, and then you stayed. Everybody gets up.",
                "The monster falls. The light inside the crystal goes out, and it shatters. In the middle of it, a woman in a torn black dress is lying on the floor. Her hair has come down.\n\n"
                + "For a moment, everything is quiet.\n\n"
                + "Then she gets up. She doesn’t want to, you can see that. Something is pulling her up by the collar.\n\n"
                + "“Don’t hit her anymore,” says Bramble.\n\n"
                + "He’s gone pale. He looks at her the way he must have looked, once, at a boy with half an ear. “She can’t stay down,” he says. “It won’t let her. You could hit her until morning.” He drops his fists. He walks over to her and puts his arms around her from behind, and holds her. He doesn’t squeeze. He just doesn’t let go. That’s what he did the very first time, when he was eleven and so afraid.\n\n"
                + "“Let go of me, please,” says Veyra.\n\n"
                + "Then the lights go out. The candles go, one after another, from the door to the table, and the stove, and last of all the lamp in the window. It’s so dark that Wren can’t see her own hand.\n\n"
                + "“I hate this,” says a voice. It’s a small one.\n\n"
                + "One light hasn’t gone out.\n\n"
                + "It’s purple, and it comes and goes. It moves through the dark. It comes closer.\n\n"
                + "“What is that you have there?” asks the queen. “That is mine.”\n\n"
                + "“No,” says Ashe. “Yours is cold.”\n\n"
                + "Two hands feel for it. They settle on it, the way you lay your hands on a stove when you come in from the snow. Then it’s dark, because the light is underneath.\n\n"
                + "“Warm,” says Veyra. She sounds surprised. “You came back.”\n\n"
                + "“I’m here,” says Ashe. “I’m staying.”\n\n"
                + "For one breath nothing moves.\n\n"
                + "*Tick.*\n\n"
                + "It’s only one spark. But Wren has seen it: the collar, and the top button. It’s made of mother-of-pearl. She undid it every evening for five years, with cold fingers, mostly in the dark, and she never once pulled a hair.\n\n"
                + "“Hold still, Majesty,” says Wren.\n\n"
                + "Under the button it’s as cold as a well. She takes hold of it. With her bare hand.\n\n"
                + "It comes out easily. It lies in her palm, and it waits. It has time. She feels it go through her, very politely, from one door to the next, like somebody looking for a place to stay. *A bed. Bread, sitting down. Somebody who counts you. Somebody who comes back.* It knocks on every door.\n\n"
                + "Somebody already lives there. Behind every one.\n\n"
                + "Wren opens her hand. You can hear it fall, and roll, and lie still."),
        };

        public const string PrologueTitle = "Four Doors";
        /// <summary>The scenes before the first act, for a new player, and the line that closes them.</summary>
        public static readonly (string title, string text)[] Prologue =
        {
            ("The gate",
                "It’s snowing. Your father knocks on the North Gate until his hand bleeds. Behind him stand your mother, your sister, and you.\n\n"
                + "“Please,” he says. “There are four of us.”\n\n"
                + "For a long time nothing happens. Then somebody speaks from behind the wood. It’s a young voice, and it’s shaking.\n\n"
                + "“Nobody passes.”\n\n"
                + "Your father sits down in the snow and opens his coat around all of you. He takes out his flint. It’s going to be a long night."),
            ("The guests’ door",
                "The bell has rung, and people are up on the benches, shouting. Down in the sand, a young man is trying to get back on his feet.\n\n"
                + "The huge man standing over him looks at him, and then at his own hands. He bends down, picks him up like an egg, and lays him over his shoulder.\n\n"
                + "There are two doors. One has bars, and he’s gone out through it every evening for more than twenty years. Tonight he takes the other one, the one with the carpet.\n\n"
                + "Nobody stops him. You’d have to be very brave to try."),
            ("The cell",
                "A girl wakes up on a stone floor, which surprises her. She can only open one eye.\n\n"
                + "It’s quiet. Somebody is holding a tin cup to her mouth. It has a dent in it, and the water is cold.\n\n"
                + "“Slowly,” says a voice that’s used to shouting.\n\n"
                + "The girl drinks. Behind the voice she can see the door. It’s still shut. She starts counting the stones."),
            ("The last door",
                "A woman stands in the dark and scratches at the sign on her steel shoulder until you can hardly see the flame in it anymore.\n\n"
                + "A boy is supposed to be keeping watch outside her room. He’s fallen asleep. She lays a blanket over his knees, very slowly, so her armor won’t creak. Then she goes to the horses.\n\n"
                + "She has never left a post before. She doesn’t look back."),
        };
        public const string PrologueEnd = "Four people, and four doors. It takes a few years, and a great deal of rain, before they’re all sitting at the same fire.";

        public static readonly Dictionary<string, (string title, string text)> Quests = new()
        {
            // Act 1
            ["quest.woodcutting.first-chips"] = ("Wet Wood",
                "In the morning everybody moves on, each of you alone. You follow the tall woman and practice your question. You don’t get far. There’s only one road, and a goblin chief is sitting on it with his band. He wants a toll, a thousand gold a head. None of you has that. An hour later you’re all back at the fire.\n\n"
                + "“Then we stay here until the road is free,” says the tall woman. Her name is Ashe. She has counted the gaps between the trees. “We need a fence before dark. Goblins come at night.”\n\n"
                + "“I can build one,” says Bramble. “I need twenty pine logs. Pine is straight.” He looks at the nearest tree as if he were already sorry. “Can you cut them for me?”"),
            ["quest.mining.first-vein"] = ("The Smithy in the Rain",
                "The fence holds. In the night something giggles outside, and then it goes away again.\n\n"
                + "“Now we need gold for the toll,” says Ashe. “The town pays for work. One of us has to go down and ask.”\n\n"
                + "The young woman points at the scar on her cheek. Her name is Wren. Bramble looks at his hands. Ashe pulls the blanket over her shoulder. Then all three of them look at you.\n\n"
                + "So you go into town. In front of a smithy with no roof stands Marla Flint, the smith. The rain has washed out her hearth.\n\n"
                + "“With twenty-five stones I can build a new one,” she says. “No hearth, no nails, no roofs. Get them from the hill. The ones from the creek burst. I can’t pay much, but I pay.”"),
            ["quest.act1.first-fight"] = ("Something in the Grass",
                "The watchtower stands halfway between the town and your woods. Sergeant Hale keeps watch there, with four people, one bad knee, and a voice that opens doors.\n\n"
                + "“Scouts,” she tells you. “There, in the tall grass. They’re counting us for their chief. If they tell him how few of us can hold a shield, he’ll be here tonight, and then the whole town pays. Chase off five of them for me, and he’ll have to guess.”\n\n"
                + "Something giggles. A pine cone flies into the woods.\n\n"
                + "“Ow,” say the woods.\n\n"
                + "Wren is standing between two trees with the pine cone in her hair. Hale sees her, and forgets what else she was going to say."),
            ["quest.fishing.cast-and-catch"] = ("Two for Everybody",
                "The loaf is gone, and there are four of you at the fire.\n\n"
                + "Bramble is sitting by the creek, fishing. He used to fight in the pits, and people give him plenty of room. When he thinks you’re not listening, he says sorry to a trout.\n\n"
                + "“Two for everybody,” he says. “That’s eight. And seventeen for the inn. They pay for fish there.” He turns the trout over in his big hands. “I went down myself. They closed the shutters.” He moves over to make room for you. “Twenty-five. Will you carry them?”\n\n"
                + "In the evening Ashe counts the gold for the toll. It’s enough for one. Nobody asks which one."),
            ["quest.herbalism.first-bundle"] = ("The Healer’s Question",
                "After all that rain, half the town is coughing. In the apothecary, Ysolde Fenn, the healer, counts her jars twice and gets the same bad number.\n\n"
                + "“I need twenty bunches of mint,” she says. “Then everybody gets hot tea tonight, before the cough turns into a fever. It grows along the creek.” She sets a small bag aside. “That’s enough for four cups. I have no idea who it’s for.”\n\n"
                + "At the door she calls you back. “The young woman with the burn on her cheek. Ask her something for me. Does the scar still pull when it’s cold?”\n\n"
                + "You ask. Wren waits for the joke. It doesn’t come. Nobody has ever wanted to know that before.\n\n"
                + "“Yes,” she says."),
            ["quest.farming.first-harvest"] = ("No Thorns on the Sack",
                "Tobin Reed, the innkeeper, pays you for the fish and doesn’t look at you. He’s the one who shut the door.\n\n"
                + "“Does the rain come through, out there?” he asks the fish.\n\n"
                + "“Yes,” you say.\n\n"
                + "He wipes the counter. It’s already clean. “Queen Veyra’s thorns are on every sack of flour,” he says. “If you bake with it, you can only feed the people she allows. I want flour from a field of my own. Three sheaves of wheat are enough for the first bread. Then nobody gets to tell me who I can feed.”\n\n"
                + "His field is full of stones. Get good enough with the pickaxe to break them, and plant his wheat. It grows by itself."),
            ["quest.cooking.first-supper"] = ("Eighteen Bowls",
                "“Eighteen bowls,” says Tobin. “Fourteen people are eating at the inn tonight, and I’ve got one pot and two hands. Can you help me cook?”\n\n"
                + "“Fourteen,” you say.\n\n"
                + "“I was never any good at sums.” He fills four bowls first, right up to the brim, and puts them in a basket with a cloth over it. That’s against the law. The fourteen look at him, and then they go on eating, a little louder.\n\n"
                + "“You bring them back tonight,” says Tobin. “House rule. The pot is washed when the last one is back.”\n\n"
                + "It’s midnight when you bring the bowls back. He’s still sitting beside the pot."),
            ["quest.act1.scout-hoods"] = ("The Old Man With the Lamp",
                "Every evening Ansel, the town’s lamplighter, goes from lamp to lamp with his silver matchbox. He hangs the last one on the old tree beside your fire.\n\n"
                + "“So whoever’s still out there can find us,” he says. “My girl hates the dark.” Then he looks at the four of you. “The rain’s running down your necks. You need chicken leather hoods, one for each of you, and fifteen cotton cloths to line them. And forty chicken feathers, that makes a pillow for everybody.” He coughs a little. “But those big mushrooms, the duskcaps, keep knocking over my light. Could you chase off six of them?”\n\n"
                + "“He lit the lamps in the castle,” says Wren later. “He’s all right. He was the only one who cried.” She doesn’t say when."),
            ["quest.smithing.first-shift"] = ("Which Way Should It Open?",
                "Your fence is finished, but it has a hole in it, where everybody goes in and out.\n\n"
                + "“That needs a door,” says Marla at the smithy. “Twelve copper bars, for the hinges and the bolt. And two copper helmets for Hale’s people, and then you don’t owe me a thing. Copper is all I have. Iron is for people you want back.” Eight mind goblins are sitting on the path to the copper. They have to go first. “Which way should it open?”\n\n"
                + "“Ashe says out.”\n\n"
                + "“And what do you say?”\n\n"
                + "“In,” you say.\n\n"
                + "Marla looks at you for a while. Then she makes hinges that go both ways."),
            ["quest.act1.bows-for-the-wall"] = ("Iron Boots",
                "Idda, the weaver, sits in the market. She’s very old and can hardly see, but at night she hears everything that goes by.\n\n"
                + "“Iron boots,” she says. “And nobody breathing in them. Everybody who runs from the queen comes down this road. She knows that, too.”\n\n"
                + "“Hale has four people on watch,” says Idda. “Bring them four pine spears for whatever gets close, and four roughwood bows for whatever doesn’t. And bring me twelve linen cloths, so I can wrap the grips. They slip when it rains.”\n\n"
                + "Then she gives you a green scarf. “For the one who stops in front of every house at night. She walks like a question. One end is longer, so somebody else can have some, too.” She listens. “You’re standing on one leg, child. Go on, go home.”"),
            ["quest.act1.medics-shelf"] = ("Good Bottles",
                "In the morning there’s a box of old bottles on the town wall. Somebody has washed them, twice. Nobody saw who it was.\n\n"
                + "“Those are good bottles,” says Ysolde, and puts both arms around the box. “Tell her that.”\n\n"
                + "Then she gets serious. “Somebody’s going to have to talk to that goblin on the road, and he won’t listen. Before that I want fifteen minor health potions on my shelf. Twelve common fillets for broth, because if you lose blood, you have to eat. And water and glass, twenty of each, so I can fill new bottles when these are empty.”\n\n"
                + "You tell Wren what Ysolde said.\n\n"
                + "“I don’t know what she’s talking about,” says Wren. Her sleeves are wet."),
            ["quest.combat.goblins-at-the-gate"] = ("Twenty in the Bushes",
                "“About twenty goblins are sneaking around between the town and your woods,” says Hale at the watchtower. “Go after the chief on the road, and you’ll have them at your back. So they go first. Keep a potion where you can reach it.”\n\n"
                + "Then Ashe comes out of the trees with a bucket, and Hale’s heels click together, all by themselves.\n\n"
                + "Ashe shakes her head, just a little.\n\n"
                + "“My knee,” says Hale, and starts talking about the weather.\n\n"
                + "In the evening Ashe counts the gold for the toll again. Now it’s enough for three. Nobody asks which three."),
            ["quest.act1.three-ways"] = ("Three Ways to Fight",
                "“One of the chief’s people has a shield, one of them flies, and one of them laughs at steel,” says Hale. “So you learn three ways to fight before you meet him. Ten wins with a blade, ten with a bow, ten with a spell. And learn to take a hit.”\n\n"
                + "It’s broad daylight, and Wren has come out of the woods. She holds the dented tin cup under Hale’s nose. “You gave me this,” she says. “Down there, when I woke up. You can have it back.”\n\n"
                + "“Keep it,” says Hale. “It’s not mine.”\n\n"
                + "“Then whose is it?”\n\n"
                + "“Blade, bow and spell!” Hale shouts at you, so loud that the crows fly up. You haven’t done anything."),
            ["quest.act1.last-stand"] = ("The Toll on the Road",
                "This morning Ghelbak, the goblin chief from the road, is standing in the inn. He slams one of the queen’s boards down on the counter. He can’t read, but he knows what she pays for a burned cheek.\n\n"
                + "“A thousand gold a head!” he roars. “Or give me the girl with the scar, and the road is free! For the whole town!”\n\n"
                + "No flour has come through for three weeks, and no salt. Everybody looks into their bowls. It’s quiet for much too long.\n\n"
                + "“No,” says Tobin, and nobody is more surprised than he is.\n\n"
                + "So there’s only one way left. Fight your way through Ghelbak’s Camp and beat him. Then the road is free, for the town and for the four of you."),
            ["quest.act1.town-hall"] = ("A House Without Bowls",
                "Ghelbak sits down in the grass and laughs until he coughs. Under that loud voice he’s thin, and so is everybody behind him. You tell them about it at the inn. Tobin picks up his pot and carries it out the door and all the way down to the road. The goblins stand in line for it. They’ve never done that before.\n\n"
                + "Across from the inn there’s a heap of stones with a staircase in it. You’ve walked past it every day. That was the Town Hall, says Tobin. When the queen had the town cleared out, her riders pulled that house down first.\n\n"
                + "“I said no to that goblin,” he says. He still sounds surprised. “And then I looked around, and everybody was looking into their bowls.” He wipes the counter. “I can’t even be mad at them. I’m the one who hands out the bowls.”\n\n"
                + $"He pushes a list across to you. {StoryTownHall.List()} “It’s a lot,” he says. “It was a big house. We need one with no soup in it. Just a table, and chairs, and a door that isn’t mine.”\n\n"
                + "Somebody at the back asks if that’s allowed.\n\n"
                + "“There’s no board against it,” says Tobin. “I looked.”\n\n"
                + "Oakes is already over there, asking the old beams if they’d mind doing it again.\n\n"
                + "“I know the road’s free,” says Tobin. For once he isn’t talking to the fish. He’s looking at you.\n\n"
                + "You take the list."),
            // Act 2
            ["quest.act2.deep-veins"] = ("Which Wall Holds?",
                "“There are eight people behind that gate,” says Marla. She has come up from the smithy with all her hammers. “But if we pull on it, the hill comes down on them. First I have to know which walls still hold. Dig along the gate, forty times, a little everywhere. Where it sounds hollow, nobody stands.”\n\n"
                + "“Crooked shafts,” says Oakes, and straightens the first prop.\n\n"
                + "In one wall there’s a black vein that Marla has never seen before. She takes her hand away from it.\n\n"
                + "“Not that one,” she says."),
            ["quest.act2.fertile-ground"] = ("Two Carrots Too Many",
                "Below the hill there’s a farm, the only one with smoke over the roof. You tell Hild, the farmer, about the eight people.\n\n"
                + "“What fits through a gap as wide as a cat? A small bottle. Bring me twenty of them, and ten carrots, and I’ll make soup, and that one can carry it in.” She means Wren, but she looks at the stove. “I haven’t looked at your cheek, girl. So nobody can say I have.”\n\n"
                + "Then she throws in two carrots of her own.\n\n"
                + "The bottles need corks, so practice your carving. And soup without meat is just hot water, so practice with your snares.\n\n"
                + "“They said thank you,” says Wren afterward. “It was dark in there.”"),
            ["quest.act2.clear-the-highway"] = ("Clear the High Road",
                "“The families want to bring blankets to the mine,” says Hale. “But there are bandits on the road, about twenty, and they steal the blankets. Clear the road for me.”\n\n"
                + "The bandits wear tin badges inside their coats. They used to be road guards. Now Queen Veyra pays them for every burned cheek they report. Hale has the same badge, and she takes no pleasure in this.\n\n"
                + "“I was lucky on a road once,” says Wren. “There was a horse behind me, at a crossroads. It stopped. Then it went the other way.”\n\n"
                + "“Lucky,” says Ashe, and gets busy with a strap."),
            ["quest.act2.palisade"] = ("Props and Rope",
                "“When the gate goes up, the hill will want to sit down,” says Oakes. “So I need props, a hundred and fifty birch logs. The town pays for every one. Birch groans before it breaks. And Idda needs a hundred flax for the rope that Bramble’s going to pull on. It has to be cut right, or the rope’s no good. Practice both.”\n\n"
                + "You’re sleeping in the empty miners’ houses now. At night something walks around outside and tries the doors. In the morning there’s frost in its footprints.\n\n"
                + "“Nobody passes,” says Ashe to the watch. Then she looks as if the words tasted bad.\n\n"
                + "You’re carrying a log past her, and you drop it."),
            ["quest.act2.winter-coats"] = ("The First Frost",
                "There was frost in the night, two weeks too early. So the head start is over. Everybody knows it, and they all dig a little faster.\n\n"
                + "“The day shift went in there in their shirts,” says Marla. “When they come out, they’ll be wet, and it’s freezing. Eight pig leather hoods, one for each of them. And ten linen ones, for us out here. My own tools have to stay at the gate, so make two bone awls first, for the sewing.”\n\n"
                + "The woman who pulled her child away hands out the linen ones. She puts the last one down in front of the gap, and looks the other way.\n\n"
                + "In the evening Wren counts out loud who’s at the fire. “Three,” she says.\n\n"
                + "“You forgot one,” says Bramble.\n\n"
                + "“No,” says Wren. Ashe goes on eating."),
            ["quest.act2.marsh-wings"] = ("Wings over the Marsh",
                "“Your birch logs aren’t getting to the mine,” says Hale. “The carts come through the marsh, and the marsh has teeth. Bloodwings, about twenty. I’ve lost two mules there. Without props nobody can lift that gate. Can you clear the way before dark?”\n\n"
                + "Bramble sits with the third one for an hour, until it stops shaking.\n\n"
                + "“It was tired,” he says.\n\n"
                + "In the evening Wren crawls out of the gap with eight empty bottles. “One of them asks me every day what I look like,” she says.\n\n"
                + "“And what do you say?” asks Bramble.\n\n"
                + "“Busy,” says Wren."),
            ["quest.act2.potions-for-the-watch"] = ("One Loaf",
                "At night a man comes out of the marsh with a lantern in his hand and knocks on Ysolde’s door. “The queen gave me this, and an hour’s head start,” he says. “She was so polite. Thank you.” He says thank you after everything, and his fingers won’t open anymore.\n\n"
                + "“What did you do?” asks Ysolde, the healer.\n\n"
                + "“I sold a woman a loaf. I didn’t see the thorns burned into her cheek. You’re supposed to look.”\n\n"
                + "“Sixty chamomile, so he can sleep,” says Ysolde. “And twenty small health potions for the mine. Fill a cauldron. It brews by itself.”\n\n"
                + "You tell the others at the fire. Wren gets up and goes. You find her at the gap in the hill, with her bag on her knees, and you sit down beside her."),
            ["quest.act2.hot-meal"] = ("The Lamp on the Pole",
                "“Twelve people are sitting in front of that mine, and they won’t go home without their own,” says Tobin at the inn. “They have to eat. One harvest medley for each of them. Twenty bass for the ones who are digging. And two hazel rods, so they can fish and have something to do with their hands. Hazel splits easily, so practice with the axe first.”\n\n"
                + "In the market Ansel, the lamplighter, is cleaning his best lamp. He’s going to hang it on a pole at the mine. “For whoever comes after us,” he says.\n\n"
                + "“A lamp also shows where people are,” says Idda at her loom, and twists her rope.\n\n"
                + "“That’s what it’s for, dear,” says Ansel, and trims the wick."),
            ["quest.act2.dam-wolves"] = ("Wolves on the Dam",
                "Above the mine the water stands as high as a house, behind an old wall. “It’s already dripping into the mine,” says Oakes. “I have to know if that wall will hold. But there are fifteen wolves up there, and I can’t look at a wall while something’s biting me.” When they’re gone, he knocks on the stones. “It’ll hold. As long as nobody touches it right here.”\n\n"
                + "Halfway across the dam, Wren turns around. Ashe is already standing at the very back with her sword drawn, and behind her come the wolves.\n\n"
                + "“You could have said something!”\n\n"
                + "“You would have run,” says Ashe. “On wet stones.” She’s right again."),
            ["quest.act2.stormglass-finale"] = ("The Man With the Lantern",
                "The props are up. Bramble pulls the rope, and the gate rises as high as his shoulders. The four of you run in, with Hale right behind you. Then it comes down again.\n\n"
                + "A man is standing in black water up to his knees, and his lantern doesn’t shake. Behind him, on a ledge, sits the day shift, eight people in a row.\n\n"
                + "“Not yet,” he says. “Two are still missing.”\n\n"
                + "Hale looks for the small cloud in front of his mouth. There isn’t one. “He died a long time ago,” she says quietly. “He just hasn’t noticed.”\n\n"
                + "He won’t let anybody out, not in a hundred years. So beat the Lantern Warden, and bring the eight home."),
            // Act 3
            ["quest.act2.watch-bows"] = ("How Deep It Is",
                "The day shift has come out to the farm, all eight of them, with shovels. It’s because of the field, they say. None of them looks at Wren’s scar, and every one of them says good morning to her.\n\n"
                + "“Something came out of the mine with the water,” says Joren, the farmer. “It lives in my ditch now. Nobody digs there alone. I need eight birch bows, one for each of them, and three thousand copper arrows. Six long hazel rods, so we can feel how deep it is. And a hundred and fifty turkey hides for boots. That water is ice.”\n\n"
                + "In the morning Ashe’s wet boots are standing on a dry stone. Somebody put them there. Bramble looks at the sky."),
            ["quest.act2.road-kits"] = ("A Light for the Door",
                "“There are six of us in this house now,” says Hild. She’s counting Joren and herself, and the four of you. “So that’s six pig leather coats, and six linen robes to wear under them. Three geode picks, the kind Wren thought up. The old ones went down the valley with the hens. And forty small health potions, because you’re standing in ice water all day long.”\n\n"
                + "She gives Wren a pair of gray socks. “They scratch,” she says.\n\n"
                + "In the evening Ansel comes by with his lamps. He hangs one of the good ones over the door and lights it with his silver matchbox.\n\n"
                + "“So you’ll have a light when you come home,” he says."),
            ["quest.act2.ridge-watch"] = ("Bow and Spell on the Ridge",
                "Hale has come out to the farm. “No riders for four days,” she says. “I don’t like it. They have to be somewhere. You can see the whole north road from the ridge. Will you go up and look?”\n\n"
                + "“Up there everything stays out of reach of a sword,” she says. “So twenty-five wins with a bow, and twenty-five with a spell. Nothing below level 8, that’s just chasing crows. Learn to take a hit, and practice with the pickaxe. The path is full of rocks.”\n\n"
                + "From the top you can see the bridge. Black riders are standing on it, in a row. They aren’t looking for tracks. They’re waiting.\n\n"
                + "“For what?” asks Wren.\n\n"
                + "Ashe is already running."),
            ["quest.act2.forge-armor"] = ("Where the Armor Comes From",
                "For the first time since the fish, Bramble walks through town by day. One shutter after another closes. This time he doesn’t notice. He goes to the smithy.\n\n"
                + "“Where do the queen’s riders get their armor?” he asks. He has washed his hands three times.\n\n"
                + "“From one forge,” says Marla. “In the crater.”\n\n"
                + "“Then we put it out,” says Bramble.\n\n"
                + "Marla clears off her anvil. “Iron is for people you want back,” she says. “Thirty iron bars, that’s armor for the four of you. Iron boots, four pairs. Ten bottles of Clear Mind, for whoever’s on watch.” Then she looks at a paper on the wall. “And sixty iron ore for the queen. If the town doesn’t send it, her riders come and get it. Ansel keeps that list. It’s for her bridges, she says.”"),
            ["quest.act2.before-the-mine"] = ("One Cabbage",
                "The town has come to the burial, but only to the far end of the field. They can see Wren, and nobody has put flour on the scar today.\n\n"
                + "Then an old man walks to the middle, puts a cabbage on the ground, and goes back without a word.\n\n"
                + "Tobin picks it up as if it were made of glass. “I need ten more of these, for soup,” he says. “Twelve hand pies, for the four of you and the eight from the mine. And water. The mine spoiled every well in town but one, and that one’s deep. So two hundred hemp for a longer rope, and two hundred and fifty cow hides for waterskins.” He looks across the field. “Today we eat together. Even if they stay over there.”"),
            ["quest.act2.reed-lurkers"] = ("Something in Your Boot",
                "At your fire in the woods, Wren is drawing a map of the way to the crater. It goes through the bog. She has marked every spot where something moved. She holds it out to Ashe. “Is that right?” she asks.\n\n"
                + "“Yes. Twenty-five of them,” says Ashe. “Marla’s cart cannot get past as long as they sit there. They have to go first.”\n\n"
                + "“You’ve got something in your boot,” says Wren.\n\n"
                + "“A stone.”\n\n"
                + "“Since Tuesday?”\n\n"
                + "The next day, out in the bog, the reeds stand up. You know that shape from Joren’s ditch. The Bog Lurkers used to live down by the sea, and they look as if they’re running from something."),
            ["quest.act3.ash-cloaks"] = ("Ten People",
                "It takes Marla half the winter to finish the armor. “I’m coming with you,” she says then. “The man at that forge is named Karn. He’s left-handed, and he burns his porridge. When I was twelve, he stood me on a box so I could reach the anvil.” She has never said that much about anybody.\n\n"
                + "“Behind his door the air burns,” she says. “So everybody needs a cow leather hood, and a hemp one under it, ten of each. Twenty oak staves, two for each, because the ground is thin there. And thirty medium health potions for the burns, three for each. One cauldron is slow. The shop sells a second one.”\n\n"
                + "“There are five of us,” you say.\n\n"
                + "Marla points over her shoulder with her thumb. Five of the day shift are standing there, with their hats in their hands. Nobody asked them."),
            ["quest.act2.cave-stingers"] = ("Forty-One, Forty-Two",
                "The way to the crater goes through the Ancient Caves, and there are crystal golems in the way. “Twenty,” says Marla. “They weren’t here when I was small. The five with the water buckets can’t get through as long as they’re standing there.”\n\n"
                + "Then the lamp goes out. It’s pitch-dark, and something scrapes over the stone. Somebody starts counting under her breath, to have something to hold on to. “Forty-one. Forty-two.”\n\n"
                + "Somebody else is counting, too, on the other side, the very same numbers.\n\n"
                + "When the lamp is lit again, Wren and Ashe are looking at each other. They both shut their mouths. Then the big crystal beside them gets up."),
            ["quest.act3.kiln_king"] = ("Only This One",
                "He’s standing at the anvil with his back to you. He hasn’t put the hammer down in three winters. Every knight who rode over that bridge is wearing his steel.\n\n"
                + "“Only this one,” says Karn. “Then I’m done. It’s not good yet.” Along the wall lie three hundred that weren’t good yet, either.\n\n"
                + "“Master,” says Marla.\n\n"
                + "He doesn’t hear her. He won’t stop by himself, and as long as his fire burns, the queen has armor for every man."),
            // Act 4
            ["quest.act2.steel-and-silk"] = ("Twelve in Each",
                "“Sixty oak logs for each boat,” says Oakes. “That makes three hundred. And fifty hemp cloths for five sails.” He’s never built a boat. He draws one in the sand overnight, and it’s right. “Six oak rods, one for every boat, and one for Bramble, or he’ll take mine.”\n\n"
                + "“And eight iron breastplates,” says Ashe, “for the ones who watch the road while we build.” Then she asks how many people fit in a boat.\n\n"
                + "“Twelve,” says Oakes.\n\n"
                + "“Fifteen?”\n\n"
                + "“If nobody breathes in.” He waits, but she doesn’t tell him why she’s asking."),
            ["quest.act3.crater-camp"] = ("Tea With Honey",
                "At night bells ring under the water, and people get up in their sleep and walk toward them. Ysolde has come from the town to help. She sits on the beach with a rope and holds on to whoever comes past.\n\n"
                + "“Twenty every night,” she says. “When they wake up, they each need a hot goat curry. Thirty medium health potions, because they walk right over the rocks. And I’m burning two hundred thyme against the bells.” That takes a big fire, so practice with your axe.\n\n"
                + "You stay up with her. “My teacher once gave a queen one night to live,” she tells you. “In the morning she sat up in bed and drank tea. With honey. He never understood it.”"),
            ["quest.act3.crater-wings"] = ("Behind the Leg",
                "Karn’s fire is out, and what lived in its warmth is hungry now. The Ash Drakes come down as far as the goats. “About thirty,” says Wenna. “Today it’s the goats, and tomorrow it’s the children. Go up there and chase them off, will you?”\n\n"
                + "Bramble stands in front of the huts with an oar. Something is holding on to his trousers. It’s a boy, a small one, and he didn’t run away from Bramble. He ran behind him.\n\n"
                + "When you come back, the drakes have been gone for an hour, and Bramble is still standing there. He doesn’t dare move his leg."),
            ["quest.act3.silk-road"] = ("A Line to Hold",
                "“Whoever’s out on the water has to feel somebody holding the other end,” says Idda at her loom in the market. “Bring me fifty silk cloths. I’ll twist lines out of them, ten for each boat.”\n\n"
                + "“And an anchor for each,” says Marla from across the street. “Sixty steel bars, twelve for each.”\n\n"
                + "When you get back to the bay, the first boat is floating. Twelve people are going out in it to try the lines. They want a cow leather coat each, and twenty-five people on the beach want venison skewers, because they’ll be up late.\n\n"
                + "Bramble will hold Wren’s line. Ashe says she doesn’t need one, and they leave it at that."),
            ["quest.act3.living-ash"] = ("It Is Looking for Its Smith",
                "When you come into the town, there’s nobody in the street. Karn’s ash has risen and come down the road from the crater. It walks from house to house and stops in front of every stove.\n\n"
                + "“It’s looking for its smith,” says Marla. She goes out to meet it, alone, with her biggest hammer over her shoulder. She doesn’t need it. “He’s done now,” she tells it.\n\n"
                + "Some of it lies down then.\n\n"
                + "“The rest don’t believe me,” says Marla. “I count thirty-five. If they find a stove with a fire in it, the whole street burns. Can you help me?” It’s the first time she’s ever asked anybody for something she didn’t pay for."),
            ["quest.act3.tidal-boat"] = ("Somebody Else’s Bed",
                "“Three boats are floating now,” says Oakes. “But they’ve got no masts and no oars. For those I need four hundred yew logs. Three people stand at the front of each boat, to fight off the serpents. That’s fifteen yew spears, and fifteen pairs of deer boots, because those don’t slip. And a hundred silk cocoons for more rope.”\n\n"
                + "Wren can’t swim. When she was small, she had to scrub the cistern under the queen’s kitchen, and sometimes nobody held the rope. Now she lies down on the water between the rocks, stiff as a plank, and sinks.\n\n"
                + "“You are fighting it,” says somebody above her. “Lie down on it like a bed that belongs to somebody else.”\n\n"
                + "When Wren looks up, there’s nobody there.\n\n"
                + "“You floated for ten breaths,” you say when she comes out."),
            ["quest.act3.deep-provisions"] = ("V",
                "“Nobody goes to sea hungry,” says Wenna. “Twenty-five forgefire pies, five for each boat. Four hundred deer hides to cover the boats. Ten silk hoods for the ones at the oars. And sixty eels, one for everybody.”\n\n"
                + "“There are sixty-one of you,” you say.\n\n"
                + "“I don’t like eel,” says Wenna.\n\n"
                + "Ansel has come, too, because boats need a light. In the evening he teaches Wren to read. Inside the lid of his silver matchbox, on the gold, somebody has scratched a crooked letter, very low down, the way a child would.\n\n"
                + "“V,” says Wren. “What’s that for?”\n\n"
                + "“For very old,” says Ansel, and shuts the box.\n\n"
                + "Then she writes a name on every pie. One says ASH. Ashe looks at it for a long time, and then she eats around the letters."),
            ["quest.act3.harpy-cliff"] = ("A Village Full of Thorns",
                "The rider has been standing on the cliff for three days. Now he comes down, very politely, and asks for a woman with a flame in a ring of thorns burned into her cheek.\n\n"
                + "They’re all on the beach, sixty-one people, and every one of them has a flame in a ring of thorns on the cheek, drawn with a burnt cork. The boy has one on each side. Wenna goes on gutting fish.\n\n"
                + "He looks down the whole row. For a moment his mouth moves, as if there was a time when he laughed at things like this. Then he looks at the boats. “Five,” he says to Ashe. “I would not wait for better weather.”\n\n"
                + "Back up on the cliff, he wakes the harpies.\n\n"
                + "“Thirty-five,” counts Ashe. “They have to go, or no boat gets out.”"),
            ["quest.act3.drowned_crown"] = ("Wait for Me",
                "“No ship has left this bay in three years,” says Wenna. “It’s not the weather. It’s Maris.”\n\n"
                + "She used to run the ferry. When they shut the gate in the north, she took people across at night and never asked for a name. One evening a very friendly woman came on board, and that night the boat went on without Maris. “Wait for me,” she called. They could hear her all the way up in the huts.\n\n"
                + "There’s a voice under the water. It’s still saying that, and it holds on to every boat. “Somebody has to go down and make her let go,” says Wenna."),
            // Act 5
            ["quest.act3.water-through-fire"] = ("The Wrong Shoulder",
                "Marla has come out to your fire with a measuring string. She measures Ashe twice. “More steel,” she says. “And ten people go into the ford first, to hold the ropes. They need ten steel breastplates, and ten Stoneskin Draughts, because the river throws stones. Sixty quartz to mark the way, it shines in the dark. And twenty goose stews for the cellar.”\n\n"
                + "A boy from the bay has come, two days on foot, with something that got caught in his father’s net. It’s Ashe’s old shoulder piece, with the scratched flame and thorns on it, and he gives it to Wren by mistake. She weighs it in her hand. The creek is right there.\n\n"
                + "“Here,” says Wren, and gives it to Ashe. “It’s yours.”"),
            ["quest.act3.reef-watch"] = ("Low Tide",
                "“Hale wants me for the big rope at the ford,” says Bramble. “First I have to go to the bay.” You and Wren go with him.\n\n"
                + "In the hut he hangs the rest of the line on the nail where the nets used to hang. Then he goes out to the reef and looks at the water. Wren sits down beside him.\n\n"
                + "“I let go of the line,” he says at last. “For a moment.”\n\n"
                + "“I know,” says Wren. “And then you didn’t.”\n\n"
                + "In the drowned tower the bells are ringing again. A few of Wenna’s people have come back to their huts, and they can’t sleep. “It’s only crabs,” says Bramble. “About thirty. Will you help me? Then they can sleep.”\n\n"
                + "Back home he goes to Hale’s cart and takes the big rope."),
            ["quest.act5.long-weave"] = ("So Much, and So Politely",
                "“Twenty people will be standing in the water all night, carrying the old ones across,” says Idda in the market. “Silk trousers next to the skin and deer chaps on top, and they won’t freeze.” The path down to the ford is full of rocks, so practice with your pickaxe, too.\n\n"
                + "Then she sighs. “And a thousand boar hides for the queen. It’s on Ansel’s list, for the bridges in the north.” She sews covers out of them until her fingers shake. “Bad work,” she says to each one, a little hoarse. “No heart in it.” And in every one she ties a knot, down in a corner, where nobody looks.\n\n"
                + "“That’s wrong,” you say.\n\n"
                + "“Yes,” says Idda. “I’ve woven before for somebody who ordered so much and so politely.”"),
            ["quest.act5.cold-ford"] = ("Warm Enough",
                "The clock has struck twice today, and by evening there isn’t a bed left in Ysolde’s back room. “Half of them have burns,” she says. “They can’t go through cold water like that. I need a hundred large health potions, and two hundred and fifty rosemary for the salve. And two hundred people need firewood, and something green to eat. Get better at both.”\n\n"
                + "When their village burned, a rider asked them if it was warm enough. “The queen would like to know,” he said.\n\n"
                + "Wren has carried the rosemary in. A woman with two children looks at the scar on her cheek. Then she moves over to make room on the bench.\n\n"
                + "“Does it hurt?” asks the smaller one.\n\n"
                + "“Only when it’s cold,” says Wren."),
            ["quest.act5.black-riders"] = ("Stop",
                "“Thirty-five tide serpents in the river,” says Hale at the ford. “I can’t send anybody into that water.”\n\n"
                + "While you fight them, Ashe walks along the bank, through the trees on the right, in the armor Marla has made her, with the old shoulder piece on it. She finds a scout there, alone. A moment later he’s flat on his back, and his helmet has rolled away, and he’s nineteen years old and breathing like a horse.\n\n"
                + "“I ran,” he says. “I ran all night. You never said stop.”\n\n"
                + "Ashe has her sword at his throat. Nobody can see them.\n\n"
                + "“Stop,” she says, and puts it away. “Go home.”\n\n"
                + "He laughs, and he’s crying, too. He runs off between the trees as if he’d been given a present."),
            ["quest.act3.springs-and-oil"] = ("Supper, Father",
                "The house with the clock stands beside the ford. As long as it strikes, the riders know when to come. Old Tock has locked himself in with it. His daughter wants to stop it.\n\n"
                + "“I need eighty silver bars for new cogs,” she says to you. “A hundred silver ore for the weights. And it takes eight people to hold the pendulum. It swings at head height, so eight silver helmets. Silver lies deep. Practice with your pickaxe.”\n\n"
                + "Then she puts his supper in front of the door, as she’s done every evening since she was small. “I had the fever,” she says. “He asked the queen for one more hour with me. She gave it to him.” She straightens the spoon. “I’m eighteen now. He hasn’t noticed yet.”"),
            ["quest.act5.short-days"] = ("Three Nights Without a Lamp",
                "“The old ones can’t walk through that river,” says Oakes. “I’m building rafts, out of a thousand yew logs. And Tobin wants twenty-five honeyed boar ribs and thirty corn, for the last evening in the cellar. The ten Plant Food are for his empty field.”\n\n"
                + "Ansel has a fever. For three nights nobody hangs up a lamp, and nobody gives it a thought. They’re quiet nights. No boots, no frost. Even Ashe sleeps, sitting up, with her mouth open.\n\n"
                + "On the fourth evening he’s standing at the old tree again, as white as a sheet. “You have to keep going,” he says.\n\n"
                + "“Go to bed!” says Wren. “Anybody would think they were paying you for it.” Everybody laughs, and so does Ansel."),
            ["quest.act3.clock_king"] = ("One More Hour",
                "“Tonight,” says the daughter. She has the silver cogs in her apron, and she opens the cellar door for you. “I can only get at the clock when he lets go of it. He winds himself up again, so you’ll have to do it three times. Please don’t hurt him more than you have to.”\n\n"
                + "“Not now,” says Old Tock without turning around. “I’m with my daughter. We still have an hour.” There’s nobody with him. A child’s coat is hanging on the chair beside him.\n\n"
                + "He winds up the clock, and then he winds himself up. “Just one more hour,” he says. “She’s still so small.” Beat him three times, until the spring breaks."),
            // Act 6
            ["quest.act3.hollow-lanterns"] = ("Light That Nobody Sees",
                "You still go to the town for bread, and Idda can hear from your steps that you have leaves in your boots. “It must be dark where you are now,” she says. “I’ll weave you a cover for the lamp. Nobody will see it from ten steps away. For that I need sixty frostlace cloths, and a hundred frostlace for the thread. Marla can make the frames out of six silver breastplates. And take twenty pepper sausages to the goblins. They took you in.”\n\n"
                + "Ansel strokes the cloth with his thumb. “But then nobody will find you,” he says unhappily. “Where should I hang the lamp now?”\n\n"
                + "You tell him the way. He’s the only one you tell."),
            ["quest.act6.thorns"] = ("Thorns That Walk",
                "The trees at the edge of the Spiritwood have pulled up their roots.\n\n"
                + "“Goblins may pass,” says Ghelbak. “Deer may pass. You not.” He counts on his fingers, and then on somebody else’s. “Forty trees. No hole, no bread. No bread, no soup.” He looks at you very seriously. “Make a hole.”\n\n"
                + "“They were good trees,” says Bramble. He walks along behind you and says sorry to each one of them."),
            ["quest.act6.goblin-guests"] = ("Boots for Guests",
                "“Forty goblins?” says Tobin at the inn. “And not one of them has shoes on? In this cold?” He rolls up his sleeves. “They’re hiding you, so they’re my guests, even if the woods are theirs. I’ll pay. Thirty fletcher’s pasties. Eighty pike, two for each. Forty pairs of fox boots, small ones, and wide in front. And maple rods, six of them, you said they want to learn to fish.”\n\n"
                + "They were afraid of Bramble for one whole day. Now the small ones sit on his boots at the stream. When one of them catches something, they all say sorry to it, in chorus."),
            ["quest.act6.black-line"] = ("In Front of Your Feet",
                "Every time you come back with the bread, arrows fly out of the undergrowth. Every one of them lands right in front of your feet.\n\n"
                + "“Nobody misses that well,” says Ashe. “They want us to go away.”\n\n"
                + "“They want us to stay alive,” says Wren. “That’s not the same thing.”\n\n"
                + "For years the rangers have been getting people out of these woods before the riders come. They’ve forgotten how you do that with words.\n\n"
                + "“About forty,” says Ashe. “They only listen to somebody who has beaten them. I would rather have them beside us than behind us.”\n\n"
                + "The next morning an arrow is sticking in the ground beside your fire. There’s a hare tied to it."),
            ["quest.act3.winter-store"] = ("Nearly Finished",
                "“It’s on Ansel’s list again,” says Oakes in the market. “Fifteen hundred maple logs for the queen’s bridges, all beams of one odd length. She doesn’t pay, but I do. And I need sixty obsidian bars for saws, because maple eats iron. They have to be forged well, so practice first.”\n\n"
                + "In the evening he has a letter from his father on his left knee and the list on his right. “My father writes that they need beams up there,” he says to you. “For his tower. Of one odd length.” He laughs, but not as if it were funny. “There must be a lot of people who need beams.”\n\n"
                + "Then he folds them both up. Good work is good work."),
            ["quest.act6.light-in-jars"] = ("What the Stag Wants",
                "The white stag hasn’t lain down in more than ten years. He runs through the woods in a circle. You tell Ysolde about it.\n\n"
                + "“Tie something over my eyes,” she says. “Then I can’t tell anybody the way.”\n\n"
                + "In the clearing she takes off the cloth and feels along his side, very slowly. There’s something black in there, no bigger than a plum pit. “Somebody tried it out on an animal first,” she says. “A thousand lavender, picked well, so that he can sleep for once. Fifty greater health potions for the wound. Fifteen frostlace hoods for whoever holds him, against the thorns.”\n\n"
                + "“What does it hold him by?” asks Bramble.\n\n"
                + "“What does a stag want?” says Wren. “To get away.” She pulls her blanket tighter."),
            ["quest.act6.moonlit-herd"] = ("It Is Out Before She Can Stop It",
                "The herd runs behind the white stag, because it’s never learned anything else, and last night it ran right through the place where the small goblins sleep. “Thirty,” counts Wren from up in a tree. “Somebody has to stop them before it gets dark.”\n\n"
                + "Then the branch breaks, and Ashe catches her by the scarf.\n\n"
                + "“Thank you,” says Wren. It’s out before she can stop it.\n\n"
                + "You wouldn’t think that could frighten anybody. But Ashe lets go of the scarf as if it had burned her. “Do not say that,” she says. “Not to me.”"),
            ["quest.act3.antler_saint"] = ("Good Morning",
                "In the morning not a single bird sings. The white stag has broken out of the thicket and stands trembling in the clearing, and behind him, between the trees, stand the black knights, shoulder to shoulder.\n\n"
                + "“Good morning,” says Kester. He speaks to Ashe the way you speak to somebody whose name you’ve forgotten on purpose. “The queen says that you may come home, deserter. The others may go. The one with the scar stays with me.”\n\n"
                + "“No,” says Ashe.\n\n"
                + "“No,” says Bramble.\n\n"
                + "“No,” says Ghelbak up in his tree, and nobody is more surprised than he is.\n\n"
                + "Kester draws his sword. He won’t leave without the two of them."),
            // Act 7
            ["quest.act7.black-glass"] = ("One Question a Day",
                "You’re back at the old ring of stones. “There’s no point in hiding,” says Ashe. “Somebody tells her every time.” The road to Hale goes north, and golems of black glass stand on it and turn everybody back. “Forty of them,” she tells you. “They have to go, or Oakes’s cart won’t get through.” Ashe pins up her hair and puts on the helmet. Three strands get away. They always do.\n\n"
                + "Wren isn’t speaking to her. But once a day she asks her one question, and walks off with the answer, like a dog with a bone.\n\n"
                + "“Kester,” she says today. “What was he like?”\n\n"
                + "“He laughed at everything,” says Ashe. “I put him on the night watch to keep the others awake.” For a moment she almost smiles. “He couldn’t whistle. His last note was always too high.”\n\n"
                + "Wren nods."),
            ["quest.act3.lowland-winter"] = ("No Smoke in the Lowlands",
                "A woman from the lowlands stands in the inn and asks what it costs to warm her hands. The riders have taken the fire out of all the stoves down there. “Nobody stays warm without her,” she says. “That’s what they told us.” She says it as if it were a bill she has to pay.\n\n"
                + "“It costs nothing,” says Tobin. Then he takes you aside. “Fifteen houses. That’s fifteen fox coats and fifteen pairs of frostlace leggings, so that one person from each can go out for wood. A hundred and fifty pieces of hawk leather for the roofs. And twenty-five roasted hawks. They haven’t had anything hot in a week.”\n\n"
                + "You take your flint and go from stove to stove. Ashe carries the wood. She didn’t ask if she could."),
            ["quest.act7.ash-road"] = ("A Road on Top of the Snow",
                "The snow in the pass is as high as a house, and Hale is on the other side of it.\n\n"
                + "“We can’t dig through,” says Oakes in the market. “So we go over it. Get me fifteen hundred ash logs, and I’ll lay a road on top. A hundred pieces of obsidian under the planks, like teeth, or they’ll slide. And ten obsidian shields to walk behind, with a hundred and fifty pieces of owl leather between them. The wind carries people off up there.”\n\n"
                + "He asked Ansel about those beams of one odd length. “There’s a river just that wide,” said Ansel, and drew it for him, with every stone. Oakes was so ashamed that he drew him the bridge for it. It hangs on one peg, high on the left. He tells everybody about that peg."),
            ["quest.act7.fever"] = ("Seven Oranges",
                "The winter fever has come to town. “Seven are sick,” says Ysolde. “Eighty taimen for broth. Sixty moonweave cloths, to cool them down. Twenty-five fish platters for the people nursing them. And ten Hunter’s Draughts for whoever hunts in this cold, or I’ll have seventeen.”\n\n"
                + "In the morning there’s a basket on the step of the inn, with a card in a beautiful hand: “Do get well. It is no fun otherwise.” There are oranges in it. Seven.\n\n"
                + "“Good guess,” says Oakes. Nobody looks at you, and they’re working very hard at it.\n\n"
                + "Every night somebody washes the bowls of the sick, out behind the inn. Wren looks out the window. It’s Ashe, on her knees in the snow, with red hands. Wren doesn’t mention it."),
            ["quest.act7.last-camp"] = ("What Was She Like?",
                "Tomorrow you’re going up to the pass, the four of you, Oakes with his planks, and Ansel, who knows the castle.\n\n"
                + "“After this there’s nothing but ice,” says Tobin. “So take twenty-five bear roasts. Fifteen hundred moonreed for mats, and two hundred pieces of bear leather on top, or you’ll be sleeping in the snow. And six briar rods, for the fish under the ice.” He salts the soup twice.\n\n"
                + "“What was the queen like, before?” asks Wren. Today she’s asking everybody.\n\n"
                + "“She always put her hand in the wool,” says Idda.\n\n"
                + "“She sang when she thought nobody could hear her,” says Ashe from the door. “It was terrible.”\n\n"
                + "“We had to sing on her birthday,” says Wren. “*High in our hearts.* Every year.”\n\n"
                + "“She hated the dark,” says Ansel, and trims the wick."),
            ["quest.act7.gargoyles"] = ("Mind the Step",
                "“They sit on both sides of the path, all the way up,” says Oakes. He has a plank on each shoulder. “Forty of them. When somebody walks past, they push. I don’t have a hand free. Can you go first?”\n\n"
                + "From the ridge you see it for the first time: a wall, and in the wall a gate, very small from here. You stand there a little too long.\n\n"
                + "“Is that it?” asks Wren. It’s the first thing she’s said to you alone since the stairs.\n\n"
                + "You nod.\n\n"
                + "All around you, stone heads turn. “Mind the step,” says one, in a friendly voice. “It would be such a pity.” Wren takes hold of your sleeve, and she doesn’t let go until you’re down again."),
            ["quest.act3.winter_king"] = ("Nobody Gets Through",
                "In the pass, a king lies under the ice with his whole guard around him. The queen once asked him for soldiers. He said no, and when she came to get them, he lay down here, in the snow, across the only road to his valley. It’s also the only road to Hale.\n\n"
                + "“Nobody gets through,” says Hroth, and gets up. His beard cracks like glass.\n\n"
                + "“We’re not here for your people,” says Ashe.\n\n"
                + "“That’s what they all said,” says Hroth.\n\n"
                + "She takes you aside. “I know this kind,” she says. “He’ll get up again. And once more. You’ll have to beat him three times.”"),
            // Act 8
            ["quest.act8.marching-supper"] = ("Guests With a Drum",
                "Forty goblins, farmers from the lowlands, a few old road guards: they’ve all come along behind you, and nobody told them to. “Nobody paid us, either,” says Ghelbak.\n\n"
                + "“An army marches on its stomach, and goblins have two,” says Tobin, and puts the pot on your fire. It hasn’t been washed since the ford. “Thirty elk dumplings for tonight. Thirty pumpkins, that’s soup for two days. And a hundred superior health potions for Ysolde, because pretty soon somebody’s going to hit back.”\n\n"
                + "“Pumpkin soup,” says Ansel. “My girl always liked that.” He’s cheerful today, and he has combed his hair. He’d like forty pieces of topaz, for forty small lamps. “Goblins are afraid of the dark,” he tells you quietly. “They just don’t like to say so.”"),
            ["quest.act8.blackguards"] = ("Two Pairs of Boots",
                "The guards in front of the castle salute Ashe, and then they fight. “Forty-five of them stand between here and the kitchen door,” she tells you. “When they lie down, stop.” Before every fight she says a name. She knows them all.\n\n"
                + "Two of them don’t fight. They take off their helmets, and they’re young, and they lay their swords in the snow. “We’d like to go home, Commander,” says one of them. His name is Oswin. The other one is called Marten.\n\n"
                + "“Then go,” says Ashe.\n\n"
                + "In the morning two pairs of boots are standing on the castle wall, side by side, very well polished."),
            ["quest.act3.eclipse-glass"] = ("She Wants to Be Looked At",
                "At night there’s a light in every window of the castle. Anybody who looks at it too long gets up and walks toward it, smiling. Ysolde has tied four people to the cart.\n\n"
                + "“Don’t look her in the face,” says Marla. “Bring me fifteen hundred obsidian. I’ll grind it until you can look through it and see nothing but windows. Everybody gets a piece. Sixty stormweave cloths, to hang in front of the tents. Twenty-five bear hoods for the watch, to pull down over their eyes.” She looks up at the lowest row of lights. “And twenty ash bows. What we can reach, we put out.”\n\n"
                + "One window down there is already dark. Every night somebody blows out the candle, from the inside. “Hale,” says Tobin."),
            ["quest.act3.three-weapons"] = ("Because Hale Would See It",
                "Last night the candle in the lowest window burned until morning. Everybody saw it.\n\n"
                + "Nobody shouts “Blade, bow and spell!” anymore. So Ashe says it, much too quietly.\n\n"
                + "“You won’t have time to think in that hall,” she says. “Fifty wins with a blade, fifty with a bow, fifty with a spell. Nothing below level 25, that’s just sweeping the yard. And I want you to be able to take a blow. Defense 50.”\n\n"
                + "You do it, one after the other, every morning, in the snow. You put your left foot too far forward. You always do.\n\n"
                + "Hale’s mule stands beside the cart and looks at you. It’s the big one, Captain, and it looks exactly like her.\n\n"
                + "You pull your foot back."),
            ["quest.act8.light-for-the-lost"] = ("Paid Out of Her Wages",
                "In the guardhouse all the queen’s orders hang on one nail. Wren reads them, all the way down to the first. “Whoever knocks in winter is let in and fed, and nobody asks. Veyra.” In between hangs a small bill. *One stove for the maids’ room. To be paid out of the commander’s wages.*\n\n"
                + "She finds Ashe outside with you. “Two thousand moonpetals along the road,” Ashe is saying. “They shine. Twelve scouts go out at night, and I want twelve back. Each one gets moonweave leggings, bear chaps, and a sapphire ring that the others can see.”\n\n"
                + "“I asked you about this,” says Wren, and holds the bill under her nose. “In the snow!”\n\n"
                + "“That’s why,” says Ashe. “It would have been a bribe.”\n\n"
                + "Wren opens her mouth, and shuts it. Then she takes half of the moonpetals."),
            ["quest.act8.wraiths"] = ("One Too Few",
                "The things that walk around the castle kitchen at night used to be guards, and they’ve forgotten how to stop. “Forty-five of them,” says the old housekeeper. “I used to fry eggs for them. Could you see to it that they get to lie down?” Behind her a stove is burning. She has kept it going for strangers, because nobody ever took back the first order.\n\n"
                + "In the evening she counts her maids. “Two too few,” she says, as she does every night.\n\n"
                + "“Here,” says Wren at the door.\n\n"
                + "The old woman puts her hand over her mouth. Then she touches the scar on Wren’s cheek, once around the whole ring, very lightly, as if the burn were still fresh. She looks past her. “And Lise?” she asks.\n\n"
                + "Wren looks at the floor. “No,” she says."),
            ["quest.act3.eclipse_queen"] = ("His Hat",
                "He’s burning. That’s the worst of it. He’s as warm as a stove, and everything he touches catches fire, the chairs, the curtains, the table with the plates. He goes from one of you to the next, as he did every evening, and he bends down to each of them.\n\n"
                + "“Is everybody warm?” he asks in Ansel’s voice.\n\n"
                + "Nobody can say anything to that.\n\n"
                + "“He can’t go on like this,” Wren says to you. “Not him. Please.”"),
            // Act 9
            ["quest.act9.cold-stove"] = ("It Is Only Your Fire Now",
                "The town has gone home, because somebody has to keep the stoves burning. Thirty poles stand along the streets, and nobody has lit a lamp on any of them.\n\n"
                + "“Nobody wants to be the next one who does that,” says Tobin at the inn. “Bring me thirty sapphires, one for each pole. They shine by themselves. And eight sapphire necklaces for the day shift, because the road to the mine is the darkest. Nobody comes out in the evening, so I carry supper to their doors. Twenty-five moonpetal roasts, and eighty snapper for tomorrow.”\n\n"
                + "He pays you. Marla scratches one of the coins with a nail. “Copper,” she says. “With a thin skin of gold.”\n\n"
                + "“It’s only your fire now, Spark,” says Tobin. “When you’re home, it’s the only one we can see from here.”"),
            ["quest.act9.rift-watchers"] = ("Eyes on the Road",
                "Between the castle and the town there are eyes on the road at night, a great many of them, and no faces. They float from one old fire to the next. They’re looking for lamps.\n\n"
                + "“They always found one,” says Ashe slowly. “Every night. Wherever we were.”\n\n"
                + "Tonight they float right past you, a hand’s breadth above the snow, and find nothing. For the first time in a year, everybody is glad it’s dark.\n\n"
                + "“You’re on this road more than anybody else,” she tells you. “I’ve counted forty-five. Put them out before they learn to look for people.”"),
            ["quest.act9.pell"] = ("Empty Hands",
                "The man in the slippers is called Pell. His ears are red, and he holds out two empty hands. “I carried the candles,” he says. “Nobody looks at you when you’re carrying a candle.”\n\n"
                + "Twelve others have run away from the queen with him. They’re standing behind the wall, because he’s the brave one. “They want to go home, over the pass. Twelve moonweave robes and twelve bear coats, would that be too much? And ten Frostward Draughts. Two of them come from the mountains and laugh at the cold. Your eight miners know the way. With a bloodstone sword each, they’d come back up and take them across.”\n\n"
                + "Then he sees the scar on Wren’s cheek, the flame and every thorn, and stops talking. He held the candle for that.\n\n"
                + "Bramble puts a bowl in his hands, because somebody has to."),
            ["quest.act9.stalkers"] = ("The Lamp Room",
                "“He had a room in the tower,” says Pell. “Ansel. Quite high up. He used to write there. He always locked it. If anybody knew how to get that thing out of her, he did.”\n\n"
                + "The tower stands behind the castle, and you can’t see where it ends. The queen has been building it for years, so that she can see everybody from up there.\n\n"
                + "“Something hunts around it at night,” says Pell. “It goes for anything that carries a light. I’ve counted them, from the window. Forty-five. They have to be gone before anybody gets to the door.”\n\n"
                + "So you go without a light. Pell walks in the middle and holds on to Bramble’s coat. He hasn’t noticed yet whose coat it is."),
            ["quest.act3.summit-ropes"] = ("His Father’s Hand",
                "The lower stairs are gone, so Oakes has come up from town. “I’ll build ladders,” he says. “Two thousand redwood logs. A hundred and fifty pieces of eagle leather for the rungs. Twelve ash rods, to pull things up. And twenty-five pairs of eagle boots, because the steps eat the soles. Four for each of the six of us, and one more for Pell. He’ll drop something.”\n\n"
                + "Then he puts his thumb on a broken step. It’s been planed in a particular way, from left to right, and then once back.\n\n"
                + "“That’s how my father taught me,” he says.\n\n"
                + "For three days he doesn’t ask a single tree if it minds. “Beams of one odd length,” he says from above. “For the bridges. There was no river, was there?”\n\n"
                + "It’s quiet below."),
            ["quest.act4.ridge-packs"] = ("Somebody Has to Stay Here",
                "You’re home for one evening, to pack. Something black grows on the tower steps and eats through your boots.\n\n"
                + "“A thousand nightshade, that kills it,” says Ysolde. “A hundred and fifty bloodstone, to lay under your blankets, because it won’t grow there. And eighty sea bream and thirty silverbeet, for six people and four days.”\n\n"
                + "Idda is sitting at your fire, with her small loom. She has never been out here before. “If there’s no smoke, everybody can see you’re away. I don’t climb towers at eighty-two. But I can put wood on.”\n\n"
                + "Wren hangs Ansel’s lamp on the old tree beside her, full.\n\n"
                + "“What am I supposed to do with a lamp, child?” Idda pulls Wren’s scarf straight, first the short end, then the long one. “Well, go on,” she says."),
            ["quest.act3.above-the-clouds"] = ("Hush",
                "“His room is past the twentieth floor,” says Pell. “It’s only stairs.” He has never climbed any without a candle.\n\n"
                + "On the nineteenth floor an old man is planing a step. “It is nearly finished,” he says without looking up.\n\n"
                + "Oakes takes the plane out of his hand. He runs his thumb over the wood, from left to right, and then once back. “It is finished, Father,” he says. “You can come down.”\n\n"
                + "One floor up, in front of a bedroom door, stands a man in a nightshirt and a crown. He has his ear against the wood. “Hush,” says the king. “She’s saying something.” Nobody gets past him to that door. You have to beat him first."),
            // Act 10
            ["quest.act10.sand-boots"] = ("Cooked by Day, Frozen by Night",
                "“Nobody goes in there for fun,” says Perrin. “It cooks you by day, and it freezes you by night.” He counts on his fingers. “Fifteen stormweave hoods. That’s three for each of you, because the sand eats one every two days. A thousand pieces of lynx leather, for a tent two layers thick. And ten bottles of Crafter’s Tonic for whoever has to sew a thousand pieces. Then you need six redwood rods, long ones. You push them into the sand. Where the end comes up damp, you dig.”\n\n"
                + "“The sand is supposed to be yellow,” says Pell. He’s read everything about it, and he can’t wait.\n\n"
                + "Tomorrow the brothers are going home, both of them. There’s an oven in town, and nobody to light it."),
            ["quest.act10.magus"] = ("Friendly Letters",
                "The Veil Magi carry the queen’s mail. She has sent them out in every direction with letters for the five of you, and there’s something true in every one. Bramble can’t read his. “Good,” he says. Ashe doesn’t open hers.\n\n"
                + "Wren reads hers out loud. *Dear child, you count everybody in the evening, and then you count the windows. So do I. We would get along so well.* She doesn’t say anything for a while. Then she lights the fire with it.\n\n"
                + "“We can’t let a single one fly home and tell her where it found us,” Ashe says to you. “She has to believe in that lamp. I’ve seen forty-five.”"),
            ["quest.act10.wells"] = ("One Sentence",
                "“Six days for five people, that’s thirty lynx chilis,” reads Pell. “The desert burns all day and freezes all night. So fifteen stormweave robes for the days, and twelve eagle leather coats for the nights. And a hundred grand health potions, because all the books stop at this point, and none of them says why.”\n\n"
                + "Bramble puts his ear to the sand. “Here,” he says, and you and Wren dig for water.\n\n"
                + "“Do you know what I want the gold for?” she asks. “Not so she’ll drop dead. If you take that thing out of her, she’s herself again. For one minute, Ansel wrote. That’s enough.” She tosses out a shovelful of sand. “She just has to look at my face and say it. *It was not you.* Four words. I have an answer, too. I’ve practiced it.”\n\n"
                + "She doesn’t tell you what it is."),
            ["quest.act10.night-drakes"] = ("One of Them Wears a Cushion",
                "Night Drakes follow you from dune to dune. “They’re waiting,” says Bramble. “For one of us to get tired. Fifty.” He looks at Pell, who is fast asleep and still walking. “Will you help me?”\n\n"
                + "One of them is wearing a saddle with a small embroidered cushion on it, and the saddle is empty.\n\n"
                + "“For Ashe,” says Bramble. “In case she gets tired.”\n\n"
                + "Everybody laughs. Then Ashe looks at the stirrups. They’re exactly the right length for her."),
            ["quest.act4.deep-ore"] = ("The Smallest Hammer",
                "“I need a crucible for that gold,” says Marla when you come home for supplies. “Two thousand cobalt ore. Ten pairs of cobalt boots for the ones who pour, that’s the day shift, Oakes, and me. And fifteen leather hoods, because hot gold spits, and hair burns. Ten of us will be pouring, and five more will be standing right next to us no matter what I say. The two Reeds first.”\n\n"
                + "Somebody has to carve the mold. “Practice until your hand is steady,” she says. “Oakes won’t touch wood these days.” He’s sitting beside his father, and they’re both looking at their hands.\n\n"
                + "She puts the smallest of her seven hammers down in front of Oakes. “My Joss and I made it. For a child. None ever came. It’s never hit anything. That’s not good for a hammer.”\n\n"
                + "She picks his pencil up off the floor and puts it behind his ear. He leaves it there.\n\n"
                + "From the door you can see the lamp over the woods. “Nobody’s come yet,” she says. “The queen looks for a lamp, not for houses. Ashe said so.” She knocks on the wall, twice. “Hurry up out there.”"),
            ["quest.act10.map"] = ("The Queen Under the Sand",
                "Pell has come home with you because of the library. That’s where he found the temple, in a cookbook, on the back of a recipe. His hand shakes with joy as he draws the map.\n\n"
                + "“It’s dark down there,” he says. “We need ten Moonwort Draughts, two each, or we won’t see a thing. And it’s cold. Fifteen pairs of stormweave leggings, so everybody can wear three at once. Twenty-five wolf jerkies for the five days there and back. And a hundred and fifty pieces of direwolf leather, to pack the gold in.”\n\n"
                + "He turns the recipe over. “Neferis had herself buried in all that gold. The books say it was vanity. But it says here that she counted the bolts herself. From the inside. Who does that out of vanity?”"),
            ["quest.act10.neferis"] = ("Is It Still Shut?",
                "Somebody has been here before you. The doors have been broken open, with a great deal of patience, and half of the gold is lying on the steps. Next to it stands a small folding chair with an embroidered cushion.\n\n"
                + "“Is it still shut?” asks a voice in the dark. “Please. Tell me it is still shut.”\n\n"
                + "None of you can. Then something comes up the steps, very fast, crying as it comes.\n\n"
                + "“That gold is the only thing that helps against her,” says Wren. She means the other one, in the north. “We’re not going back without it.”"),
            // Act 11
            ["quest.act4.ridge-fires"] = ("So That They See Us",
                "“They have to see that somebody’s out here,” says Wren. “So we’re lighting a fire on every rock.”\n\n"
                + "She keeps a book now, and in the evening she reads out loud what everything is for. “Twelve goblins are looking after the fires. So we need twelve pairs of moose boots, and twelve pairs of spidersilk shoes over them, so nobody hears them. And eight cobalt swords, because Ghelbak says eight of his can hold one without cutting themselves.” She looks up. “No more secret lists. I don’t care if you’re bored.”\n\n"
                + "You light them, one after another, up to the last rock. Behind the gate the singing stops for a moment. Then it goes on, a good deal louder."),
            ["quest.act11.weavers"] = ("A Wall of Thread",
                "Something is spinning a wall across the ridge, thread by thread, and it doesn’t even look up while it works. “Forty-five,” counts Wren. “By tomorrow they’ll be finished, and then we won’t get to the gate at all. Can you stop them?”\n\n"
                + "She lays a finger on the web. “Bad work,” she says. Then she stops. That was somebody else’s line. She even said it in the same voice, a little hoarse.\n\n"
                + "“No heart in it,” says Bramble after a while, because somebody has to finish it."),
            ["quest.act4.ward-cloth"] = ("Down in the Corner",
                "The gate is hung with cloth from top to bottom. So much, and so politely ordered. Wren climbs up at night and feels along the hem with her eyes shut, down in the corners, where nobody looks. She finds the first one with her thumb. It’s a very bad knot.\n\n"
                + "“Idda did it everywhere!” Wren calls down. You can hear that she’s crying, and that she’s laughing. “In every single one!”\n\n"
                + "When she’s back on the ground, she counts on her fingers. “A thousand spidervine, that’s a rope through all the knots. Two hundred griffin feathers for the arrows that carry it up. Twenty-five wayfarer’s stews, for whoever comes down at midnight. And six long cedar rods, for the corners I can’t reach. The cedars up here are as hard as bone. Practice with the axe first.”"),
            ["quest.act4.cold-stars"] = ("They Only Want to Land",
                "The Dawn Griffins have their nests up there, behind the gate. They haven’t been allowed back to them in years. They circle over the summit, day and night, and go for whoever is standing below.\n\n"
                + "Bramble looks up for a long time. “Sixty,” he says. “They’re just tired.” Then he looks at Wren, who is hanging from the gate on her rope. “But she’s up there every night. Will you help me?” He’s already holding your boots."),
            ["quest.act4.ward-bars"] = ("The Peg",
                "Every evening they get stuck in the same place. Tonight Wren sits up in the snow. “That’s wrong!” she says. “I had to sing that every year. It goes *high in our hearts.* They’re singing *high on the left!* That’s for me! It’s Oakes’s peg! The whole gate hangs on it, and he’s sitting right under it.”\n\n"
                + "“When he knocks it out, everything comes down on us,” says Ashe. “Five hundred cedar logs to prop it up, and fifteen cedar bows to cover us. And her candles shine through every crack. Whoever sleeps in that light gets up and walks toward it. An emerald keeps it out, one for each of the thirty tents, and ten emerald necklaces for the watch.”\n\n"
                + "“Goblins sing back,” says Ghelbak. “Then he knows.” And forty goblins do. It’s terrible. Behind the gate somebody laughs."),
            ["quest.act11.many-heads"] = ("All of One Opinion",
                "Something with nine heads is lying in front of the gate. “That’s the council,” says Pell. “They all told her the truth, one evening, at one table. She said they should stay together, since they agreed so well.”\n\n"
                + "Ghelbak looks into the pot. “What would Tobin do?”\n\n"
                + "“He’d ask if they’ve eaten,” says Wren.\n\n"
                + "So Ghelbak counts. “Thirty basilisk stews. Thirty emberroot in it, makes big heads sleepy. But you must brew it right, or it goes bang. Practice first. And a thousand griffin leather, for my goblins, to put on.” He thinks about it. “They carry the plates. Nine heads, much teeth.”\n\n"
                + "He carries the first plate himself. Then all thirty are standing there. The nine heads look at them, and then all nine say the same word. “More.”"),
            ["quest.act3.astral_hydra"] = ("Nine at One Table",
                "The plates are empty. The nine heads rise up in front of the gate, all at the same time and all to the same height.\n\n"
                + "“Nobody leaves the table,” they say with one voice. It’s quite a friendly voice. One of them has a small white beard, and tears are running into it. It says it all the same.\n\n"
                + "“As long as they’re lying there, that gate can’t open, not from the inside and not from the outside,” says Ashe. “I don’t think they want to do this. They just can’t say so anymore.”"),
            // Act 12
            ["quest.act4.long-dark"] = ("The Patient Is Well",
                "“Whatever’s sitting up there drinks the strength out of everybody who comes near it,” says Ysolde. “I need a thousand voidlotus. I’ll boil them for three days, and that’s our tea against it. And a hundred royal health potions, the best there are. Fifteen of us are coming up to that house with you, and three have a coat. So twelve moose coats, or we’ll be frozen solid before she says good evening.”\n\n"
                + "Beside her lies an old book from the castle, from her student days. At sixteen she wrote in it: *The patient is well.* Now she picks up the pen and writes it once more, underneath, with today’s date and a different name.\n\n"
                + "“This time it’s true,” she says."),
            ["quest.act12.tyrants"] = ("They Have Knelt So Long",
                "They used to be lords. They came to pay their respects, and she said they need not get up on her account. Now they have ice on their shoulders and crowns on their heads, and they go for anybody who’s standing upright.\n\n"
                + "“They’re kneeling on both sides of the path, forty-five of them,” Ashe says to you. “The others have no armor. They can’t follow us until the path is clear.”\n\n"
                + "“You can get up,” she says to each of them before she draws. Not one of them remembers how."),
            ["quest.act12.ruby-road"] = ("Everybody",
                "The snow on the last slope is so bright that people walk in circles. Bramble wants to lay a red line. “Sixty rubies,” he says. “One every ten steps. So everybody finds the way back.”\n\n"
                + "Where the line ends, he puts up a tent made of two hundred pieces of wyvern leather. “Fifteen pairs of spidersilk leggings,” he says. “One for each of the fifteen. She took them from their supper, in their aprons. And thirty wyvern steaks. Hot. For afterward.” It’s good to hear somebody say that word.\n\n"
                + "“She won’t be coming down with us,” says Wren. “If that’s what you mean.”\n\n"
                + "Bramble puts down the next ruby. “Somebody should lay it for her, too,” he says."),
            ["quest.act4.every-weapon"] = ("Left Foot",
                "“She hits harder than anybody you know,” says Ashe. “A hundred wins with a blade, a hundred with a bow, a hundred with a spell, and nothing below level 50. And Defense 90. I want you on your feet when it’s over.”\n\n"
                + "So you do it once more, all of it, in the snow, in the order Hale taught you. Ashe stands across from you, with the new breastplate and the light in it. Hale’s mule stands off to the side.\n\n"
                + "“Left foot,” says Ashe.\n\n"
                + "You haven’t put it too far forward. You look down. It’s exactly where it belongs.\n\n"
                + "“I know,” says Ashe. “I just wanted to say it for her.” The mule turns around and goes back to its hay."),
            ["quest.act4.last-supper"] = ("One Place More",
                "“Tomorrow we’re going up there,” says Tobin. “So today everybody eats a real meal, sitting down. I need thirty manticore kebabs and a hundred and fifty swordfish. Fifteen hundred ironwood logs for the table, Oakes says. And sixty voidweave cloths to spread on it.”\n\n"
                + "“It has to last,” says Oakes. It’s his first piece of work since the peg, and a long one, for the whole town.\n\n"
                + "Tobin cooks, and Perrin salts, and each of them pours out what the other one has done, until it’s right.\n\n"
                + "They’ve set places for Idda, and for Hild and Joren, and at the very end one for Ansel. Nobody has said who set that last one. Wren sees it and walks away. Then she comes back with a candle end, and puts it on the plate."),
            ["quest.act4.sentinel-ledger"] = ("It Is Finished",
                "“Eighty,” says Oakes’s father. “I know every one of them. We built all of it together.” Nobody ever sent them home, so they’re still standing around up there with their tools, and they won’t let anybody by who doesn’t work there.\n\n"
                + "He walks up to the first one with his plane under his arm. He looks at the joints in the steps, very closely, and he takes his time. “It is finished,” he says. “It’s good. You can go home.”\n\n"
                + "One of them puts down his hammer. He sits down in the snow and looks at his hands.\n\n"
                + "The others don’t believe it yet. “You have to tell them, too,” the old man says to you. “A little louder than I can.”"),
            ["quest.act4.hollow-throne"] = ("This One Stays Open",
                "It’s only a small house. *Lamp House*, it says over the door, in a child’s crooked letters.\n\n"
                + "“A whole set of armor,” Marla says to you. “From the helmet to the boots, level 70, or you stay outside. And the best health potions Ysolde has taught you to brew.” She knocks on your breastplate, twice. “That one will hold.”\n\n"
                + "The door falls shut by itself. It’s the hinges. Marla puts her foot in it, and Oakes his shoulder, and Tobin the pot. Behind them the whole day shift stands and pushes.\n\n"
                + "“This one stays open,” says Tobin.\n\n"
                + "“There you are at last,” says Veyra. “Who would like to begin?”\n\n"
                + "Everybody looks at you. You go in."),
        };
    }
}
