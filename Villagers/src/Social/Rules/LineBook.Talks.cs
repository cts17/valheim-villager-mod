// Pure data: no UnityEngine, no game types (the rules tests compile this file on its own).
namespace Villagers
{
    /// <summary>Talks between two or three villagers, and the tales told at the fire.</summary>
    internal sealed partial class LineBook
    {
        private static LineBook Build()
        {
            var b = new LineBook();
            Talks(b);
            NewsTalks(b);
            RivalTalks(b);
            RoadTalks(b);
            Family(b);
            Tales(b);
            Visits(b);
            Remarks(b);
            Reactions(b);
            Greetings(b);
            return b;
        }

        // ---------- a Priest on their round (A), to whoever needs it (B) ----------

        private static void Visits(LineBook k)
        {
            const string v = "visit";
            k.Add(v, "visit:grief", "A: You're carrying something heavy, <b>.", "B: It's quieter without them. {despair}", "A: Then let's be quiet together a while.");
            k.Add(v, "visit:grief", "A: Tell me about them, <b>.", "B: They laughed at everything. Even my jokes.", "A: Then they were kind as well. {>shrug}");
            k.Add(v, "visit:grief shrine", "A: The All-father keeps a place at his table, <b>.", "B: They'd complain about the seat. {laugh}", "A: Good. He likes that sort.");
            k.Add(v, "visit:grief church", "A: I lit a candle for you both this morning.", "B: Did it stay lit?", "A: All through prayers. {>bow}");
            k.Add(v, "visit:rivals", "A: Still not talking to <other>, <b>?", "B: There's nothing to say.", "A: Then start with good morning. It costs nothing. {>shrug}");
            k.Add(v, "visit:rivals", "A: What did <other> do, <b>?", "B: ...I've forgotten. But it was bad.", "A: Then it can't still be your trouble. {laugh}");
            k.Add(v, "visit:rivals shrine", "A: A feud feeds nobody but ravens, <b>.", "B: Tell <other> that.", "A: I'm telling you first. {point}");
            k.Add(v, "visit:rivals church", "A: Could you forgive <other>, <b>? A little?", "B: How little?", "A: Enough to pass the salt. {>laugh}");
            k.Add(v, "visit:low", "A: I came to see how you are, <b>.", "B: I've had better weeks.", "A: Tell me about this one. I have time.");
            k.Add(v, "visit:low", "A: You look tired, <b>.", "B: Is it that plain?", "A: Only to someone looking. That's why I look. {>thumbsup}");
            k.Add(v, "visit:low b:hungry", "A: When did you last eat, <b>?", "B: What day is it?", "A: Too long ago, then. I'll have a word with the cook. {>bow}");
            k.Add(v, "visit:low b:nobed", "A: Still no bed of your own, <b>?", "B: The floor knows me well by now. {shrug}", "A: Everyone deserves a better friend than a floor.");
            k.Add(v, "visit:low shrine", "A: The runes were kind to you this morning, <b>.", "B: What did they say?", "A: That someone would come by to cheer you up. {laugh}");
            k.Add(v, "visit:low church", "A: You were in my prayers this morning, <b>.", "B: Did you ask for less rain?", "A: I asked for you to be well. The rain is next. {>laugh}");
        }

        // ---------- at home ----------

