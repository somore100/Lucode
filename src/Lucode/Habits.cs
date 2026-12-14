namespace Lucode;

/// <summary>
/// Habits from other languages (mostly Python and JavaScript) that look right at a glance but aren't Lucode,
/// each with the way to write it in Lucode. They are only looked up after a line has already failed,
/// so a working program is never affected: the error message just gets more useful.
/// Where the parser can see the program's own names and values, the examples use them.
/// </summary>
internal static class Habits
{
    public const string TrailingColon =
        "Lucode lines don't end with ':'. Remove it: the indented lines below already make the block.";

    public const string Colon = "Lucode lines don't end with ':'. Remove it.";

    public const string FormattedText =
        "Lucode has no f\"...\" text. Join text and values with +, like: \"Hello \" + name";

    public const string PrintOneValue =
        "'print' shows one value. To show several, join them with +, like: print \"Total: \" + total";

    public const string BracketComma =
        "Brackets hold one value, so ',' can't go here. A list is written: list 1, 2, 3";

    public const string DoubleSlash =
        "Lucode has no '//'. A comment starts with '#', and whole-number division is: floor (a / b)";

    public const string SlashStar = "Lucode has no '/* */'. A comment starts with '#' and runs to the end of the line.";

    public const string DoubleStar = "Lucode has no '**'. Powers use '^', like: 2 ^ 10";

    /// <summary>A command defined or called with brackets and commas; <paramref name="example"/> is its line the Lucode way.</summary>
    public static string Inputs(string example) =>
        $"A command's inputs go after its name, with spaces and no brackets or commas, like: {example}";

    /// <summary>x not in items: Lucode puts the 'not' in front.</summary>
    public static string NotIn(string? left, string? right) =>
        $"Lucode has no 'not in'. Put the 'not' first, like: not ({left ?? "x"} in {right ?? "items"})";

