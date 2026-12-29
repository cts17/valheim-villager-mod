// Pure data: no UnityEngine, no game types (the rules tests compile this file on its own).
namespace Villagers
{
    /// <summary>Talks of sweethearts, couples and parents, and about them. None is picked with families off: nobody has the facts they ask for.</summary>
    internal sealed partial class LineBook
    {
        private static void Family(LineBook k)
        {
            const string t = "talk";
            // the two themselves
            k.Add(t, "home couple a:sweetheart", "A: You came by the long way again.", "B: There's a nicer view on the long way.", "A: There's a wall on the long way. {laugh}", "B: And you, on the other side of it. {blowkiss}");
            k.Add(t, "home couple a:sweetheart evening", "A: Sit by me tonight?", "B: I sat by you last night.", "A: And did you die of it? {shrug}", "B: Not yet. Move over. {laugh}");
            k.Add(t, "home couple a:sweetheart", "A: I carved you a spoon.", "B: It's a fork, <a>.", "A: It was a hard piece of wood. {>laugh}");
            k.Add(t, "home couple a:married !a:quarrel", "A: Did you bar the door?", "B: I barred the door.", "A: You always say that.", "B: And it's always barred. {thumbsup}");
            k.Add(t, "home couple a:married !a:quarrel", "A: You talk in your sleep, you know.", "B: What do I say?", "A: Mostly about turnips. {shrug} {>laugh}");
            k.Add(t, "home couple a:married !a:quarrel evening", "A: Long day?", "B: Shorter now. {blowkiss}", "A: You old charmer. {laugh}");
            k.Add(t, "home couple a:married a:quarrel", "A: I'm not cross.", "B: You've swept that spot four times.", "A: It was a very dirty spot. {nonono}");
            k.Add(t, "home couple a:married a:quarrel", "A: Are you going to say it?", "B: Say what?", "A: You know what.", "B: ...Sorry about the soup. {bow}");
            k.Add(t, "home couple a:parent a:baby", "A: Did the little one sleep?", "B: The little one did.", "A: And you?", "B: I've heard of sleep. {despair} {>laugh}");
            k.Add(t, "home couple a:parent !a:baby", "A: Where are the children?", "B: It's gone quiet.", "A: How quiet?", "B: Too quiet. You go left. {point}");
            // with others
            k.Add(t, "home a:sweetheart !couple", "A: Do I smell of fish?", "B: A little. Why?", "A: No reason. {shrug}", "B: Is no reason out walking tonight as well? {laugh}");
            k.Add(t, "home b:sweetheart !couple", "A: You're humming, <b>.", "B: I'm not.", "A: You've been humming since yesterday. {laugh}");
            k.Add(t, "home a:married !couple !a:quarrel", "A: The secret to a good marriage?", "B: Go on.", "A: Two blankets. {point} {>laugh}");
            k.Add(t, "home a:married a:quarrel !couple", "A: I may be sleeping in the barn tonight.", "B: What did you do?", "A: I said what I thought of the curtains. {despair}");
            k.Add(t, "home b:parent !couple", "A: That child of yours asked me why the sky is blue.", "B: What did you say?", "A: I said to ask you. {shrug} {>despair}");
            k.Add(t, "home a:parent !couple", "A: They grow so fast.", "B: They eat so fast.", "A: That too. {laugh}");
            // what the settlement talks about
            k.Add(t, "news:courting", "A: Have you seen <who> and <other> lately?", "B: Everybody has. They haven't seen us. {laugh}");
            k.Add(t, "news:courting", "A: <who> washed twice this week.", "B: <other>?", "A: <other>. {thumbsup}");
            k.Add(t, "news:married", "A: <who> and <other>, married! {cheer}", "B: I cried.", "A: You had an onion.", "B: I had an onion and I cried. {laugh}");
            k.Add(t, "news:married", "A: That was a fine wedding.", "B: I danced with the doorpost.", "A: It said you lead well. {bow} {>laugh}");
            k.Add(t, "news:child", "A: <who> and <other> have a little one: <what>!", "B: Another mouth.", "A: Another pair of hands, in time. {toast}");
            k.Add(t, "news:child", "A: Have you seen <what> yet? <who> is telling everyone.", "B: Twice this morning. {laugh}", "A: Only twice?");

            const string i = "idle";
            k.Each(i, "a:sweetheart", "Flowers. Do people still like flowers?", "What rhymes with... no. No poems.");
            k.Each(i, "a:married !a:quarrel", "I promised to be home before dark.", "Somebody's waiting with supper. Hm.");
            k.Each(i, "a:married a:quarrel", "I should say sorry. In a while.", "And another thing... no. Let it go.");
            k.Each(i, "a:parent", "Small boots. I must find small boots.", "It's gone quiet. That's never good.");
        }
    }
}