        private static void Talks(LineBook k)
        {
            const string t = "talk";
            // the day and the weather
            k.Add(t, "home morning", "A: Sleep well?", "B: Like a stone. You?", "A: Like a stone with a bad back. {shrug} {>laugh}");
            k.Add(t, "home morning", "A: Early start today.", "B: The sun got up. Seemed rude not to. {shrug}");
            k.Add(t, "home morning b:nightowl", "A: You look awful, <b>.", "B: It's morning. Nobody should be seen in the morning. {nonono}", "A: The hens manage it. {laugh}");
            k.Add(t, "home morning a:earlyriser", "A: I've been up since before the birds.", "B: Did you wake them, or did they complain?", "A: One complained. I complained back. {shrug} {>laugh}");
            k.Add(t, "home evening", "A: That's the day done, then.", "B: Done, or given up on?", "A: Same thing, after sundown. {laugh}");
            k.Add(t, "home evening", "A: Listen. Quiet out there tonight.", "B: Don't say it out loud. That's how it starts. {nonono}");
            k.Add(t, "home rain", "A: Will it ever stop raining?", "B: It stopped once. We talk about it still. {shrug} {>laugh}");
            k.Add(t, "home rain b:job:farmer", "A: Foul weather, this.", "B: Not if you're a turnip.", "A: I'm not a turnip, <b>.", "B: No. Turnips complain less. {laugh}");
            k.Add(t, "home rain", "A: My boots have been wet for three days.", "B: Dry them by the fire.", "A: I did. Now I have small boots. {despair} {>laugh}");
            k.Add(t, "home storm", "A: Thor's in a temper.", "B: He dropped something heavy, that's all.", "A: On whom? {shrug}");
            k.Add(t, "home storm a:nervous", "A: That one was close. Did you count? {cower}", "B: Count what?", "A: Between the flash and the noise. I got to one.", "B: Then stop counting and come away from that tree.");
            k.Add(t, "home snow", "A: Cold enough to freeze a troll's nose.", "B: Have you seen a troll's nose? That'd take a week. {laugh}");
            k.Add(t, "home clear day", "A: Good day for it.", "B: For what?", "A: Anything. Isn't that the point? {shrug}");
            k.Add(t, "home clear night", "A: Look up. Every one of those is somebody's campfire, my father said.", "B: Mine said they were holes in the roof.", "A: Your father was a builder. {laugh}");
            // food, drink and beds
            k.Add(t, "home a:hungry", "A: What I'd give for a bowl of something hot.", "B: The pot's empty?", "A: The pot's so empty it echoes. {despair}");
            k.Add(t, "home b:hungry", "A: Was that your stomach, <b>?", "B: Could have been a bear.", "A: I'd have been less worried. {laugh}");
            k.Add(t, "home a:glutton", "A: Is there anything left from supper?", "B: You had three helpings.", "A: That's not what I asked. {shrug} {>laugh}");
            k.Add(t, "home a:lighteater", "A: Half a sausage and I'm full till tomorrow.", "B: Then who gets the other half?", "A: Whoever asks nicely. {point}", "B: I'm asking very nicely. {bow}");
            k.Add(t, "home a:heavydrinker", "A: I'm down to one horn a night.", "B: That's good, <a>.", "A: It's a very big horn. {toast} {>laugh}");
            k.Add(t, "home a:heavydrinker b:teetotal", "A: You really don't drink? Not even at a feast?", "B: Somebody has to remember what you all said.", "A: What did I say? {nonono}", "B: That's what it'll cost you. {laugh}");
            k.Add(t, "home a:nobed", "A: Slept on the floor again.", "B: Which floor?", "A: I've stopped asking. They're all the same floor. {despair}");
            k.Add(t, "home b:nobed", "A: They found you a bed yet, <b>?", "B: They found me a corner. It's a good corner. {shrug}");
            k.Add(t, "home", "A: Who ate the last of the honey?", "B: Honey? What honey?", "A: The honey in your beard, <b>. {point}", "B: ...That honey. {shrug}");
            k.Add(t, "home", "A: The stew was good today.", "B: Best not to ask what was in it.", "A: Now I have to ask.", "B: It had legs. Most of it. {laugh}");
            // work
            k.Add(t, "home samejob", "A: How do you keep at it all day?", "B: I don't think about the day. I think about the next one, then the next.", "A: The next what?", "B: See, now I've lost count. {laugh}");
            k.Add(t, "home samejob", "A: You hold that thing differently from me.", "B: I hold it the right way round. {laugh}", "A: Ah. That would explain the blisters.");
            k.Add(t, "home a:job:woodcutter", "A: I cut down a birch today that nearly cut me down.", "B: They do that. Which way did it fall?", "A: Towards me. Every one of them, always towards me. {shrug} {>laugh}");
            k.Add(t, "home a:job:woodcutter b:job:miner", "A: Wood floats, burns and builds. What does stone do?", "B: Stone's still there in the morning.", "A: ...Fair. {thumbsup}");
            k.Add(t, "home a:job:miner", "A: Hear that? That ringing?", "B: No.", "A: No. It's only me, then. Too long with the pick. {shrug}");
            k.Add(t, "home a:job:miner", "A: Struck a good seam today.", "B: Gold?", "A: I said good, not dreaming. {laugh}");
            k.Add(t, "home a:job:farmer", "A: They say I talk to the carrots.", "B: And what do the carrots say?", "A: Nothing. They're all ears. ...No, that's the barley. {>laugh}");
            k.Add(t, "home a:job:farmer", "A: Something's been at my turnips.", "B: A boar?", "A: A boar doesn't use a knife. {point}", "B: ...They were very good turnips. {shrug}");
            k.Add(t, "home b:job:cook", "A: What's for supper, <b>?", "B: What did they bring me?", "A: Neck tails, I think.", "B: Then you have your answer. {shrug}");
            k.Add(t, "home a:job:cook", "A: Taste this. Tell me honestly.", "B: It's... warm.", "A: Honestly, I said. {nonono}", "B: It's honestly warm. {thumbsup}");
            k.Add(t, "home a:job:blacksmith", "A: Whoever broke this axe wasn't chopping wood with it.", "B: What were they chopping?", "A: By the dent, I'd say a wall. {despair} {>laugh}");
            k.Add(t, "home b:job:blacksmith", "A: Could you look at my knife, <b>?", "B: I'm looking at it. It's a spoon.", "A: It's been a long year. {shrug} {>laugh}");
            k.Add(t, "home a:job:guard", "A: All quiet on my round.", "B: Good.", "A: Too quiet.", "B: You say that every night, <a>.", "A: And one night I'll be right. {point}");
            k.Add(t, "home b:job:guard", "A: Do you ever get scared up there, <b>?", "B: Only of falling asleep. {laugh}", "A: That's... not as comforting as you think.");
            k.Add(t, "home a:job:hunter", "A: Tracked a stag half the day.", "B: Did you get it?", "A: We came to an understanding. {shrug} {>laugh}");
            k.Add(t, "home a:job:fisher", "A: It was this big, <b>. {comehere}", "B: And where is it?", "A: That's the sad part of the story. {despair} {>laugh}");
            k.Add(t, "home b:job:fisher", "A: Anything biting, <b>?", "B: Midges. {shrug}", "A: Can you fry them?", "B: I've not been that hungry yet. {laugh}");
            k.Add(t, "home a:job:keeper", "A: The big sow knows her name now.", "B: What's her name?", "A: I'd rather not say. It was yours first. {>laugh}");
            k.Add(t, "home a:job:brewer", "A: Give it two more days in the barrel.", "B: And then it's ready?", "A: Then it's safe. Ready is another matter. {shrug}");
            k.Add(t, "home b:job:brewer", "A: How's the mead coming, <b>?", "B: It's thinking.", "A: Thinking about what?", "B: Whether you deserve it. {laugh}");
            k.Add(t, "home a:job:healer", "A: Let me see that hand.", "B: It's nothing.", "A: That's what the last one said. He's called Lefty now. {point} {>nonono}");
            k.Add(t, "home a:job:steward", "A: By my count we're short eleven planks.", "B: How do you know?", "A: Because I counted. Twice. {count}", "B: You need a pastime, <a>.");
            k.Add(t, "home a:job:gatherer", "A: Found a whole hillside of blueberries.", "B: Where are they?", "A: The hillside's still there. {shrug} {>laugh}");
            k.Add(t, "home a:job:stoker", "A: Kilns want feeding, fires want feeding. Nobody asks if I want feeding.", "B: Do you want feeding, <a>?", "A: ...Yes. Thank you. {thumbsup}");
            k.Add(t, "home a:job:trader", "A: Sold a man his own hat today.", "B: You did not.", "A: He was very pleased with it. {laugh}");
            k.Add(t, "home a:job:priest", "A: You weren't at the last gathering, <b>.", "B: The gods know where I was.", "A: They do. They told me. {point}", "B: I'll be at the next one. {bow}");
            k.Add(t, "home a:job:bard", "A: I'm working on a song about you, <b>.", "B: What rhymes with <b>?", "A: Nothing decent. That's the trouble. {laugh}");
            k.Add(t, "home a:job:tanner", "A: Do I smell of hides?", "B: Compared to what?", "A: That bad? {despair}", "B: You could stand downwind of the pigs. As a favour to the pigs. {laugh}");
            // who they are
            k.Add(t, "home a:lazy b:hardworking", "A: Sit down a moment, <b>. You're making me tired.", "B: Somebody has to do it.", "A: Yes. And look how well you're managing. {thumbsup}");
            k.Add(t, "home a:hardworking", "A: If we start now we'd be done by nightfall.", "B: Done with what?", "A: I'd find something. {thumbsup} {>shrug}");
            k.Add(t, "home a:strong", "A: Go on. Feel that arm. {flex}", "B: I'd rather not.", "A: Like oak, that is.", "B: Like the head, then. {laugh}");
            k.Add(t, "home a:strong b:strong", "A: I carried two logs up from the shore. {flex}", "B: Two? I carried three. {flex}", "A: ...One of mine was wet. {shrug} {>laugh}");
            k.Add(t, "home a:clumsy", "A: If anyone asks, that pot was already broken.", "B: Which pot?", "A: Good. Just like that. {thumbsup} {>laugh}");
            k.Add(t, "home a:nervous", "A: Did you hear something?", "B: No.", "A: Exactly. Where did all the birds go? {cower}", "B: To bed, <a>. They went to bed.");
            k.Add(t, "home a:confident", "A: I could take a troll on my own, you know.", "B: Take it where?", "A: ...Down, <b>. Take it down. {flex} {>laugh}");
            k.Add(t, "home a:greedy", "A: What do you do with your share?", "B: Keep it in a chest.", "A: Which chest? {comehere}", "B: Goodnight, <a>. {nonono}");
            k.Add(t, "home a:thrifty", "A: I've had this cloak eleven winters.", "B: It shows.", "A: Ten more in it, easily. {thumbsup}");
            k.Add(t, "home a:curious", "A: Why do you think greydwarfs hate fire?", "B: Because they're made of sticks, <a>.", "A: Yes, but who told them? {shrug}");
            k.Add(t, "home a:curious b:mentor", "A: How do you know all this, <b>?", "B: I got everything wrong once, in order.", "A: How long did that take? {laugh}", "B: I'm not finished. {thumbsup}");
            k.Add(t, "home a:mentor", "A: Slow hands, clean work. Remember that.", "B: You said quick hands yesterday.", "A: Yesterday you were slow. {point} {>laugh}");
            k.Add(t, "home a:intelligent", "A: I've worked out a better way to stack the wood.", "B: Does it still end with me lifting it?", "A: It does, yes. {shrug}");
            k.Add(t, "home a:grumpy", "A: Everyone's very cheerful today.", "B: Is that bad?", "A: It's loud. {nonono}");
            k.Add(t, "home a:grumpy b:cheerful", "A: What are you smiling at?", "B: You were nearly smiling yourself just now.", "A: That was wind. {nonono} {>laugh}");
            k.Add(t, "home a:cheerful", "A: You know what I like about this place?", "B: What?", "A: Most of it! {cheer} {>laugh}");
            k.Add(t, "home a:loner", "A: ...", "B: Nice evening, <a>.", "A: It was. {shrug}");
            k.Add(t, "home a:sociable b:loner", "A: You're quiet, <b>.", "B: I know.", "A: Want to talk about it?", "B: ...No. {>laugh}");
            k.Add(t, "home b:grieving", "A: You've not said much lately, <b>.", "B: Not much to say. I keep looking round for them.", "A: I know. Come and sit with us tonight. {comehere}");
            k.Add(t, "home a:unhappy", "A: I've thought about moving on, some days.", "B: And the other days?", "A: The other days it's raining. {shrug}");
            k.Add(t, "home a:happy b:happy", "A: It's not a bad life, this.", "B: Don't tell anyone. They'll all want to come. {laugh}");
            k.Add(t, "home b:hurt", "A: That looks sore, <b>.", "B: Only when I breathe.", "A: Then breathe less, and go and see somebody about it. {point}");
            // the place
            k.Add(t, "home camp", "A: It's not much, is it? A fire and a few walls.", "B: It was less yesterday.", "A: True. Give it time. {thumbsup}");
            k.Add(t, "home town", "A: I remember when this was one hut and a wet dog.", "B: What happened to the hut?", "A: The dog kept it. {laugh}");
            k.Add(t, "home town", "A: I met someone today I'd never seen before. Inside our own walls!", "B: What did you do?", "A: Said good morning. They've lived here a month. {shrug} {>laugh}");
            k.Add(t, "home bard evening", "A: Good tune, this one.", "B: You said that about the last one.", "A: I think it was the same one. {vibe} {>laugh}");
            // friends
            k.Add(t, "home friend", "A: If I ever go missing, <b>, you can have my axe.", "B: And your boots?", "A: You're not to look for me in just the boots, are you? {laugh}");
            k.Add(t, "home friend", "A: Remember when we got here?", "B: You were afraid of the chickens.", "A: One chicken. And I was right about it. {point} {>laugh}");
            k.Add(t, "home friend", "A: You've got something in your hair.", "B: Where?", "A: It's all right. It's a leaf. It suits you. {thumbsup}");
            k.Add(t, "home friend evening", "A: Save me a seat tonight.", "B: I always do.", "A: You always put your feet on it.", "B: That's how it's saved. {laugh}");
            k.Add(t, "home friend", "A: You'd tell me if I sang badly, wouldn't you?", "B: <a>, I've been telling you for weeks. {laugh}", "A: I thought you were joining in. {shrug}");
            // three
            k.Add(t, "home", "A: Which of us would last longest out in the swamp?", "B: Me.", "C: <b>. The leeches wouldn't dare. {point} {>laugh}");
            k.Add(t, "home", "A: We should build a tower.", "B: What for?", "C: To look down on the people who ask what for. {laugh}", "A: See? <c> understands. {thumbsup}");
            k.Add(t, "home", "A: Right, who moved my hammer?", "B: Not me.", "C: Not me.", "A: It's in my belt, isn't it. {despair} {>laugh}");
            k.Add(t, "home evening", "A: One more story, then bed.", "B: You said that two stories ago.", "C: Let them talk, <b>. My feet are warm.");
            k.Add(t, "home rain", "A: I say it stops by noon.", "B: I say nightfall.", "C: I say you two said the same thing yesterday. {shrug} {>laugh}");
        }

