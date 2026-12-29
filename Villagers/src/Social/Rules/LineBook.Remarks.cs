// Pure data: no UnityEngine, no game types (the rules tests compile this file on its own).
namespace Villagers
{
    /// <summary>Greetings, remarks made alone, and reactions to what happens.</summary>
    internal sealed partial class LineBook
    {
        // ---------- hello and goodbye, to a player ----------

        private static void Greetings(LineBook k)
        {
            const string g = "greet";
            k.Each(g, "", "Hail, <p>!", "Good to see you, <p>.", "<p>! Well met.", "Ah, <p>. Fair winds?", "Look who it is: <p>!", "There you are, <p>.");
            k.Each(g, "owner home", "Welcome home, <p>!", "Back safe, <p>? Good.", "<p>! The fire's warm, if you want it.", "All's well here, <p>.");
            k.Each(g, "longaway owner home", "<p>! We'd started to wonder.", "You were gone a while, <p>. Nothing burned down. Much.", "Home at last, <p>! Sit, eat, tell us everything.");
            k.Each(g, "longaway", "Been a while, <p>!", "I'd nearly forgotten your face, <p>.");
            k.Each(g, "morning", "Morning, <p>.", "Up already, <p>? Good.", "Good morning, <p>. Did you sleep?");
            k.Each(g, "evening", "Evening, <p>.", "Long day, <p>?", "Come and sit, <p>. The work will keep.");
            k.Each(g, "night", "Late to be about, <p>.", "Who's... oh, it's you, <p>.");
            k.Each(g, "rain", "Come in out of the wet, <p>.", "You're dripping, <p>.");
            k.Each(g, "storm", "What a night to be out in, <p>!");
            k.Each(g, "snow", "Shut the cold out behind you, <p>.", "There's ice in your hair, <p>.");
            k.Each(g, "p:hurt", "Gods, <p>, you're bleeding!", "You look half dead, <p>. Sit down.", "What did that to you, <p>?");
            k.Each(g, "a:grumpy", "Hm. <p>.", "Oh, good. Visitors.", "What is it now, <p>?");
            k.Each(g, "a:cheerful", "<p>! The day just got better!", "There's my favourite Viking! Don't tell the others.");
            k.Each(g, "a:nervous", "Oh! <p>. You move quietly.", "It's only you, <p>. Good. Good.");
            k.Each(g, "a:loner", "<p>.", "Mm. <p>.");
            k.Each(g, "a:sociable", "<p>! Stop a while, talk to me!", "<p>! What news from outside?");
            k.Each(g, "a:hungry", "<p>! You wouldn't have anything to eat, would you?");
            k.Each(g, "a:job:guard", "All quiet, <p>.", "Nothing got past me, <p>.");
            k.Each(g, "a:job:cook", "<p>! Hungry? You look hungry.");
            k.Each(g, "a:job:blacksmith", "<p>. Anything need mending?");
            k.Each(g, "a:job:brewer", "<p>! You're just in time to taste something.");
            k.Each(g, "a:job:healer", "Any aches, <p>? Any new holes?");
            k.Each(g, "a:job:trader", "<p>! Coins burning your pocket?");
            k.Each(g, "a:job:farmer", "Mind the seedlings, <p>.");
            k.Each(g, "a:job:priest", "The gods see you, <p>.");
            // someone not hired, out in the world
            k.Each(g, "wild", "Hail, traveller.", "Another living soul! Well met.", "Easy, friend. I mean no harm.", "You look like you know where you're going.", "Looking for a good pair of hands?");
            k.Each(g, "wild night", "Come to the light where I can see you.", "Not safe out here at night. For either of us.");
            k.Each(g, "wild rain", "Fine weather for ducks, stranger.");

            // someone who lives in another mod's village
            k.Each(g, "resident", "Good to see a friendly face.", "Welcome, traveller.", "Sit by the fire a while, if you like.", "We don't get many visitors.", "Mind the mud, stranger.");
            k.Each(g, "resident night", "Late to be on the road. Stay by the fire.", "You gave me a start, stranger.");
            k.Each(g, "resident rain", "Come in out of the wet, traveller.");

            // the tax collector, by the stone
            k.Each(g, "collector", "Good day. You know why I'm here.", "Take your time. You have all spring.", "A tidy place. Tidy places pay on time, I find.", "I only count the coins. I don't keep them.");
            k.Each(g, "collector night", "I'll be here in the morning too.");
            k.Each(g, "collector rain", "They could have sent me in summer.");

            const string b = "bye";
            k.Each(b, "", "Safe roads, <p>.", "Until next time, <p>.", "Off again, <p>?", "Mind yourself out there, <p>.");
            k.Each(b, "owner", "We'll keep the fire going, <p>.", "Bring something back for the pot, <p>!");
            k.Each(b, "night", "Take a torch, <p>.");
            k.Each(b, "rain", "Hood up, <p>.");
            k.Each(b, "a:nervous", "You're coming back, aren't you, <p>?");
            k.Each(b, "a:grumpy", "Peace at last.");
            k.Each(b, "a:greedy", "If you find gold, <p>, remember who waved.");

            const string pass = "passing";
            k.Add(pass, "", "A: <b>.", "B: <a>.");
            k.Add(pass, "morning", "A: Morning, <b>.", "B: Morning.");
            k.Add(pass, "evening", "A: See you at the fire, <b>?", "B: Save me a spot.");
            k.Add(pass, "friend", "A: There's my friend! {wave}", "B: Careful, I'm carrying things! {wave}");
            k.Add(pass, "friend", "A: Later, <b>?", "B: Later.");
            k.Add(pass, "rival", "A: Watch where you're going.", "B: I was. That's why I missed you.");
            k.Add(pass, "rain", "A: Wet enough for you?", "B: Ask me when I've stopped swimming.");
            k.Add(pass, "", "A: Busy?", "B: Always. You?", "A: I look it, don't I?");
            k.Add(pass, "b:lazy", "A: Working hard, <b>?", "B: Hardly, <a>. Hardly.");
        }

