using System.Text.RegularExpressions;

namespace FreePdf.Demo;

/// <summary>
/// Picks out of a sample file just the code that built one PDF, the way the QuickGrid samples show the code next to each
/// example: the method that builds it, the helpers, constants and fields it uses (followed through every call), the
/// <c>Build</c> method that finishes it when that is a different method, and the settings types it reads. Code for the
/// sample's other PDFs is left out.
/// </summary>
/// <remarks>
/// The samples are laid out the same way, which this relies on: usings, then types at the left margin, with one static
/// class whose members start four spaces in. A comment directly above a member belongs to it.
/// </remarks>
public static partial class SampleCode
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "private", "public", "internal", "protected", "static", "readonly", "const", "partial", "void", "new", "params",
        "if", "for", "foreach", "while", "switch", "return", "using", "this", "base", "typeof", "nameof", "default",
    };

    /// <summary>The code behind the PDF that <paramref name="member"/> builds, or behind <c>Build</c> when it is null.</summary>
    public static string For(string sourceFile, string? member)
    {
        var file = Parse(SampleAssets.Source(sourceFile));
        var root = member != null && file.Members.Any(m => m.Name == member) ? member : "Build";

        // Settings shared by several samples live in a file of their own, such as ScenarioOptions.cs.
        foreach (Match shared in SharedOptions().Matches(SampleAssets.Source(sourceFile)))
        {
            var name = shared.Groups[1].Value;
            if (file.Types.All(t => t.Name != name) && SampleAssets.Exists(name + ".cs"))
            {
                file.Types.AddRange(Parse(SampleAssets.Source(name + ".cs")).Types);
            }
        }

        // Follow references from the root through the class's members and the file's types.
        var members = new HashSet<string> { root };
        var types = new HashSet<string>();
        var queue = new Queue<string>(new[] { root });
        while (queue.Count > 0)
        {
            var name = queue.Dequeue();
            var current = file.Members.FirstOrDefault(m => m.Name == name);
            var text = current?.Text ?? file.Types.First(t => t.Name == name).Text;

            // Members are followed from members only: a settings enum names every template, but uses none of them.
            foreach (var other in file.Members.Where(m => current != null && m.Name != "Build" && !members.Contains(m.Name) && Uses(text, m.Name)))
            {
                members.Add(other.Name);
                queue.Enqueue(other.Name);
            }

            foreach (var type in file.Types.Where(t => !types.Contains(t.Name) && Uses(text, t.Name)))
            {
                types.Add(type.Name);
                queue.Enqueue(type.Name);
            }
        }

        // The Build method that wraps a template: it picks the template and makes the PDF. Its own references are
        // the other templates, so they are not followed.
        var build = root != "Build" ? file.Members.FirstOrDefault(m => m.Name == "Build") : null;
        if (build != null)
        {
            foreach (var type in file.Types.Where(t => !types.Contains(t.Name) && Uses(build.Text, t.Name)))
            {
                types.Add(type.Name);
            }
        }

        var parts = new List<string> { string.Join("\n", file.Usings) };
        var rootMember = file.Members.First(m => m.Name == root);
        parts.Add(rootMember.Text);
        parts.AddRange(file.Members.Where(m => m.Name != root && members.Contains(m.Name) && m.IsMethod).Select(m => m.Text));
        parts.AddRange(file.Members.Where(m => members.Contains(m.Name) && !m.IsMethod).Select(m => m.Text));
        if (build != null)
        {
            parts.Add("// Build() picks this one from the settings and makes the PDF:\n" + build.Text);
        }

        var settings = file.Types.Where(t => types.Contains(t.Name)).Select(t => t.Text).ToList();
        if (settings.Count > 0)
        {
            parts.Add("// The settings from the panel on the left:\n" + string.Join("\n\n", settings));
        }

        return string.Join("\n\n", parts.Where(p => p.Length > 0));
    }

    /// <summary>True when <paramref name="text"/> names <paramref name="name"/> on its own, not as a member of something else.</summary>
    private static bool Uses(string text, string name) =>
        Regex.IsMatch(text, $@"(?<![.\w]){Regex.Escape(name)}\b");

    private sealed record Block(string Name, string Text, bool IsMethod);

    private sealed record SourceFile(List<string> Usings, List<Block> Types, List<Block> Members);

    private static SourceFile Parse(string source)
    {
        var lines = source.Split('\n');
        var usings = lines.Where(l => l.StartsWith("using ", StringComparison.Ordinal)).ToList();
        var types = new List<Block>();
        var members = new List<Block>();

        var i = 0;
        while (i < lines.Length)
        {
            var line = lines[i];
            if (!IsTopLevelStart(line))
            {
                i++;
                continue;
            }

            // Leading comments, then the declaration.
            var start = i;
            while (i < lines.Length && lines[i].StartsWith("//", StringComparison.Ordinal))
            {
                i++;
            }

            if (i >= lines.Length || !TypeName().IsMatch(lines[i]))
            {
                i = start + 1; // a comment that does not belong to a type
                continue;
            }

            var declaration = lines[i];
            var end = i;
            if (!declaration.TrimEnd().EndsWith(';'))
            {
                while (end < lines.Length && lines[end] != "}")
                {
                    end++;
                }
            }

            var match = TypeName().Match(declaration);
            if (match.Success && declaration.Contains("static class", StringComparison.Ordinal))
            {
                members.AddRange(ParseMembers(lines, i + 2, end));
            }
            else if (match.Success)
            {
                types.Add(new Block(match.Groups[2].Value, string.Join("\n", lines[start..(end + 1)]), false));
            }

            i = end + 1;
        }

        return new SourceFile(usings, types, members);
    }

    private static bool IsTopLevelStart(string line) =>
        line.StartsWith("public ", StringComparison.Ordinal) || line.StartsWith("internal ", StringComparison.Ordinal)
        || line.StartsWith("//", StringComparison.Ordinal);

    /// <summary>Members of the sample class: lines <paramref name="from"/> up to the class's closing brace.</summary>
    private static IEnumerable<Block> ParseMembers(string[] lines, int from, int to)
    {
        var starts = new List<int>();
        for (var i = from; i < to; i++)
        {
            var line = lines[i];
            var isStart = line.StartsWith("    ", StringComparison.Ordinal) && !line.StartsWith("     ", StringComparison.Ordinal)
                && (line.TrimStart().StartsWith("//", StringComparison.Ordinal) || line.TrimStart().StartsWith('[') || MemberStart().IsMatch(line));
            // A comment followed by the declaration it describes is one start.
            if (isStart && !(starts.Count > 0 && IsContinuousComment(lines, starts[^1], i)))
            {
                starts.Add(i);
            }
        }

        for (var s = 0; s < starts.Count; s++)
        {
            var end = s + 1 < starts.Count ? starts[s + 1] : to;
            var block = lines[starts[s]..end].ToList();
            while (block.Count > 0 && string.IsNullOrWhiteSpace(block[^1]))
            {
                block.RemoveAt(block.Count - 1);
            }

            var declaration = block.First(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal));
            var name = NameOf(declaration);
            if (name == null)
            {
                continue;
            }

            var text = string.Join("\n", block.Select(l => l.StartsWith("    ", StringComparison.Ordinal) ? l[4..] : l.TrimStart()));
            yield return new Block(name, text, declaration.Contains('(') && !declaration.Contains(" readonly ", StringComparison.Ordinal) && !Regex.IsMatch(declaration, @"\bconst\b"));
        }
    }

    /// <summary>True when every line from <paramref name="start"/> to just before <paramref name="i"/> is a comment.</summary>
    private static bool IsContinuousComment(string[] lines, int start, int i)
    {
        for (var j = start; j < i; j++)
        {
            if (!lines[j].TrimStart().StartsWith("//", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The member's name: the first identifier followed by "(", "=" or ";" that is not a keyword.</summary>
    private static string? NameOf(string declaration)
    {
        foreach (Match m in MemberName().Matches(declaration))
        {
            if (!Keywords.Contains(m.Groups[1].Value))
            {
                return m.Groups[1].Value;
            }
        }

        return null;
    }

    [GeneratedRegex(@"^\s*(public|private|internal|protected|static|const)\b")]
    private static partial Regex MemberStart();

    [GeneratedRegex(@"\b([A-Za-z_]\w*)\s*(\(|=(?!>)|;)")]
    private static partial Regex MemberName();

    [GeneratedRegex(@"\b(\w+Options)\b")]
    private static partial Regex SharedOptions();

    [GeneratedRegex(@"\b(class|enum|record|struct)\s+(\w+)")]
    private static partial Regex TypeName();
}