        // ---------- the saga's news ----------

        private static void NewsTalks(LineBook k)
        {
            const string t = "talk";
            k.Add(t, "news:boss", "A: They say <boss> is dead!", "B: Then the world's a little safer. Skål to that. {toast} {>cheer}");
            k.Add(t, "news:boss", "A: Did you hear? <boss> has fallen! {cheer}", "B: About time, too.", "A: That's all you have to say?", "B: I'm shouting on the inside. {thumbsup}");
            k.Add(t, "news:boss", "A: <boss>, slain. I'll believe it when I see the trophy.", "B: Whoever did it, I owe them a drink.", "C: They'll have to queue. {laugh}");
            k.Add(t, "news:fell", "A: I still can't believe what happened to <who>.", "B: We'll raise a cup for them tonight. {toast}");
            k.Add(t, "news:fell", "A: Poor <who>.", "B: Odin keep them.", "A: He'd better feed them, too. You know how <who> gets. {shrug}");
            k.Add(t, "news:fellto", "A: Did you see <who> go down? <what>, of all things.", "B: They'll be back. They always come back. Still hurts, though.");
            k.Add(t, "news:fellto", "A: I keep thinking about <who> and that <what>.", "B: So do I. I check behind the woodpile now.", "A: Good. So do I. {thumbsup}");
            k.Add(t, "news:fell:b", "A: Glad to see you on your feet again, <b>.", "B: Takes more than that to keep me down. {flex} {>laugh}");
            k.Add(t, "news:fell:b", "A: You gave us a fright back there, <b>.", "B: Don't remind me. Everything still aches.", "A: What was it like? Being gone?", "B: Quiet. You'd have hated it. {laugh}");
            k.Add(t, "news:raid", "A: That raid... I didn't sleep a wink after.", "B: We held. That's what matters. {thumbsup}");
            k.Add(t, "news:raid", "A: Did you see how many there were?", "B: I counted. Then I stopped counting.", "A: At what?", "B: At running. {laugh}");
            k.Add(t, "news:raid a:nervous", "A: I can still hear them at the walls. {cower}", "B: That's the wind, <a>.", "A: That's what it said last time.");
            k.Add(t, "news:raid b:job:guard", "A: You stood well when they came, <b>.", "B: My knees didn't.", "A: From behind it looked very brave. {bow}");
            k.Add(t, "news:newcomer", "A: Have you met <who>? Just moved in.", "B: Seems decent. Pulls their weight, I hope.");
            k.Add(t, "news:newcomer", "A: What do you make of <who>, the new one?", "B: Shared a meal with them. Good appetite.", "A: How good?", "B: Hide the cheese. {laugh}");
            k.Add(t, "news:newcomer:b", "A: Settling in, <b>?", "B: I think so. Which one's the well?", "A: You've been drinking from the trough, haven't you? {>shrug}", "B: The horses were very polite about it.");
            k.Add(t, "news:byname", "A: Folk are calling <who> \"<full>\" now.", "B: Earned it, too. {thumbsup}");
            k.Add(t, "news:byname", "A: Heard what they call <who> these days? <full>.", "B: What do they call me?", "A: ...It's getting late, isn't it? {shrug}");
            k.Add(t, "news:byname:b", "A: Should I call you <full> now?", "B: Only if you buy the mead. {toast}");
            k.Add(t, "news:byname:b", "A: Well, <full>! Fancy. {bow}", "B: I didn't ask for it. I don't mind it either. {shrug}");
            k.Add(t, "news:level", "A: <who> has really come along lately.", "B: Long days do that.", "A: I have long days too.", "B: You have long breaks, <a>. {laugh}");
            k.Add(t, "news:level", "A: Seen <who> at work lately? Quick as anything.", "B: Practice makes a Viking.");
            k.Add(t, "news:level:b", "A: I've seen you working, <b>. You're getting good.", "B: I've been getting good for years. Nice that someone noticed. {bow} {>laugh}");
            k.Add(t, "news:quest", "A: Someone finished one of the board's jobs.", "B: Good. Coins in the chest, cheer in the hall. {thumbsup}");
            k.Add(t, "news:friends", "A: <who> and <other> are thick as thieves now.", "B: What did they steal?", "A: It's a saying, <b>.", "B: That's what thieves would say. {laugh}");
            k.Add(t, "news:rivals", "A: <who> and <other> aren't speaking.", "B: What was it about?", "A: Nobody remembers. That's how you know it's serious. {shrug}");
            k.Add(t, "news:rivals", "A: <who> and <other> again. You could hear it from the gate.", "B: Whose side are you on?", "A: The far side. {laugh}");
        }