        // ---------- alone, to nobody in particular ----------

        private static void Remarks(LineBook k)
        {
            const string i = "idle";
            k.Each(i, "", "Now, what was I doing?", "Hm-hm-hmm...", "I had something in my hand a moment ago.", "Quiet. I like quiet.", "There's always something.");
            k.Each(i, "morning", "Another day, then.", "Smell that air.", "My back's older than I am.");
            k.Each(i, "evening", "The light goes quickly these days.", "I could do with sitting down.");
            k.Each(i, "clear day", "Warm sun. That'll do.", "Not a cloud.");
            k.Each(i, "rain", "Drip, drip, drip.", "Wet again.", "Even the mud's muddy.");
            k.Each(i, "storm a:nervous", "It's only noise. It's only noise.");
            k.Each(i, "snow", "I can see my breath. Hello, breath.", "Cold gets in everywhere.");
            k.Each(i, "a:hungry", "I could eat a boar. Tusks and all.", "Is anybody cooking?", "My belly thinks my throat's been cut.");
            k.Each(i, "a:nobed", "A bed. That's all I ask. Four legs and some straw.", "I'll sleep standing up again, I suppose.");
            k.Each(i, "a:unhappy", "Nobody asks how I am.", "I've had better weeks.", "Is this it, then?");
            k.Each(i, "a:happy", "It's good here.", "I should sing more.", "No complaints. Imagine that.");
            k.Each(i, "a:grieving", "I keep expecting them to walk in.", "It's too quiet without them.");
            k.Each(i, "a:hurt", "Ow. ...Ow.", "I'll walk it off.");
            k.Each(i, "a:lazy", "Any moment now I'll get up and do something.", "Resting is also work.");
            k.Each(i, "a:hardworking", "Come on, come on. Give me something to do.", "Idle hands. I hate idle hands.");
            k.Each(i, "a:impatient", "Well? Is something happening or isn't it?", "I've been standing here a year.");
            k.Each(i, "a:patient", "It'll come. Things do.");
            k.Each(i, "a:curious", "Why's it called a longhouse? Longer than what?", "I wonder what's under that rock.");
            k.Each(i, "a:grumpy", "In my day we didn't have a day.", "Hmph.", "Who left that there?");
            k.Each(i, "a:cheerful", "Tra-la-la... no, that's not how it goes.", "What a place!");
            k.Each(i, "a:nervous", "What was that?", "I checked the gate. I'll check it again.");
            k.Each(i, "a:strong", "I could lift that. I won't. But I could.");
            k.Each(i, "a:clumsy", "Nobody saw that. Good.");
            k.Each(i, "a:thrifty", "That nail's still good. Pocket.");
            k.Each(i, "a:greedy", "Eleven, twelve... I had thirteen.");
            k.Each(i, "a:heavydrinker", "Is it evening yet? It feels like evening.");
            k.Each(i, "a:glutton", "Second breakfast shouldn't have to be a secret.");
            k.Each(i, "a:loner", "Finally, some peace.");
            k.Each(i, "a:sociable", "Where's everyone got to?");
            k.Each(i, "a:nightowl morning", "Mornings are for other people.");
            k.Each(i, "tavern", "Warm in here. That's half of happiness.", "Whose cup is this? Mine now.");
            k.Each(i, "tavern bard", "I know this one! ...No, I don't.");
            k.Each(i, "camp", "It'll be a proper place one day.");
            k.Each(i, "town", "So many doors. I used to know every door.");

            const string w = "work";
            k.Each(w, "", "Nearly there.", "One more, then one more after that.", "Steady does it.");
            k.Each(w, "a:hardworking", "This is the good part of the day.", "No stopping now!");
            k.Each(w, "a:lazy", "Is that enough? It looks like enough.");
            k.Each(w, "a:grumpy", "If you want something done...");
            k.Each(w, "rain", "Work's the only way to stay warm in this.");
            k.Each(w, "a:job:woodcutter", "Timber! ...Probably.", "Mind your heads!", "Sorry, old tree.");
            k.Each(w, "a:job:miner", "Come on, rock. Give.", "There's something in here, I can smell it.", "Dust in my teeth again.");
            k.Each(w, "a:job:farmer", "Grow, you little beauties.", "Straight rows. My mother would weep.", "Good soil, this.");
            k.Each(w, "a:job:gatherer", "Ooh. That's a ripe one.", "One for the basket, one for me.");
            k.Each(w, "a:job:hunter", "Shh.", "Tracks. Fresh ones.");
            k.Each(w, "a:job:fisher", "Come on, take it...", "I saw you, you slippery thing.");
            k.Each(w, "a:job:cook", "More salt. Always more salt.", "Don't burn, don't burn, don't burn.");
            k.Each(w, "a:job:blacksmith", "Hot metal! Stand back!", "Listen to that ring.");
            k.Each(w, "a:job:keeper", "Who's a good pig? You are.", "Stop that. Both of you.");
            k.Each(w, "a:job:brewer", "Bubble away, my darlings.");
            k.Each(w, "a:job:tanner", "You get used to the smell. So they tell me.");
            k.Each(w, "a:job:stoker", "Eat up, fire.");
            k.Each(w, "a:job:steward", "A place for everything. Is that so hard?");
            k.Each(w, "a:job:guard", "Nothing. Good.", "I see you, bush.", "Round again.");
            k.Each(w, "a:job:guard night", "Who goes there? ...An owl. Carry on, owl.");
            k.Each(w, "a:job:trader", "Fine goods! Honest prices! Mostly!");
            k.Each(w, "a:job:priest", "The fire must not go out.");

            const string r = "road";
            k.Each(r, "", "Right behind you, <p>.", "Lead on.", "I've got your back.", "Is it much further?");
            k.Each(r, "a:curious", "What's over that hill?", "I've never been this way before!");
            k.Each(r, "a:lazy", "We could rest. Nobody's against resting, are they?");
            k.Each(r, "a:nervous", "Can we keep to the open?", "I don't like how quiet it is.");
            k.Each(r, "a:confident", "Let them come.", "I hope something tries.");
            k.Each(r, "a:cheerful", "Nothing like a good walk!");
            k.Each(r, "a:grumpy", "We passed that tree already.");
            k.Each(r, "a:hungry", "Did anyone pack food?");
            k.Each(r, "a:hurt", "Don't wait for me. Actually, do wait for me.");
            k.Each(r, "rain", "My socks are full of rain.");
            k.Each(r, "night", "Keep the torch close, <p>.");
            k.Each(r, "biome:blackforest", "Eyes open. The roots move in here.");
            k.Each(r, "biome:swamp", "Watch your step. The ground lies.");
            k.Each(r, "biome:mountain", "Listen for wolves.");
            k.Each(r, "biome:plains", "If you hear buzzing, duck.");
            k.Each(r, "biome:mistlands", "Stay where I can see you, <p>.");
            k.Each(r, "biome:ashlands", "Even the air's angry here.");
            k.Each(r, "biome:ocean", "I don't trust water I can't see the bottom of.");
        }