    /// <summary>
    /// A word at the start of a line (not followed by '=') that other languages use, or null.
    /// <paramref name="rest"/> is the rest of the line written out again, and <paramref name="shape"/> a name with its values
    /// ("greet name" from greet(name)); each is null when the line is too complicated to repeat.
    /// </summary>
    public static string? Word(string word, string? rest, string? shape) => word.ToLowerInvariant() switch
    {
        "elif" or "elsif" or "elseif" => $"Lucode has no '{word}'. Write: else if {rest ?? "x > 3"}",
        "def" or "function" or "func" or "fn" or "fun" => $"Lucode has no '{word}'. A command starts with 'to', like: to {shape ?? "greet name"}",
        "return" => $"Lucode has no '{word}'. A command hands back a value with 'give', like: give {rest ?? "total"}",
        "import" or "include" or "require" or "from" => $"Lucode has no '{word}'. Another file is loaded with 'use', like: use \"helpers.luc\"",
        "let" or "var" or "const" => $"Lucode has no '{word}'. Just write the name and its value, like: {rest ?? "x = 5"}",
        "end" or "endif" => $"Lucode has no '{word}'. A block ends where its indented lines stop.",
        "echo" or "puts" or "printf" or "println" => $"Lucode has no '{word}'. A value is shown with 'print', like: print {rest ?? "\"hello\""}",
        "foreach" => $"Lucode writes '{word}' as two words, like: for each item in items",
        "class" or "struct" => $"Lucode has no '{word}'. Values that belong together go in a record, like: person = name: \"Sam\", age: 30",
        "switch" or "match" => $"Lucode has no '{word}'. Check one case after another with 'if' and 'else if'.",
        _ => null,
    };

    /// <summary>'then' / 'do' / 'begin' left at the end of an 'if' or 'while' line.</summary>
    public static string? Filler(string word) =>
        word.ToLowerInvariant() is ("then" or "do" or "begin")
            ? $"Lucode needs no '{word}'. End the line there, and indent the lines that belong to it."
            : null;

    /// <summary>x += 1, x++, x := 5, written out the Lucode way. <paramref name="amount"/> is the value after the sign, when it is a simple one.</summary>
    public static string Compound(string name, string op, string? amount) => op == ":="
        ? $"Lucode has no ':='. Write: {name} = {amount ?? "5"}"
        : $"Lucode has no '{op}'. Write it out, like: {name} = {name} {op[0]} {amount ?? "1"}";

    /// <summary>name(...) for a function Lucode writes another way, or null. <paramref name="arg"/> is what's in the brackets, when it is simple.</summary>
    public static string? Call(string name, string? arg)
    {
        string? way = name.ToLowerInvariant() switch
        {
            "len" or "length" or "size" or "count" => $"count of {arg ?? "items"}",
            // (the '#' part is a Lucode comment, so the line still works when it is copied)
            "str" or "string" or "tostring" => $"\"Total: \" + {arg ?? "total"}   # + joins text and numbers",
            "int" or "float" or "parseint" or "parsefloat" => $"number {arg ?? "\"42\""}",
            "input" or "prompt" or "raw_input" or "readline" => $"ask {arg ?? "\"Name?\""}",
            "range" => "repeat 10 times",
            "max" => $"largest of {arg ?? "items"}",
            "min" => $"smallest of {arg ?? "items"}",
            "sum" => $"sum of {arg ?? "items"}",
            "average" or "avg" or "mean" => $"average of {arg ?? "items"}",
            "sorted" => $"{arg ?? "items"}.sorted",
            "reversed" => $"{arg ?? "items"}.reversed",
            "open" => $"read {arg ?? "\"notes.txt\""}",
            "ceil" => $"ceiling {arg ?? "x"}",
            "pow" => "2 ^ 10",
            _ => null,
        };
        return way is null ? null : $"Lucode has no '{name}(...)'. Write: {way}";
    }

    /// <summary>
    /// The Lucode way for a method of another language (items.append(5), name.upper()), or null.
    /// <paramref name="target"/> is what comes before the dot (a name, or text in quotes) and <paramref name="arg"/>
    /// the value in the brackets, each when it is simple.
    /// </summary>
    public static string? Method(string name, string? target, string? arg = null)
    {
        string list = target ?? "items", text = target ?? "text";
        return name.ToLowerInvariant() switch
        {
            "append" or "push" or "add" => $"add {arg ?? "5"} to {list}",
            "pop" => $"remove last from {list}",
            "shift" => $"remove first from {list}",
            "remove" => $"remove item 1 from {list}",
            "insert" => $"insert 5 at 1 in {list}",
            "clear" => $"{list} = list   # a list with nothing in it",
            "sort" => $"sort {list}",
            "reverse" => $"reverse {list}",
            "len" or "length" or "size" or "count" => $"{list}.count",
            "upper" or "touppercase" or "upcase" => $"{text}.upper",
            "lower" or "tolowercase" or "downcase" => $"{text}.lower",
            "strip" or "trim" => $"{text}.trim",
            "split" => $"split {text} by {arg ?? "\",\""}",
            // JavaScript items.join(", ") has the list before the dot; Python ", ".join(items) has the text there.
            "join" => target is not null && target.StartsWith('"')
                ? $"join {arg ?? "items"} with {target}"
                : $"join {list} with {arg ?? "\", \""}",
            "replace" => $"replace \"a\" with \"b\" in {text}",
            "find" => $"find {arg ?? "\"a\""} in {text}",
            "contains" or "includes" or "has" => $"{arg ?? "5"} in {list}",
            "log" or "println" => $"print {arg ?? "\"hello\""}",
            "write" => $"write {arg ?? "\"hello\""} to \"notes.txt\"",
            "read" => "read \"notes.txt\"",
            // Math.floor(x), math.sqrt(x): Lucode's math words need no 'Math.'
            "floor" or "sqrt" or "round" or "abs" => $"{name.ToLowerInvariant()} {arg ?? "x"}",
            "ceil" => $"ceiling {arg ?? "x"}",
            "max" => $"largest of {arg ?? "items"}",
            "min" => $"smallest of {arg ?? "items"}",
            "pow" => "2 ^ 10",
            _ => null,
        };
    }

    /// <summary>items.count(), name.upper(): a dot read is real Lucode, it just takes no brackets.</summary>
    public static string NoBrackets(string name, string? target)
    {
        string shown = target ?? ((name is "upper" or "lower" or "trim") ? "name" : "items");
        return $"'.{name}' is written without brackets, like: {shown}.{name}";
    }

    /// <summary>A character Lucode doesn't use at all, or null; <paramref name="next"/> is the one after it.</summary>
    public static string? Symbol(char c, char next) => c switch
    {
        '\'' or '`' => "Lucode writes text in double quotes, like: \"hello\"",
        '[' or ']' => $"Lucode has no '{c}'. A list is written list 1, 2, 3, and an item is read with: item 1 of items (counting from 1)",
        '{' or '}' => $"Lucode has no '{c}'. A block is the indented lines under a line, and a record is written: name: \"Sam\", age: 30",
        ';' => "Lucode needs no ';'. Put each statement on its own line.",
        '&' => $"Lucode has no '{(next == '&' ? "&&" : "&")}'. Write 'and', like: if a and b",
        '|' => $"Lucode has no '{(next == '|' ? "||" : "|")}'. Write 'or', like: if a or b",
        '?' => "Lucode has no '?'. To choose between two values, use 'if' and 'else' lines.",
        _ => null,
    };
}