        // ---------- rivals ----------

        private static void RivalTalks(LineBook k)
        {
            const string t = "talk";
            k.Add(t, "rival", "A: Oh. It's you.", "B: It was me yesterday, too. {shrug}", "A: I'd hoped for better.");
            k.Add(t, "rival", "A: Do you have to breathe like that?", "B: Like what?", "A: In and out. {nonono}");
            k.Add(t, "rival", "A: You're standing in my light, <b>.", "B: It's the sun. It's everyone's.", "A: It was mine first. {nonono}");
            k.Add(t, "rival samejob", "A: Is that how you do it?", "B: That's how it's done.", "A: Brave of you to leave it where people can see. {laugh} {>nonono}");
            k.Add(t, "rival", "A: I heard what you said about me.", "B: Which time? {shrug}");
            k.Add(t, "rival", "A: Say that again, <b>. {challenge}", "B: I said good evening.", "A: It was how you said it.");
            k.Add(t, "rival a:confident", "A: You and me, <b>. Round the back. {challenge}", "B: Round the back is the pigs.", "A: Then you'll feel at home. {>nonono}");
            k.Add(t, "rival", "A: That's my stool.", "B: Does it have your name on it?", "A: It does. Underneath.", "B: ...So it does. {shrug}");
            k.Add(t, "rival", "A: I'm only talking to you because it's cold.", "B: And I'm only listening because I'm tired.", "A: Good. As long as that's clear. {shrug}");
            k.Add(t, "rival", "A: Not a word, <b>.", "B: I didn't say anything.", "C: You were thinking it, though. We all heard. {laugh}");
        }

