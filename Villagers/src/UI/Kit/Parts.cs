using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a window shows, written down: each part is plain data, made afresh every time a window describes itself.
    /// KitStack compares it with what's on screen and changes only what differs, so nothing flickers under the mouse.
    /// </summary>
    internal abstract class Part
    {
        /// <summary>How many of these stand side by side (1 fills the line).</summary>
        public int Across = 1;
        /// <summary>A fixed width instead, for cells.</summary>
        public float Px;
        public string Hover;
        /// <summary>How it works, for the mouse to bring up. A picked row's is on the ? beside the picked thing's name too.</summary>
        public string About;
        public virtual string Title => "";
        public abstract PartView NewView();
    }

    /// <summary>A small orange heading over some rows.</summary>
    internal class Cap : Part { public string Text; public override PartView NewView() => new CapView(); }

    /// <summary>A paragraph.</summary>
    internal class Para : Part
    {
        public string Text;
        public bool Soft, Centre;
        public int Size = UiKit.SizeButton;
        public override PartView NewView() => new ParaView();
    }

    /// <summary>A small title over the picked thing: its picture, its name and a line under it. More is what its ? brings up.</summary>
    internal class Head : Part { public Sprite Icon; public string Name, Sub, More = ""; public override PartView NewView() => new HeadView(); }

    /// <summary>One thing in a list, as the crafting window lists recipes: picture, name, a line under it, a value at the right.</summary>
    internal class Row : Part
    {
        public Sprite Icon;
        public string Name, Sub, Right;
        public Color? SubColor, RightColor;
        public bool On, Grey, Star;
        public Action Click, RightClick;
        public override string Title => Name;
        public override PartView NewView() => new RowView();
    }

    /// <summary>A group at the left, as the hammer has them: a name and how many.</summary>
    internal class Tag : Part
    {
        public string Name, Count;
        public bool On, Hot;
        public Action Click;
        public override PartView NewView() => new TagView();
    }

    /// <summary>A square with a picture and a number, as the hammer shows its pieces.</summary>
    internal class Cell : Part
    {
        public Sprite Icon;
        public Color? Fill;
        public string Count, Name;
        public bool On, Star, Red, Dim;
        /// <summary>The picture's own colour, for silver art like the stars.</summary>
        public Color? Tint;
        public Action Click, RightClick;
        public override PartView NewView() => new CellView();
    }

    /// <summary>A label at the left, its value at the right.</summary>
    internal class Fact : Part { public string Name, Value; public Color? Color; public override PartView NewView() => new FactView(); }

    /// <summary>What something takes, in the crafting window's slots.</summary>
    internal class Cost : Part { public string Label; public readonly List<Need> Needs = new List<Need>(); public override PartView NewView() => new CostView(); }

    internal class Need { public Sprite Icon; public string Name, Count; public bool Short; }

    /// <summary>A box to tick.</summary>
    internal class Check : Part
    {
        public string Name, Sub;
        public bool On, Grey;
        public Action Click;
        public override string Title => Name;
        public override PartView NewView() => new CheckView();
    }

    /// <summary>A line of a list that's done or not: a tick or a cross.</summary>
    internal class Done : Part
    {
        public string Text;
        public bool Ok;
        /// <summary>One of several that will do: no cross while it isn't done.</summary>
        public bool Maybe;
        public override PartView NewView() => new DoneView();
    }

    /// <summary>An amount to slide. A click on the number asks for one.</summary>
    internal class Amount : Part
    {
        public string Name;
        public float Min, Max, Value, Step = 1f;
        public Func<float, string> Say;
        public Action<float> Set;
        /// <summary>Told while it's still being dragged (for a ring on the ground and the like).</summary>
        public Action<float> Live;
        /// <summary>The most a typed number may be, when that's more than the slider goes to.</summary>
        public float Typed;
        public bool Grey;
        public override PartView NewView() => new AmountView();
    }

    /// <summary>A bar with a name and a value over it.</summary>
    internal class Meter : Part { public string Name, Value; public float Frac; public Color Color = UiKit.Orange; public override PartView NewView() => new MeterView(); }

    /// <summary>One of a few choices side by side, drawn as a tab.</summary>
    internal class Choice : Part { public string Name; public bool On, Grey; public Action Click; public override PartView NewView() => new ChoiceView(); }

    internal class Rule : Part { public override PartView NewView() => new RuleView(); }

    internal class Gap : Part { public float H = 8f; public override PartView NewView() => new GapView(); }

    /// <summary>
    /// A button with a word or two. After a line break in its name comes the longer wording, for its mouseover: "Map\nShow on the map".
    /// A tag works the same way. Sure makes it ask once more, with those words, before it acts.
    /// </summary>
    internal class Btn : Part
    {
        public string Name, Sure;
        public bool Big, Grey;
        public Action Click;
        public override PartView NewView() => new BtnView();
    }

    /// <summary>Something of a window's own (a map, a live picture). Built again when Id changes; Refresh runs on every showing.</summary>
    internal class Own : Part
    {
        public string Id = "";
        public float H;
        public Func<Transform, float, Action> Make;
        public override PartView NewView() => new OwnView();
    }

    /// <summary>A list of parts, with a short way to write each.</summary>
    internal class Parts : List<Part>
    {
        public void Cap(string s) => Add(new Cap { Text = s });
        public void Text(string s, bool soft = false) { if (!string.IsNullOrEmpty(s)) Add(new Para { Text = s, Soft = soft }); }
        public void Note(string s) => Add(new Para { Text = s, Soft = true, Centre = true, Size = UiKit.SizeSmall });
        public void Head(Sprite icon, string name, string sub = "") => Add(new Head { Icon = icon, Name = name, Sub = sub });
        /// <summary>Something more to read about the picked thing, behind the ? beside its name.</summary>
        public void More(string s)
        {
            if (string.IsNullOrEmpty(s) || !(Find(x => x is Head) is Head h)) return;
            h.More = h.More.Length > 0 ? h.More + "\n" + s : s;
        }
        public Fact Fact(string name, string value, Color? c = null)
        {
            var f = new Fact { Name = name, Value = value, Color = c };
            Add(f);
            return f;
        }
        public void Line() => Add(new Rule());
        public void Space(float h = 8f) => Add(new Gap { H = h });
        public void Done(string s, bool ok) => Add(new Done { Text = s, Ok = ok });

        public Row Row(Sprite icon, string name, string sub, string right, bool on, Action click)
        {
            var r = new Row { Icon = icon, Name = name, Sub = sub, Right = right, On = on, Click = click };
            Add(r);
            return r;
        }

        public Tag Tag(string name, string count, bool on, Action click, bool hot = false)
        {
            string full = Split(ref name);
            var t = new Tag { Name = name, About = full, Count = count, On = on, Click = click, Hot = hot };
            Add(t);
            return t;
        }

        public Cell Cell(Sprite icon, string count, bool on, Action click)
        {
            var c = new Cell { Icon = icon, Count = count, On = on, Click = click, Px = KitLook.CellSize };
            Add(c);
            return c;
        }

        public Check Check(string name, string sub, bool on, Action click)
        {
            var c = new Check { Name = name, Sub = sub, On = on, Click = click };
            Add(c);
            return c;
        }

        public Choice Choice(string name, int across, bool on, Action click)
        {
            var c = new Choice { Name = name, Across = across, On = on, Click = click };
            Add(c);
            return c;
        }

        public Amount Amount(string name, float value, float min, float max, Action<float> set, Func<float, string> say = null, float step = 1f)
        {
            var a = new Amount { Name = name, Value = value, Min = min, Max = max, Set = set, Say = say, Step = step };
            Add(a);
            return a;
        }

        /// <summary>Leaves the short name, hands back the longer wording after the line break (null for none).</summary>
        private static string Split(ref string name)
        {
            int at = name.IndexOf('\n');
            if (at < 0) return null;
            string full = name.Substring(at + 1);
            name = name.Substring(0, at);
            return full;
        }

        public Btn Big(string name, Action click, bool ok = true, string sure = null)
        {
            string full = Split(ref name);
            var b = new Btn { Name = name, About = full, Click = click, Grey = !ok, Big = true, Sure = sure };
            Add(b);
            return b;
        }

        public Btn Small(string name, Action click, bool ok = true, string sure = null)
        {
            string full = Split(ref name);
            var b = new Btn { Name = name, About = full, Click = click, Grey = !ok, Sure = sure };
            Add(b);
            return b;
        }

        public void Meter(string name, string value, float frac, Color c) => Add(new Meter { Name = name, Value = value, Frac = frac, Color = c });

        public void Own(string id, float h, Func<Transform, float, Action> make) => Add(new Own { Id = id, H = h, Make = make });
    }

    /// <summary>A whole window, described.</summary>
    internal class Page
    {
        /// <summary>Which page this is. Another one starts its lists at the top.</summary>
        public string Id = "", PickId = "";
        public Sprite Icon;
        public string Title = "", Sub = "", Level = "";
        /// <summary>What the search box says while it's empty; null for no search box.</summary>
        public string Find;
        public readonly List<PageTab> Tabs = new List<PageTab>();
        /// <summary>The groups (a wide window) or the list (a small one).</summary>
        public readonly Parts Left = new Parts();
        /// <summary>Pinned under them.</summary>
        public readonly Parts LeftFoot = new Parts();
        /// <summary>The things, in a wide window.</summary>
        public readonly Parts Mid = new Parts();
        /// <summary>The picked thing, and the buttons pinned under it.</summary>
        public readonly Parts Body = new Parts();
        public readonly Parts Foot = new Parts();

        /// <summary>Puts what each part is about on its mouseover, and the picked row's on the ? too.</summary>
        public void Finish()
        {
            Head head = Body.Find(x => x is Head) as Head;
            foreach (Parts list in new[] { Left, LeftFoot, Mid, Body, Foot })
                foreach (Part p in list)
                {
                    if (string.IsNullOrEmpty(p.About)) continue;
                    p.Hover = p.Title.Length > 0 ? p.Title + "\n" + p.About : p.About;
                    if (head != null && (list == Left || list == Mid) && p is Row r && r.On) head.More = head.More.Length > 0 ? p.About + "\n" + head.More : p.About;
                }
        }

        public void Tab(string name, bool on, Action open, string count = "") => Tabs.Add(new PageTab { Name = name, On = on, Open = open, Count = count });
    }

    internal class PageTab { public string Name, Count; public bool On; public Action Open; }
}
