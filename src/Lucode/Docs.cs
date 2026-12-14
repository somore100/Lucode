namespace Lucode;

/// <summary>Short explanations of Lucode's words, shown by the language server when you hover over one or complete it.</summary>
internal static class Docs
{
    public static readonly IReadOnlyDictionary<string, (string Summary, string Example)> Words =
        new Dictionary<string, (string Summary, string Example)>(StringComparer.OrdinalIgnoreCase)
    {
        ["print"] = ("Shows a value.", "print \"Hello\""),
        ["if"] = ("Runs the indented block when the condition is true.", "if score >= 10\n    print \"win\""),
        ["else"] = ("Runs when the `if` above was false. `else if` chains another test.", "else if score >= 5\n    print \"almost\""),
        ["rule"] = ("Names a formula that is recalculated every time it is read. Several rules with one name mean \"any of them\".", "rule can_enter = has_key and is_owner"),
        ["when"] = ("Runs its block the moment the condition becomes true (checked after every assignment).", "when can_enter\n    print \"Door opens\""),
        ["why"] = ("Explains which values decided a name.", "why can_enter"),
        ["repeat"] = ("Runs the block a number of times.", "repeat 3 times\n    print \"hi\""),
        ["times"] = ("Part of `repeat N times`.", "repeat 3 times"),
        ["while"] = ("Runs the block while the condition is true.", "while count < 10\n    count = count + 1"),
        ["for"] = ("`for each name in things` runs the block once per item (or letter, or record field name).", "for each item in things\n    print item"),
        ["each"] = ("Part of `for each`.", "for each item in things"),
        ["to"] = ("Defines a command: `to name inputs` with an indented body. Call it as `name value value`. In `add 5 to xs` and `write t to \"f\"` it means \"into\".", "to double x\n    give x * 2"),
        ["give"] = ("Hands a value back from a command.", "give x * 2"),
        ["list"] = ("Makes a list; positions start at 1. `list` alone is empty.", "list 1, 2, 3"),
        ["record"] = ("Makes a record of named fields. `record` alone is empty; `name: value, ...` also makes one.", "person = name: \"Sam\", age: 30"),
        ["and"] = ("Both sides must be true.", "has_key and is_owner"),
        ["or"] = ("Either side is enough.", "has_key or is_owner"),
        ["not"] = ("Turns true into false and the other way round.", "not is_owner"),
        ["is"] = ("Another way to write `=` when comparing; `is not` means not equal.", "if name is \"Sam\""),
        ["in"] = ("`x in things` is true when the list, text or record contains x. Also part of `for each`, `find` and `replace`.", "if 3 in scores"),
        ["true"] = ("The true value.", "done = true"),
        ["false"] = ("The false value.", "done = false"),
        ["add"] = ("Puts a value on the end of a list.", "add 5 to scores"),
        ["remove"] = ("Takes an item out of a list (`remove first from xs` and `remove last from xs` take the end ones), or a field out of a record.", "remove item 2 from scores   or   remove last from scores   or   remove field age from person"),
        ["sort"] = ("Puts a list in order (numbers, or text). `descending` reverses it. `xs.sorted` gives a sorted copy and leaves xs alone.", "sort scores descending"),
        ["reverse"] = ("Puts a list's items in the opposite order. `xs.reversed` gives a reversed copy and leaves xs alone.", "reverse scores"),
        ["insert"] = ("Puts a value into a list at a position; the items from there on move up one. Position 1 is the front, and one more than the count is the end.", "insert 5 at 2 in scores"),
        ["at"] = ("Part of `insert value at position in list`.", "insert 5 at 2 in scores"),
        ["first"] = ("`xs.first` (or `first of xs`) is the first item of a list, or the first letter of a text. In `remove first from xs` it names the item that goes.", "scores.first"),
        ["last"] = ("`xs.last` (or `last of xs`) is the last item of a list, or the last letter of a text. In `remove last from xs` it names the item that goes.", "scores.last"),
        ["reversed"] = ("`xs.reversed` is a copy of a list or text the other way round; the original stays as it is.", "name.reversed"),
        ["sorted"] = ("`xs.sorted` is a sorted copy of a list (numbers, or text); the original stays as it is. `sort xs` changes the list itself.", "scores.sorted"),
        ["descending"] = ("Part of `sort`: biggest first, or Z to A.", "sort scores descending"),
        ["set"] = ("Changes (or adds) a field of a record.", "set age of person to 31"),
        ["item"] = ("`item N of xs` is one item of a list or letter of a text, counting from 1; `item \"name\" of person` is a record field.", "item 2 of scores"),
        ["count"] = ("`count of x` is how many items a list has, letters a text has, or fields a record has. `xs.count` says the same for a list or text.", "count of scores"),
        ["of"] = ("Links a word to the thing it works on: `item 2 of xs`, `count of xs`, `age of person`.", "age of person"),
        ["write"] = ("Puts text in a file, replacing what was there.", "write \"hello\" to \"notes.txt\""),
        ["append"] = ("Adds text and a new line to the end of a file, creating it if needed.", "append \"saved\" to \"log.txt\""),
        ["exists"] = ("True when a file is there.", "if exists \"notes.txt\""),
        ["lines"] = ("Splits text into a list of its lines.", "for each line in lines read \"notes.txt\""),
        ["read"] = ("Gives the whole text of a file.", "data = read \"notes.txt\""),
        ["ask"] = ("Shows a question and gives back the line the user types.", "name = ask \"Name?\""),
        ["use"] = ("Runs another file once, here, so its commands, rules and variables become available. Add 'as h' to keep that file apart and reach its names as h.name.", "use \"helpers.luc\" as h"),
        ["upper"] = ("Capital letters. `name.upper` says the same.", "upper name"),
        ["lower"] = ("Small letters. `name.lower` says the same.", "lower name"),
        ["trim"] = ("Removes spaces at both ends. `text.trim` says the same.", "trim text"),
        ["number"] = ("Turns text like \"42\" into a number.", "number ask \"Age?\""),
        ["find"] = ("Position of the first match counting from 1, or 0 when there is none.", "find \"a\" in text"),
        ["replace"] = ("Swaps every match for something else.", "replace \"a\" with \"b\" in text"),
        ["split"] = ("Cuts text into a list at a separator.", "split text by \",\""),
        ["join"] = ("Glues a list into text with a separator.", "join items with \", \""),
        ["by"] = ("Part of `split text by sep`.", "split text by \",\""),
        ["with"] = ("Part of `join` and `replace`.", "join items with \", \""),
        ["round"] = ("Nearest whole number (halves go away from zero).", "round 2.5"),
        ["floor"] = ("Whole number at or below.", "floor 3.9"),
        ["ceiling"] = ("Whole number at or above.", "ceiling 3.1"),
        ["abs"] = ("The number without its sign. Use brackets for negatives.", "abs (0 - 7)"),
        ["sqrt"] = ("Square root.", "sqrt 16"),
        ["random"] = ("A whole number from 1 up to the one given, like a die.", "random 6"),
        ["sum"] = ("`sum of xs` adds up a list of numbers.", "sum of scores"),
        ["largest"] = ("`largest of xs` is the biggest number in a list.", "largest of scores"),
        ["smallest"] = ("`smallest of xs` is the smallest number in a list.", "smallest of scores"),
        ["average"] = ("`average of xs` is the mean of a list of numbers.", "average of scores"),
        ["pi"] = ("The number pi (a variable you can use).", "2 * pi * radius"),
    };