        // ---------- out with you ----------

        private static void RoadTalks(LineBook k)
        {
            const string t = "talk";
            k.Add(t, "road", "A: How far do you think we've come?", "B: Far enough that my boots know about it. {shrug}");
            k.Add(t, "road", "A: Do you know where we're going?", "B: I thought you knew.", "A: I'm following you. {laugh}", "B: I'm following <p>. Let's not mention it.");
            k.Add(t, "road", "A: If this goes badly, tell them I was brave.", "B: Were you?", "A: That's why you have to tell them. {thumbsup} {>laugh}");
            k.Add(t, "road night", "A: You take the first watch.", "B: I took the first watch last night.", "A: And we lived. Why change it? {shrug}");
            k.Add(t, "road night a:nervous", "A: Something moved. Over there. {point}", "B: That's a bush.", "A: It wasn't there before. {cower}", "B: Neither were we.");
            k.Add(t, "road rain", "A: I could be sat by a fire.", "B: You could be. Would you be happier?", "A: Yes, <b>. Obviously. {despair} {>laugh}");
            k.Add(t, "road biome:blackforest", "A: It's the trees I don't like. They lean in.", "B: They're only trees.", "A: Then why are you whispering? {shrug}");
            k.Add(t, "road biome:swamp", "A: What's that smell?", "B: The swamp.", "A: And that other smell?", "B: ...Also the swamp. Keep walking. {nonono}");
            k.Add(t, "road biome:swamp", "A: Something's got my foot.", "B: Leech?", "A: I'm hoping leech. {cower}");
            k.Add(t, "road biome:mountain", "A: I can't feel my ears.", "B: They're still on. I checked.", "A: Both? {thumbsup} {>laugh}");
            k.Add(t, "road biome:plains", "A: Lovely and open here.", "B: That's what the deathsquitoes like about it. {nonono}", "A: ...I heard buzzing. Tell me that was you.");
            k.Add(t, "road biome:mistlands", "A: Can you see anything?", "B: I can see you.", "A: That's not me. I'm over here. {wave}");
            k.Add(t, "road biome:ashlands", "A: Warm.", "B: Warm? My shield's smoking.", "A: I was being positive. {thumbsup}");
            k.Add(t, "road biome:meadows clear", "A: It's a fine country when nothing's chasing you.", "B: Give it a moment. {laugh}");
            k.Add(t, "road friend", "A: Glad it's you out here with me, <b>.", "B: Because I'm good company?", "A: Because you're slower than me. {laugh} {>nonono}");
            k.Add(t, "road a:hurt", "A: It's only a scratch.", "B: I can see through it, <a>.", "A: Then don't look. {nonono}");
            k.Add(t, "road", "A: When we get back I'm sleeping for two days.", "B: You said that last time.", "C: And did it. We had to check on you. {laugh}");
            k.Add(t, "road", "A: What's the first thing you'll do back home?", "B: Eat.", "C: Eat.", "A: I was going to say wash. ...Eat, then wash. {shrug} {>laugh}");
        }

