using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PopulousRemake
{
    internal sealed class OriginalEncyclopaedia
    {
        internal readonly struct Word
        {
            internal readonly string Text;
            internal readonly int Link, Gauge;
            internal readonly bool Bold, SpaceBefore;
            internal Word(string text, int link = -1, bool bold = false, bool spaceBefore = false, int gauge = -1)
            { Text = text; Link = link; Bold = bold; SpaceBefore = spaceBefore; Gauge = gauge; }
        }

        internal sealed class Page
        {
            internal string Title;
            internal readonly List<Word> Words = new();
        }

        private static readonly Regex Tokens = new(@"<[^>]*>|[^<>\s]+|\s+",RegexOptions.CultureInvariant);
        private readonly string[] records;
        private readonly int first;
        private readonly Dictionary<int,Page> parsed = new();

        internal OriginalEncyclopaedia(string directory)
        {
            records = Encoding.Unicode.GetString(File.ReadAllBytes(Path.Combine(directory,"language","lang00.dat"))).Split('\0');
            first = Array.FindIndex(records,s => s.StartsWith("<t>Main Menu</t>",StringComparison.Ordinal) && s.Contains("<a 63>"));
            if (first < 0 || first+87 >= records.Length) throw new InvalidDataException("The English encyclopaedia is incomplete.");
        }

        internal string Hint(int id) => (uint)id<(uint)records.Length ? records[id] : null;

        internal Page Get(int id)
        {
            if (id is < 0 or > 87) id = 74;
            if (parsed.TryGetValue(id,out var page)) return page;
            var source = records[first+id];
            int endTitle = source.IndexOf("</t>",StringComparison.Ordinal);
            page = new Page {Title = endTitle<3 ? "Populous Encyclopaedia" : source.Substring(3,endTitle-3)};
            string body = endTitle<0 ? source : source.Substring(endTitle+4);
            if (id is 10 or 11)
            {
                // The Disembark icon stays a left button. Only orders into the world change.
                body=body.Replace("<b>Left Clicking</b> on the building","<b>Right Clicking</b> on the building")
                    .Replace("<b>left-click</b> on the Boat","<b>right-click</b> on the Boat")
                    .Replace("<b>left-click</b> on the Balloon","<b>right-click</b> on the Balloon")
                    .Replace("<b>left-click</b> on each","<b>right-click</b> on each")
                    .Replace("<b>left-click</b> anywhere","<b>right-click</b> anywhere")
                    .Replace("<b>left-click</b> on dry land","<b>right-click</b> on dry land")
                    .Replace("select the Balloon of a Follower","select the Balloon or a Follower");
            }
            if (id==21 || id is >=47 and <=58)
            {
                // The remake issues world orders with the right button. Rune targeting still uses the left.
                body = body.Replace("<b>left-click</b>","<b>right-click</b>");
                if (id==54) body+="<r><r>Press <b>G</b> to assign the selected guards to your Shaman.";
            }
            int link = -1;
            bool bold = false, space = false;
            foreach (Match m in Tokens.Matches(body))
            {
                string token = m.Value;
                if (token == "<r>") { if (page.Words.Count>0) page.Words.Add(new Word("\n")); space=false; }
                else if (token == "<b>") bold=true;
                else if (token == "</b>") bold=false;
                else if (token is "</a>" or "<a/>") link=-1;
                else if (token.StartsWith("<a ") && int.TryParse(token.Substring(3,token.Length-4),out int destination))
                    link=destination;
                else if (token.StartsWith("<i ") && int.TryParse(token.Substring(3,token.Length-4),out int value))
                    page.Words.Add(new Word("",gauge:value));
                else if (char.IsWhiteSpace(token[0])) space=true;
                else if (token[0]!='<') { page.Words.Add(new Word(token,link,bold,space)); space=false; }
            }
            parsed[id]=page;
            return page;
        }
    }
}