        // ---------- reactions ----------

        private static void Reactions(LineBook k)
        {
            // the sky changes
            k.Each("weather", "rain", "Here comes the rain.", "Was that a drop?", "There goes the dry spell.");
            k.Each("weather", "rain a:job:farmer", "Rain! Drink up, little ones.");
            k.Each("weather", "rain a:grumpy", "Of course. Rain. Of course.");
            k.Each("weather", "storm", "Storm coming in!", "Thor's awake.");
            k.Each("weather", "storm a:nervous", "I don't like this. I don't like this at all.");
            k.Each("weather", "snow", "Snow!", "Snow. Fetch the furs.");
            k.Each("weather", "clear", "It's clearing up.", "There's the sun. I'd given up on it.");
            k.Each("wake", "", "*yawns* Morning.", "Up, up, up.", "I dreamed I was still asleep.", "Right. Where are my boots?");
            k.Each("wake", "a:nightowl", "No. Too early. No.");
            k.Each("wake", "a:earlyriser", "Best part of the day, this!");
            k.Each("wake", "a:heavysleeper", "Did I miss anything?", "Best sleep of my life. Again.");
            k.Each("wake", "a:nobed", "My neck. Oh, my neck.");
            k.Each("dayend", "", "That's enough for one day.", "Tools down!", "Done. Who's lighting the fire?");
            k.Each("dayend", "a:heavydrinker", "And now, the mead.");
            k.Each("dayend", "a:hardworking", "Already? I was just getting going.");
            k.Each("dayend", "a:lazy", "At last! I thought it'd never end.");
            k.Each("dusk", "", "It's getting dark, <p>.", "Night's coming on. Torches?", "We should think about a fire.");
            k.Each("dusk", "a:nervous", "Can we go home now? It's getting dark.");
            // new country
            k.Each("biome", "biome:meadows", "Ah, the meadows. I can breathe again.", "Grass. Flowers. Nothing with too many teeth.");
            k.Each("biome", "biome:blackforest", "The Black Forest. Stay close.", "Smells of pine and trouble.");
            k.Each("biome", "biome:swamp", "Ugh. The swamp.", "I've just stopped having dry feet.");
            k.Each("biome", "biome:mountain", "Up we go. Mind the ice.", "Thin air. Thick wolves.");
            k.Each("biome", "biome:plains", "The plains. Pretty. Don't trust it.", "Tall grass. I hate tall grass.");
            k.Each("biome", "biome:mistlands", "I can't see my own hands.", "The mist. Speak up so I can find you.");
            k.Each("biome", "biome:ashlands", "Is the sky meant to be that colour?", "Something burned here. Something's still burning.");
            k.Each("biome", "biome:deepnorth", "So this is where cold comes from.");
            k.Each("biome", "biome:ocean", "Nothing but water. Wonderful.", "I'll hold on to this bit of the boat.");
            // fights
            k.Each("boss", "", "Odin's beard... look at the size of it!", "That's no troll!", "Stay together! Stay together!", "If we live, I want a song about this!");
            k.Each("boss", "a:confident", "Finally. A proper fight!");
            k.Each("boss", "a:nervous", "We're going to die. We're all going to die.");
            k.Each("ownerhurt", "", "<p>, fall back! You're hurt!", "Get behind me, <p>!", "<p>! Drink something, quick!");
            k.Each("ownerhurt", "a:protective", "Nobody touches <p>!");
            k.Each("allydown", "", "<who>'s down!", "They got <who>! Help them up!", "Hold on, <who>! We're coming!");
            k.Each("allydown", "friend", "No! <who>!", "<who>! Get up! Please get up!");
            k.Each("raised", "", "Thank you, <who>. I owe you one.", "I'm up. I'm up. ...Thank you, <who>.", "Still here. Thanks to <who>.");
            k.Each("raised", "a:confident", "I had it where I wanted it.");
            k.Each("raised", "a:grumpy", "I was resting. ...Thanks, <who>.");
            k.Each("kill", "", "Got it!", "Stay down!", "That's one!", "And don't come back!");
            k.Each("kill", "a:confident", "Too easy.", "Next!");
            k.Each("kill", "a:nervous", "Is it dead? Is it really dead?");
            k.Each("kill", "a:cheerful", "Ha! Did you see that?");
            k.Each("kill", "a:grumpy", "Got blood on my good shirt.");
            k.Each("bigkill", "", "Down goes the <what>!", "Did you see that? I killed a <what>!", "That was a <what>. WAS.");
            k.Each("bosskill", "", "We did it! WE DID IT!", "<what> is dead!", "They'll sing about this one!", "Skål! To all of us!");
            k.Each("afterfight", "", "Is that all of them?", "Everyone still got all their fingers?", "That was close.", "Phew.");
            k.Each("afterfight", "a:confident", "Was that it?", "I'd barely started.");
            k.Each("afterfight", "a:nervous", "Can we not do that again?", "My hands won't stop shaking.");
            k.Each("afterfight", "a:hurt", "I'm fine. I'm... give me a moment.", "Anyone got a bandage?");
            k.Each("afterfight", "a:grumpy", "And who's going to clean this up?");
            k.Each("afterfight", "road", "Good fight, <p>.", "You all right, <p>?");
            // good news
            k.Each("levelup", "", "I'm getting the hang of this!", "Ha! Did you see that? I'm getting better!", "I feel stronger.");
            k.Each("levelup", "a:confident", "About time someone noticed how good I am.");
            k.Each("levelup", "a:nervous", "I did it? I did it!");
            k.Each("grats", "", "Well done, <who>!", "Good on you, <who>!");
            k.Each("grats", "friend", "That's my friend! That's my friend, that is!", "I knew you had it in you, <who>!");
            k.Each("grats", "rival", "Hm. Even you, <who>. There's hope for us all.");
            k.Each("made", "", "There. That's a good <item>.", "One <item>, done.", "I'm rather proud of that <item>.");
            k.Each("made", "a:job:cook", "<item>! Come and get it!");
            k.Each("ate", "", "Mm. <item>.", "That hit the spot.", "I needed that.");
            k.Each("ate", "a:glutton", "Is there more <item>?");
            k.Each("ate", "a:grumpy", "I've had better <item>.");
            k.Each("fixed", "", "Good as new.", "That'll hold.", "Who keeps breaking these?");
            k.Each("stored", "", "Everything in its place.", "That's lighter.", "Somebody should label these chests.");
            k.Each("sold", "", "Pleasure doing business!", "Coins! Lovely coins.");
            // orders
            k.Each("order", "order:follow", "Right behind you, <p>.", "Lead the way!", "Coming!", "Let me get my things. ...Got them.");
            k.Each("order", "order:follow a:cheerful", "An outing! Let's go!");
            k.Each("order", "order:follow a:lazy", "Must we? ...All right, all right.");
            k.Each("order", "order:follow a:nervous", "It's not dangerous, is it, <p>?");
            k.Each("order", "order:wait", "I'll be here.", "Not moving an inch.", "Don't be long, <p>.");
            k.Each("order", "order:wait a:impatient", "How long, exactly?");
            k.Each("order", "order:wait a:lazy", "Now that I can do.");
            k.Each("order", "order:work", "Back to it, then.", "Good. There's plenty to do.", "I'll get started.");
            k.Each("order", "order:work a:hardworking", "At last!");
            k.Each("hired", "", "You won't regret this, <p>.", "Where to, <p>?", "My axe is yours, <p>.", "Finally. I was getting bored of that rock.");
            // your emotes
            k.Each("emote", "did:wave", "Hello, <p>!", "Hail!");
            k.Each("emote", "did:bow", "Oh! No need for that, <p>.", "<p>.");
            k.Each("emote", "did:kneel", "Get up, <p>, people are looking.");
            k.Each("emote", "did:dance", "Ha! Look at <p> go!", "Now that's dancing!");
            k.Each("emote", "did:dance a:grumpy", "Stop that.");
            k.Each("emote", "did:headbang", "Is that a dance or an illness?");
            k.Each("emote", "did:laugh", "What? What's funny?", "Ha! ...What are we laughing at?");
            k.Each("emote", "did:toast", "Skål, <p>!", "To your health, <p>!");
            k.Each("emote", "did:toast a:teetotal", "I'll raise a cup of water to that.");
            k.Each("emote", "did:cheer", "Yes! ...What are we cheering?", "Hurrah!");
            k.Each("emote", "did:challenge", "Any time, <p>.", "You? Ha!");
            k.Each("emote", "did:challenge a:nervous", "I don't want any trouble!");
            k.Each("emote", "did:flex", "Very impressive, <p>.", "I've seen bigger. On a chicken.");
            k.Each("emote", "did:roar", "Gods! Warn me next time.", "I think they heard that in Asgard.");
            k.Each("emote", "did:blowkiss", "<p>, please. I'm working.", "I'll treasure it, <p>.");
            k.Each("emote", "did:loveyou", "We like you too, <p>.");
            k.Each("emote", "did:cry", "There, there, <p>.", "Who did this to you?");
            k.Each("emote", "did:despair", "It can't be that bad, <p>.", "Cheer up. It might never happen.");
            k.Each("emote", "did:cower", "What? What is it? Where?");
            k.Each("emote", "did:thumbsup", "Glad you approve, <p>.");
            k.Each("emote", "did:nonono", "What did I do?");
            k.Each("emote", "did:point", "Where? I don't see it.", "What am I looking at, <p>?");
            k.Each("emote", "did:comehere", "Me?", "What is it, <p>?");
            k.Each("emote", "did:sit", "Good idea, <p>.");
            k.Each("emote", "did:shrug", "I don't know either, <p>.");
            k.Each("emote", "did:vibe", "You can hear it too?");
            k.Each("emote", "did:relax", "You've earned it, <p>.");
            k.Each("emote", "did:rest", "Long day, <p>?");
            // the evening
            k.Each("toast", "", "Skål!", "To full chests and dry boots!", "To Odin, who sees all!", "To the hands that built this place!",
                "May your axe stay sharp and your mead stay cold!", "Another round, before the night gets cold!", "To good neighbours!", "To absent friends!",
                "To the cook! Long may we live after eating!", "To tomorrow! May it be no worse!");
            k.Each("skal", "", "Skål!", "Skål!", "Hear, hear!", "Skål to that!");
            k.Each("spar", "", "Too slow!", "Keep your guard up!", "Ha! Got you!", "Again!", "Is that all you've got?");
            k.Each("spar", "a:nervous", "Not the face!");
            k.Each("spar", "a:clumsy", "That was on purpose.");
            k.Each("spar", "a:mentor", "Better. Feet wider.");
            k.Each("sparhit", "", "Lucky.", "I felt that one.", "Good hit!", "Ow! All right, all right.");
            k.Each("music", "", "Play the one about the troll!", "Louder!", "I love this one!", "My feet are moving on their own!");
            k.Each("music", "a:grumpy", "It's not terrible.");
        }
    }
}