    /// <summary>
    /// What a dot can read from a list or a text (items.count, name.upper). The interpreter, its error messages
    /// and the editor's completion after a '.' all use this one list.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, bool OfList, bool OfText, string Summary)> Reads =
        new (string Name, bool OfList, bool OfText, string Summary)[]
        {
            ("count", true, true, "How many items a list has, or letters a text has."),
            ("first", true, true, "The first item of a list, or the first letter of a text."),
            ("last", true, true, "The last item of a list, or the last letter of a text."),
            ("reversed", true, true, "A copy the other way round. The original stays as it is."),
            ("sorted", true, false, "A sorted copy of a list. The original stays as it is."),
            ("upper", false, true, "The text in capital letters."),
            ("lower", false, true, "The text in small letters."),
            ("trim", false, true, "The text without spaces at both ends."),
        };

    /// <summary>True when a dot can read this name from a list or a text.</summary>
    public static bool IsRead(string name) => Reads.Any(read => read.Name == name);

    /// <summary>The kind of value a dot read works on ("a list or text", "a list" or "text"), or null when it isn't a dot read.</summary>
    public static string? ReadsOf(string name)
    {
        foreach (var read in Reads)
            if (read.Name == name)
                return read.OfList && read.OfText ? "a list or text" : read.OfList ? "a list" : "text";
        return null;
    }
}