        // ---------- tales at the fire: A tells, B or C may put a word in, the rest react ----------

        private static void Tales(LineBook k)
        {
            const string t = "tale";
            k.Add(t, "", "A: Did I ever tell you about the troll that stole my boots?", "A: I woke, and there it was, holding them up to the moon. Like jewels.", "A: Walked off with them, it did. Left me the socks. {shrug} {>laugh}");
            k.Add(t, "", "A: My grandmother wrestled a boar once.", "B: Who won?", "A: The boar lost. So did the fence. {laugh} {>laugh}", "A: She made us eat both.");
            k.Add(t, "", "A: They say the trees in the Black Forest whisper.", "A: I sat up all one night to hear what they had to say.", "A: Greydwarfs. Gossiping. {shrug} {>laugh}", "B: About whom?", "A: You, mostly. {point}");
            k.Add(t, "", "A: Once I sailed so far west the sea turned to mist.", "A: And the mist had teeth. {cower}", "B: How did you get away?", "A: I went east. Very quickly. {>laugh}");
            k.Add(t, "", "A: There's a stone in the mountains that hums when wolves are near.", "A: I put my ear to it once. It was humming.", "B: And?", "A: And then so was I, all the way down. {laugh} {>laugh}");
            k.Add(t, "", "A: A dwarf once traded me a copper nail for my best axe.", "B: One nail?", "A: Best nail I ever owned. I built a whole house round it. {thumbsup} {>laugh}");
            k.Add(t, "", "A: In the swamp, keep your torch high and your feet dry. Everyone told me so.", "A: I did neither.", "A: Hence the cough. And the frog. {shrug} {>laugh}");
            k.Add(t, "", "A: The ravens told me something, once. Clear as I'm talking to you.", "B: What did they say?", "A: I've forgotten. {shrug}", "A: It seemed important at the time. {>laugh}");
            k.Add(t, "", "A: Never wake a sleeping troll. Unless you're very fast.", "A: I am not very fast. {nonono}", "A: But I had a friend with me who was slower. {>laugh}");
            k.Add(t, "", "A: When I was young, the winters were so cold the fires froze.", "B: Fires can't freeze.", "A: We broke off bits of flame and carried them in our pockets.", "A: True story. Ask anyone who's dead. {>laugh}");
            k.Add(t, "", "A: The trick to a good mead is patience. And honey.", "A: My uncle had no patience, so he used twice the honey.", "A: We buried him with the barrel. He wouldn't let go of it. {toast} {>toast}");
            k.Add(t, "", "A: I met a fisherman who swore he'd caught a serpent.", "A: Showed me a scale as big as a shield.", "B: Did you believe him?", "A: Not till I noticed it was his boat. {>laugh}");
            k.Add(t, "", "A: Two brothers argued over which of them was braver.", "A: So they went to spend a night in a burial chamber. One night. One candle.", "A: In the morning only the candle came out. {point} {>cower}", "B: ...That's not a funny one, <a>.");
            k.Add(t, "", "A: There was a king who wanted a longship that could sail on land.", "A: His shipwright put wheels on it. The king called him a fool.", "A: So the shipwright left. In the ship. Down the road. {wave} {>laugh}");
            k.Add(t, "", "A: You know why Odin has only the one eye?", "B: He gave it for wisdom.", "A: He gave it for a drink from the well. Wisdom was what they called it afterwards. {toast} {>laugh}");
            k.Add(t, "", "A: My father fought a draugr for a night and a day.", "A: At dawn they were both so tired they sat down. Got to talking.", "A: Turned out to be his uncle. {shrug} {>laugh}");
            k.Add(t, "", "A: I knew a woman who could call the wind.", "A: Three knots in a rope. Undo the first for a breeze, the second for a gale.", "B: And the third?", "A: That's why there's a bay there now. {point} {>cheer}");
            k.Add(t, "", "A: There's an island out there that isn't.", "B: Isn't what?", "A: An island. We'd lit the cooking fire before it woke up. {roar} {>laugh}");
            k.Add(t, "snow", "A: This is nothing. I remember a winter the wolves came in to ask for blankets.", "B: Did you give them any?", "A: We gave them <b>'s. {point} {>laugh}");
            k.Add(t, "storm", "A: Hear that? On a night like this my grandfather saw the Wild Hunt.", "A: Hounds in the clouds. Riders, and a horn you feel in your teeth.", "A: One of them waved. So he waved back. He was always polite. {wave} {>cheer}");
        }
    }
}
