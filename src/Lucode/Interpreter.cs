using System.Globalization;

namespace Lucode;

/// <summary>
/// Runs a parsed Lucode program. Values are plain C# objects:
/// double (number), string (text) and bool (true / false).
/// </summary>
public sealed class Interpreter
{
    private readonly Dictionary<string, object> _variables = new();
    // Several rules with one name are kept in the order they were written: "any of them".
    private readonly Dictionary<string, List<RuleStmt>> _rules = new();

    // Rules currently being worked out, in order, so a rule that depends on itself is caught.
    private readonly List<string> _evaluating = new();

    // 'when' blocks, in the order they were declared, and the ones currently running (innermost last).
    private readonly List<Watcher> _watchers = new();
    private readonly List<Watcher> _firing = new();
    private const int MaxWhenDepth = 100;
    private const int MaxLoopRuns = 1_000_000;

    // Commands, and the inputs / variables of the one currently running (null at the top level).
    private readonly Dictionary<string, CommandStmt> _commands = new();
    private Dictionary<string, object>? _locals;
    private int _callDepth;
    private const int MaxCallDepth = 200;

    // Files loaded with "use ... as h". Each one runs in an Interpreter of its own, sealed off from this one
    // (it can't see our variables, rules or commands), and is reached only by its name: h.total, h.greet "Sam".
    private readonly Dictionary<string, Interpreter> _modules = new();

    // 'give' sets these and every block stops running statements until the command call picks the value up.
    // (An exception here was far too slow: every call that gave a value paid for one.)
    private bool _giving;
    private object? _given;

    private TextWriter _output;
    private readonly TextReader _input;

    private sealed class Watcher
    {
        public required WhenStmt When { get; init; }

        /// <summary>The condition's value at the last check; false until it has been seen true.</summary>
        public bool WasTrue { get; set; }

        /// <summary>Set while the condition can't be worked out because a name has no value yet.</summary>
        public MissingValueError? Waiting { get; set; }
    }

    public Interpreter(TextWriter? output = null, TextReader? input = null)
    {
        _output = output ?? Console.Out;
        _input = input ?? Console.In;
        _variables["pi"] = Math.PI;
    }

    private readonly Random _random = new();

    /// <param name="finish">False in the REPL, where the program isn't over after each chunk.</param>
    public void Run(List<Stmt> program, bool finish = true)
    {
        foreach (var statement in program)
            Execute(statement);

        if (!finish) return;

        // A 'when' still waiting on a missing name at the end almost always means a typo.
        foreach (var watcher in _watchers)
            if (watcher.Waiting is { } missing)
                throw new LucodeError(watcher.When.Line,
                    $"This 'when' never ran: {missing.Message}");
    }

    // ----- Statements -----

    /// <summary>Runs a block's statements in order, stopping early once a 'give' has happened.</summary>
    private void RunBlock(List<Stmt> body)
    {
        foreach (var statement in body)
        {
            Execute(statement);
            if (_giving) return;
        }
    }

    private void Execute(Stmt statement)
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        switch (statement)
        {
            case AssignStmt assign:
                Assign(assign.Name, Evaluate(assign.Value), assign.Line);
                break;

            case ForEachStmt each:
                var source = Evaluate(each.Source);
                // Going through a copy, so changing the list inside the loop doesn't change the loop.
                IReadOnlyList<object> things = source switch
                {
                    RecordValue fields => fields.Names.Select(n => (object)n).ToArray(),
                    List<object> list => list.ToArray(),
                    string text => text.Select(c => (object)c.ToString()).ToArray(),
                    _ => throw new LucodeError(each.Line,
                        $"'for each' needs a list, text or record, but got {TypeName(source)} {Describe(source)}."),
                };
                foreach (var thing in things)
                {
                    Assign(each.Name, thing, each.Line);
                    RunBlock(each.Body);
                    if (_giving) break;
                }
                break;

            case AddStmt add:
                var addTo = CurrentList(add.Target, add.Line, "add to");
                var added = new List<object>(addTo) { Evaluate(add.Value) };
                Assign(add.Target, added, add.Line);
                break;

            case RemoveStmt remove:
                var removeFrom = CurrentList(remove.Target, remove.Line, "remove from");
                int removeAt = Position(Evaluate(remove.Position), removeFrom.Count, "list", remove.Line);
                var removed = new List<object>(removeFrom);
                removed.RemoveAt(removeAt);
                Assign(remove.Target, removed, remove.Line);
                break;

            case SortStmt sort:
                var sortFrom = CurrentList(sort.Target, sort.Line, "sort");
                Assign(sort.Target, Sorted(sortFrom, sort.Descending, sort.Line), sort.Line);
                break;

            case ReverseStmt reverse:
                var reverseFrom = CurrentList(reverse.Target, reverse.Line, "reverse");
                var turnedAround = new List<object>(reverseFrom);
                turnedAround.Reverse();
                Assign(reverse.Target, turnedAround, reverse.Line);
                break;

            case InsertStmt insert:
                var insertInto = CurrentList(insert.Target, insert.Line, "insert into");
                var insertValue = Evaluate(insert.Value);
                int insertAt = InsertPosition(Evaluate(insert.Position), insertInto.Count, insert.Line);
                var inserted = new List<object>(insertInto);
                inserted.Insert(insertAt, insertValue);
                Assign(insert.Target, inserted, insert.Line);
                break;

            case RemoveEndStmt ends:
                var endsFrom = CurrentList(ends.Target, ends.Line, "remove from");
                if (endsFrom.Count == 0)
                    throw new LucodeError(ends.Line,
                        $"The list is empty, so there is no {(ends.Last ? "last" : "first")} item to remove.");
                var endsLeft = new List<object>(endsFrom);
                endsLeft.RemoveAt(ends.Last ? endsLeft.Count - 1 : 0);
                Assign(ends.Target, endsLeft, ends.Line);
                break;

            case WriteStmt write:
                string writeTo = RequireText(Evaluate(write.Path), "write ... to", write.Line);
                try
                {
                    if (write.Append)
                        AppendLine(writeTo, Format(Evaluate(write.Value)));
                    else
                        WriteSafely(writeTo, Format(Evaluate(write.Value)));
                }
                catch (DirectoryNotFoundException)
                {
                    throw new LucodeError(write.Line, $"Can't write \"{writeTo}\": there is no such folder.");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    throw new LucodeError(write.Line, $"Can't write \"{writeTo}\": {e.Message}");
                }
                break;

            case RemoveFieldStmt unset:
                var unsetHolder = LookUp(new VariableExpr(unset.Target, unset.Line));
                if (unsetHolder is not RecordValue unsetRecord)
                    throw new LucodeError(unset.Line,
                        $"Can't remove a field of '{unset.Target}': it's {TypeName(unsetHolder)} {Describe(unsetHolder)}, not a record.");
                if (!unsetRecord.TryGet(unset.Field, out _))
                    throw MissingField(unset.Target, unset.Field, unsetRecord, unset.Line);
                Assign(unset.Target, unsetRecord.Without(unset.Field), unset.Line);
                break;

            case IncludeStmt { Alias: not null } named:
                LoadModule(named);
                break;

            case IncludeStmt include:
                foreach (var inner in include.Body)
                    Execute(inner);
                break;

            case SetFieldStmt set:
                var newValue = Evaluate(set.Value);
                var holder = LookUp(new VariableExpr(set.Target, set.Line));
                if (holder is not RecordValue record)
                {
                    // items.count = 5: a list or text can be read that way, but not set
                    bool readOnly = (holder is List<object> || holder is string) && Docs.IsRead(set.Path[0]);
                    throw new LucodeError(set.Line,
                        $"Can't set a field of '{set.Target}': it's {TypeName(holder)} {Describe(holder)}, not a record."
                        + (readOnly ? $" '.{set.Path[0]}' can be read from it, but not set." : ""));
                }
                Assign(set.Target, WithPath(record, set.Path, 0, newValue, set.Line), set.Line);
                break;

            case CommandStmt command:
                if (_commands.ContainsKey(command.Name))
                    throw new LucodeError(command.Line, $"Command '{command.Name}' is already defined.");
                if (_variables.ContainsKey(command.Name) || _rules.ContainsKey(command.Name))
                    throw new LucodeError(command.Line,
                        $"'{command.Name}' is already a variable or rule, so it can't also be a command.");
                _commands[command.Name] = command;
                break;

            case GiveStmt give:
                // Worked out first: the value may call other commands, which finish their own 'give'.
                _given = Evaluate(give.Value);
                _giving = true;
                break;

            case ExprStmt call:
                Call((CallExpr)call.Value);
                break;

            case RuleStmt rule:
                if (_variables.ContainsKey(rule.Name))
                    throw new LucodeError(rule.Line,
                        $"'{rule.Name}' already holds a value, so it can't also be a rule. Pick another name.");
                if (!_rules.TryGetValue(rule.Name, out var alternatives))
                    _rules[rule.Name] = alternatives = new List<RuleStmt>();
                // The same line twice is almost surely a copy-paste slip; a different formula is another way to get there.
                if (alternatives.FirstOrDefault(other => other.Signature == rule.Signature) is { } same)
                    throw new LucodeError(rule.Line,
                        $"Rule '{rule.Name}' is already defined on {SourceMap.Where(same.Line)}.");
                // Nothing is calculated yet: the formula is stored and worked out each time it's used.
                alternatives.Add(rule);
                break;

            case PrintStmt print:
                _output.WriteLine(Format(Evaluate(print.Value)));
                break;

            case RepeatStmt repeat:
                var times = Evaluate(repeat.Count);
                if (times is not double count)
                    throw new LucodeError(repeat.Line,
                        $"'repeat' needs a number, but got {TypeName(times)} {Describe(times)}.");
                if (count < 0 || count != Math.Floor(count))
                    throw new LucodeError(repeat.Line,
                        $"'repeat' needs a whole number of 0 or more, but got {Format(count)}.");
                if (count > MaxLoopRuns)
                    throw new LucodeError(repeat.Line,
                        $"'repeat' can't run more than {MaxLoopRuns} times, but got {Format(count)}.");
                for (double i = 0; i < count && !_giving; i++)
                    RunBlock(repeat.Body);
                break;

            case WhileStmt loop:
                for (int runs = 0; ; runs++)
                {
                    var test = Evaluate(loop.Condition);
                    if (test is not bool keepGoing)
                        throw new LucodeError(loop.Line,
                            $"'while' needs a true/false condition, but got {TypeName(test)} {Describe(test)}.");
                    if (!keepGoing) break;
                    if (runs >= MaxLoopRuns)
                        throw new LucodeError(loop.Line,
                            $"'while' ran {MaxLoopRuns} times in a row without stopping. Is the condition ever false?");
                    RunBlock(loop.Body);
                    if (_giving) break;
                }
                break;

            case WhyStmt why:
                _output.WriteLine(why.Module is null ? Explain(why.Target) : ExplainInModule(why));
                break;

            case IfStmt ifStmt:
                var condition = Evaluate(ifStmt.Condition);
                if (condition is not bool passed)
                    throw new LucodeError(ifStmt.Line,
                        $"'if' needs a true/false condition, but got {TypeName(condition)} {Describe(condition)}.");

                var branch = passed ? ifStmt.Then : ifStmt.Else;
                if (branch is not null)
                    RunBlock(branch);
                break;

            case WhenStmt whenStmt:
                var watcher = new Watcher { When = whenStmt };
                _watchers.Add(watcher);
                // Before it was declared it counted as false, so a condition that's already true fires now.
                try
                {
                    watcher.WasTrue = Test(watcher);
                }
                catch (LucodeError)
                {
                    _watchers.Remove(watcher); // a 'when' whose condition is broken must not stay and break every later assignment
                    throw;
                }
                if (watcher.WasTrue)
                    Fire(watcher);
                break;

            default:
                throw new InvalidOperationException($"Unknown statement {statement.GetType().Name}");
        }
    }

    /// <summary>Writes to a new file next to the target and then swaps it in, so a failed or interrupted write never destroys the old file.</summary>
    private static void WriteSafely(string path, string text)
    {
        string full = Path.GetFullPath(path);
        string temp = full + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        bool created = false;
        try
        {
            File.WriteAllText(temp, text);
            created = true;
            File.Move(temp, full, overwrite: true);
        }
        catch (UnauthorizedAccessException) when (!created)
        {
            // No room to make a temporary file here (a device such as /dev/null, say): write directly.
            File.WriteAllText(path, text);
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { }
            throw;
        }
    }

    /// <summary>Adds a line to the end of a file; if the file's last line was left without a line break, one is added first.</summary>
    private static void AppendLine(string path, string text)
    {
        bool needsBreak = false;
        if (File.Exists(path))
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (file.Length > 0)
            {
                file.Seek(-1, SeekOrigin.End);
                needsBreak = file.ReadByte() != '\n';
            }
        }
        File.AppendAllText(path, (needsBreak ? "\n" : "") + text + "\n");
    }

    /// <summary>The names and input counts of the commands defined so far (the prompt rebuilds its parser's table from this).</summary>
    public Dictionary<string, int> CommandArities() => _commands.ToDictionary(c => c.Key, c => c.Value.Inputs.Count);

    /// <summary>True once "use ... as name" has finished here (the prompt forgets names whose file never loaded).</summary>
    public bool HasModule(string name) => _modules.ContainsKey(name);

    // ----- Modules ("use ... as h") -----

    /// <summary>Runs the file in an Interpreter of its own and keeps it under its name.</summary>
    private void LoadModule(IncludeStmt include)
    {
        string name = include.Alias!;
        if (_modules.ContainsKey(name))
            throw new LucodeError(include.Line, $"'{name}' already names a module.");
        if (_variables.ContainsKey(name) || _rules.ContainsKey(name))
            throw new LucodeError(include.Line, $"'{name}' is already a variable or rule, so it can't also name a module.");
        if (_commands.ContainsKey(name))
            throw new LucodeError(include.Line, $"'{name}' is already a command, so it can't also name a module.");

        // It starts as empty as a program of its own (nothing of ours is handed over), and prints and reads where we do.
        var module = new Interpreter(_output, _input);
        // Run to the end like any program: a 'when' still waiting when its file is over is a mistake there too.
        module.Run(include.Body);
        _modules[name] = module;
    }

    /// <summary>Changes where this interpreter, and every module it has loaded, prints.</summary>
    private void SetOutput(TextWriter writer)
    {
        _output = writer;
        foreach (var module in _modules.Values)
            module.SetOutput(writer);
    }

    private Interpreter ModuleNamed(string name, int line) =>
        _modules.TryGetValue(name, out var module)
            ? module
            : throw new LucodeError(line, $"The module '{name}' hasn't been loaded.");

    /// <summary>The value of a variable or rule of this module, read from outside. Reading is all that's allowed.</summary>
    private object ReadMember(string name, string moduleName, int line)
    {
        if (_variables.TryGetValue(name, out var value))
            return value;
        if (_rules.TryGetValue(name, out var lines))
            return EvaluateRule(name, lines, line);
        throw NoSuchMember(name, moduleName, line);
    }

    private LucodeError NoSuchMember(string name, string moduleName, int line)
    {
        var known = _variables.Keys.Concat(_rules.Keys).Concat(_commands.Keys).ToList();
        return new LucodeError(line, $"The module '{moduleName}' has no value named '{name}'.{Suggest.Hint(name, known)}");
    }

    /// <summary>"why h.total": explained inside the module, with every name it mentions shown as h.name.</summary>
    private string ExplainInModule(WhyStmt why)
    {
        var module = ModuleNamed(why.Module!, why.Line);
        if (!module._variables.ContainsKey(why.Target.Name) && !module._rules.ContainsKey(why.Target.Name))
            throw module.NoSuchMember(why.Target.Name, why.Module!, why.Line);
        return module.Explain(why.Target, why.Module + ".");
    }

    /// <summary>Sets a variable. Inside a command it stays local; at the top level 'when' blocks are checked.</summary>
    private void Assign(string name, object value, int line)
    {
        if (_rules.TryGetValue(name, out var existingRule))
            throw new LucodeError(line,
                $"'{name}' is a rule ({SourceMap.Where(existingRule[0].Line)}), so it can't be set directly. " +
                "Change the values it depends on instead.");
        if (_locals is not null)
        {
            // Inside a command, assignments stay local; the outside world is untouched.
            _locals[name] = value;
            return;
        }
        _variables[name] = value;
        CheckWatchers();
    }

    private List<object> CurrentList(string name, int line, string verb)
    {
        var value = LookUp(new VariableExpr(name, line));
        return value as List<object>
            ?? throw new LucodeError(line, $"Can't {verb} '{name}': it's {TypeName(value)} {Describe(value)}, not a list.");
    }

    /// <summary>The record with the field at the end of the path set; a missing last field is added, a missing middle one is an error.</summary>
    private static RecordValue WithPath(RecordValue record, List<string> path, int depth, object value, int line)
    {
        string field = path[depth];
        if (depth == path.Count - 1)
            return record.With(field, value);

        if (!record.TryGet(field, out var child))
            throw MissingField(null, field, record, line);
        if (child is not RecordValue inner)
            throw new LucodeError(line, $"'{field}' is {TypeName(child)} {Describe(child)}, not a record, so it has no fields to set.");
        return record.With(field, WithPath(inner, path, depth + 1, value, line));
    }

    private static MissingValueError MissingField(string? owner, string field, RecordValue record, int line)
    {
        string whose = owner is null ? "This record" : $"Record '{owner}'";
        return new MissingValueError(line, owner ?? field,
            $"{whose} has no field '{field}'.{Suggest.Hint(field, record.Names)}");
    }

    /// <summary>Turns a position (counting from 1) into a 0-based index, or explains what's wrong with it.</summary>
    private static int Position(object position, int count, string what, int line)
    {
        if (position is not double d || d != Math.Floor(d))
            throw new LucodeError(line, $"A position must be a whole number, but got {TypeName(position)} {Describe(position)}.");
        if (d < 1)
            throw new LucodeError(line, $"Positions start at 1, so there is no item {Format(d)}.");
        string unit = what == "list" ? "item" : "letter";
        if (d > count)
            throw new LucodeError(line, count == 0
                ? $"The {what} is empty, so there is no {unit} {Format(d)}."
                : $"The {what} only has {count} {unit}{(count == 1 ? "" : "s")}, so there is no {unit} {Format(d)}.");
        return (int)d - 1;
    }

    /// <summary>Like <see cref="Position"/>, but for putting an item in: one past the last is allowed, because that is the end of the list.</summary>
    private static int InsertPosition(object position, int count, int line)
    {
        if (position is not double d || d != Math.Floor(d))
            throw new LucodeError(line, $"A position must be a whole number, but got {TypeName(position)} {Describe(position)}.");
        if (d < 1)
            throw new LucodeError(line, $"Positions start at 1, so nothing can go at {Format(d)}.");
        if (d > count + 1)
            throw new LucodeError(line, count == 0
                ? $"The list is empty, so the only place to insert is position 1, but got {Format(d)}."
                : $"The list has {count} item{(count == 1 ? "" : "s")}, so an item can go at positions 1 to {count + 1}, but got {Format(d)}.");
        return (int)d - 1;
    }

    // ----- 'why' -----

    /// <summary>"name is value", plus ", because ..." naming the inputs that decided a rule.</summary>
    /// <param name="prefix">"h." when the question is asked of module h from outside, so its names read as h.name.</param>
    private string Explain(VariableExpr target, string prefix = "")
    {
        var value = Evaluate(target); // also reports unknown names and rule loops
        string text = $"{prefix}{target.Name} is {Show(value)}";
        if (_locals is not null && _locals.ContainsKey(target.Name))
            return text;
        if (_variables.ContainsKey(target.Name) || !_rules.TryGetValue(target.Name, out var lines))
            return text;

        // The rule was worked out once above, with its output. Looking for the reasons works it out again,
        // so that pass is silent, and (like every rule) sees only the top-level values, never a command's locals.
        var savedOutput = _output;
        var savedLocals = _locals;
        SetOutput(TextWriter.Null); // modules loaded here stay quiet too
        _locals = null;
        try
        {
            return text + ExplainBecause(lines, prefix);
        }
        finally
        {
            SetOutput(savedOutput);
            _locals = savedLocals;
        }
    }

    /// <summary>The ", because ..." part of a 'why' answer ("" when no input decided it).</summary>
    private string ExplainBecause(List<RuleStmt> lines, string prefix)
    {

        if (lines.Count > 1)
        {
            var winner = Winner(lines);
            if (winner is not null)
                return $"{Because(winner, prefix)} (rule on {SourceMap.Where(winner.Line)})";

            var reasons = lines.Select(line => $"{SourceMap.Where(line.Line)}{Because(line, prefix, ": ")}");
            return $", because none of its {lines.Count} rules held ({string.Join("; ", reasons)})";
        }

        var deciders = new List<(string Name, object Value)>();
        Collect(lines[0].Value, deciders);
        return deciders.Count == 0
            ? ""
            : $", because {string.Join(" and ", deciders.Select(d => $"{prefix}{d.Name} is {Show(d.Value)}"))}";
    }

    /// <summary>The ", because x is 1 and y is 2" part for one rule line (its opening word can be changed).</summary>
    private string Because(RuleStmt line, string prefix, string opening = ", because ")
    {
        var deciders = new List<(string Name, object Value)>();
        try
        {
            Collect(line.Value, deciders);
        }
        catch (MissingValueError missing)
        {
            return $"{opening}{prefix}{missing.Name} has no value yet";
        }
        return deciders.Count == 0
            ? ""
            : opening + string.Join(" and ", deciders.Select(d => $"{prefix}{d.Name} is {Show(d.Value)}"));
    }

    /// <summary>The first line of a same-name rule that isn't false and can be worked out, or null if none.</summary>
    private RuleStmt? Winner(List<RuleStmt> lines)
    {
        foreach (var line in lines)
        {
            try
            {
                if (Evaluate(line.Value) is not false) return line;
            }
            catch (MissingValueError)
            {
                // Not worked out yet: the next line may still do it.
            }
        }
        return null;
    }

    /// <summary>
    /// Gathers the plain variables that decided an expression's value. Rules are looked through,
    /// and 'and' / 'or' only count the side that settled the answer: with 'and', the first side
    /// that was false; with 'or', the first side that was true; both sides when neither could.
    /// </summary>
    private void Collect(Expr expr, List<(string Name, object Value)> found)
    {
        switch (expr)
        {
            case VariableExpr variable:
                if (_variables.TryGetValue(variable.Name, out var value))
                {
                    if (!found.Any(f => f.Name == variable.Name))
                        found.Add((variable.Name, value));
                }
                else if (_rules.TryGetValue(variable.Name, out var lines))
                {
                    // With several lines only the one that won (or, if none did, every line) explains the value.
                    var used = lines.Count == 1 ? lines : Winner(lines) is { } won ? new List<RuleStmt> { won } : lines;
                    foreach (var line in used)
                    {
                        try
                        {
                            Collect(line.Value, found);
                        }
                        catch (MissingValueError)
                        {
                            // A line that couldn't be worked out has nothing to add.
                        }
                    }
                }
                break;

            case UnaryExpr unary:
                Collect(unary.Operand, found);
                break;

            case BinaryExpr binary:
                Collect(binary.Left, found);
                Collect(binary.Right, found);
                break;

            case ListExpr list:
                foreach (var item in list.Items)
                    Collect(item, found);
                break;

            case RecordExpr record:
                foreach (var field in record.Fields)
                    Collect(field.Value, found);
                break;

            case FieldExpr field:
                Collect(field.Source, found);
                break;

            case ItemExpr item:
                Collect(item.Position, found);
                Collect(item.Source, found);
                break;

            case CountExpr count:
                Collect(count.Source, found);
                break;

            case ModuleVarExpr member:
                // A module is one sealed unit from here: its value counts as a decider, named h.total.
                string shown = $"{member.Module}.{member.Name}";
                if (!found.Any(f => f.Name == shown))
                    found.Add((shown, Evaluate(member)));
                break;

            case BuiltinExpr word:
                foreach (var arg in word.Args)
                    Collect(arg, found);
                break;

            case LogicalExpr logical:
                // Same order as EvaluateLogical, so we never look at a side that was skipped.
                bool settles = logical.Operator.Type == TokenType.Or; // the value that ends it early
                if (Evaluate(logical.Left) is bool leftValue && leftValue == settles)
                    Collect(logical.Left, found);
                else if (Evaluate(logical.Right) is bool rightValue && rightValue == settles)
                    Collect(logical.Right, found);
                else
                {
                    Collect(logical.Left, found);
                    Collect(logical.Right, found);
                }
                break;
        }
    }

    // Inside a list or another record a record gets brackets, so where it ends is clear.
    private static string Show(object value) => value switch
    {
        string s => $"\"{s}\"",
        RecordValue { Count: > 0 } record => $"({Format(record)})",
        _ => Format(value),
    };

    // ----- 'when' -----

    /// <summary>
    /// Runs after every assignment. First every 'when' looks at the same moment, then the ones
    /// that went from false to true run, in the order they were declared. Looking first means
    /// one block changing a value can't hide that change from a 'when' declared after it.
    /// </summary>
    private void CheckWatchers()
    {
        var rising = new List<Watcher>();
        foreach (var watcher in _watchers)
        {
            bool isTrue;
            try
            {
                isTrue = Test(watcher);
            }
            catch (LucodeError)
            {
                _watchers.Remove(watcher);
                throw;
            }
            if (isTrue && !watcher.WasTrue)
                rising.Add(watcher);
            watcher.WasTrue = isTrue; // updated before running, so a block doesn't re-fire itself
        }

        foreach (var watcher in rising)
            Fire(watcher);
    }

    /// <summary>Checks a 'when' that was just declared; until now it counted as false.</summary>
    private void Check(Watcher watcher)
    {
        watcher.WasTrue = Test(watcher);
        if (watcher.WasTrue)
            Fire(watcher);
    }

    private bool Test(Watcher watcher)
    {
        object value;
        try
        {
            value = Evaluate(watcher.When.Condition);
        }
        catch (MissingValueError missing)
        {
            // A name isn't set yet: the condition simply isn't true yet.
            watcher.Waiting = missing;
            return false;
        }

        watcher.Waiting = null;
        if (value is not bool flag)
            throw new LucodeError(watcher.When.Line,
                $"'when' needs a true/false condition, but got {TypeName(value)} {Describe(value)}.");
        return flag;
    }

    private void Fire(Watcher watcher)
    {
        if (_firing.Count >= MaxWhenDepth)
        {
            int start = _firing.LastIndexOf(watcher);
            string chain = start < 0
                ? ""
                : ": " + string.Join(" -> ",
                    _firing.Skip(start).Append(watcher).Select(w => SourceMap.Where(w.When.Line)));
            throw new LucodeError(watcher.When.Line,
                $"'when' blocks keep setting each other off{chain}. Stopped after {MaxWhenDepth} in a row.");
        }

        _firing.Add(watcher);
        try
        {
            foreach (var statement in watcher.When.Body)
                Execute(statement);
        }
        finally
        {
            _firing.RemoveAt(_firing.Count - 1);
        }
    }

    // ----- Expressions -----

    private object Evaluate(Expr expr)
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        return EvaluateCore(expr);
    }

    private object EvaluateCore(Expr expr) => expr switch
    {
        LiteralExpr literal => literal.Value,
        VariableExpr variable => LookUp(variable),
        UnaryExpr unary => EvaluateUnary(unary),
        LogicalExpr logical => EvaluateLogical(logical),
        BinaryExpr binary => EvaluateBinary(binary),
        ListExpr list => list.Items.Select(Evaluate).ToList(),
        RecordExpr record => new RecordValue(record.Fields.Select(f => KeyValuePair.Create(f.Name, Evaluate(f.Value)))),
        FieldExpr field => EvaluateField(field),
        ItemExpr item => EvaluateItem(item),
        CountExpr count => EvaluateCount(count),
        BuiltinExpr word => EvaluateBuiltin(word),
        ModuleVarExpr member => ModuleNamed(member.Module, member.Line).ReadMember(member.Name, member.Module, member.Line),
        CallExpr call => Call(call) ?? throw new LucodeError(call.Line,
            $"'{(call.Module is null ? call.Name : $"{call.Module}.{call.Name}")}' doesn't give a value, so it can't be used as one."),
        _ => throw new InvalidOperationException($"Unknown expression {expr.GetType().Name}"),
    };

    /// <summary>Runs a command with its inputs. Returns what it gave, or null if it gave nothing.</summary>
    private object? Call(CallExpr call)
    {
        if (call.Module is not null)
            return CallInModule(call);

        if (!_commands.TryGetValue(call.Name, out var command))
            throw new LucodeError(call.Line, $"Unknown command '{call.Name}'.");
        if (_callDepth >= MaxCallDepth)
            throw new LucodeError(call.Line,
                $"'{call.Name}' called itself too deeply ({MaxCallDepth} calls in a row).");

        // Inputs are worked out by the caller, before the command's own names exist.
        var inputs = new object[command.Inputs.Count];
        for (int i = 0; i < inputs.Length; i++)
            inputs[i] = Evaluate(call.Args[i]);
        return RunCommand(command, inputs);
    }

    /// <summary>h.greet "Sam": the inputs are worked out here, in the caller's world, and handed over as plain values.</summary>
    private object? CallInModule(CallExpr call)
    {
        var module = ModuleNamed(call.Module!, call.Line);
        var inputs = new object[call.Args.Count];
        for (int i = 0; i < inputs.Length; i++)
            inputs[i] = Evaluate(call.Args[i]);
        return module.Receive(call, inputs);
    }

    /// <summary>The module's side of a call from outside: finds the command and runs it with the values it was given.</summary>
    private object? Receive(CallExpr call, object[] inputs)
    {
        if (!_commands.TryGetValue(call.Name, out var command) || command.Inputs.Count != inputs.Length)
            throw new LucodeError(call.Line, $"The module '{call.Module}' has no command '{call.Name}' that takes {inputs.Length} input(s).");
        if (_callDepth >= MaxCallDepth)
            throw new LucodeError(call.Line,
                $"'{call.Module}.{call.Name}' called itself too deeply ({MaxCallDepth} calls in a row).");
        return RunCommand(command, inputs);
    }

    /// <summary>Runs a command's body with its inputs already worked out. Returns what it gave, or null.</summary>
    private object? RunCommand(CommandStmt command, object[] inputs)
    {
        var locals = new Dictionary<string, object>();
        for (int i = 0; i < inputs.Length; i++)
            locals[command.Inputs[i]] = inputs[i];

        var saved = _locals;
        _locals = locals;
        _callDepth++;
        try
        {
            RunBlock(command.Body);
            if (!_giving) return null;
            var value = _given;
            _given = null;
            return value;
        }
        finally
        {
            _giving = false;
            _locals = saved;
            _callDepth--;
        }
    }

    private object LookUp(VariableExpr variable)
    {
        if (_locals is not null && _locals.TryGetValue(variable.Name, out var local))
            return local;

        if (_variables.TryGetValue(variable.Name, out var value))
            return value;

        if (_rules.TryGetValue(variable.Name, out var lines))
            return EvaluateRule(variable.Name, lines, variable.Line);

        var known = _variables.Keys.Concat(_rules.Keys).ToList();
        throw new MissingValueError(variable.Line, variable.Name,
            () => $"'{variable.Name}' has no value yet.{Suggest.Hint(variable.Name, known)}");
    }

    private object EvaluateRule(string name, List<RuleStmt> lines, int usedOnLine)
    {
        if (_evaluating.Contains(name))
        {
            var loop = _evaluating.SkipWhile(other => other != name).Append(name);
            throw new LucodeError(usedOnLine,
                $"Rule '{name}' depends on itself: {string.Join(" -> ", loop)}.");
        }

        if (_evaluating.Count >= 400)
            throw new LucodeError(usedOnLine, $"Rule '{name}' is the {_evaluating.Count + 1}th rule in a chain of rules that depend on each other. That is too deep.");

        _evaluating.Add(name);
        var savedLocals = _locals;
        _locals = null; // a rule always looks at the top-level values, never a command's own
        try
        {
            if (lines.Count == 1)
                return Evaluate(lines[0].Value);

            // Several lines, "any of them": a line that is false or can't be worked out yet passes to the next.
            bool sawFalse = false;
            MissingValueError? firstMissing = null;
            foreach (var line in lines)
            {
                try
                {
                    var value = Evaluate(line.Value);
                    if (value is false)
                    {
                        sawFalse = true;
                        continue;
                    }
                    return value;
                }
                catch (MissingValueError missing)
                {
                    firstMissing ??= missing;
                }
            }
            if (sawFalse) return false;
            throw firstMissing!;
        }
        finally
        {
            _locals = savedLocals;
            _evaluating.RemoveAt(_evaluating.Count - 1);
        }
    }

    /// <summary>
    /// "person.age": a field of a record. A list or text reads a few names of its own instead
    /// ("items.count", "name.upper", see Docs.Reads); a record's own field always comes first.
    /// </summary>
    private object EvaluateField(FieldExpr field)
    {
        var source = Evaluate(field.Source);
        switch (source)
        {
            case RecordValue record:
                return record.TryGet(field.Name, out var value)
                    ? value
                    : throw MissingField((field.Source as VariableExpr)?.Name, field.Name, record, field.Line);
            case List<object> list when ReadList(list, field.Name, field.Line) is { } fromList:
                return fromList;
            case string text when ReadText(text, field.Name, field.Line) is { } fromText:
                return fromText;
            default:
                throw NotReadable(source, field);
        }
    }

    /// <summary>items.count, items.first, items.sorted ...: what a list tells about itself, or null when it has no read by that name. Nothing changes; each read is a new value.</summary>
    private static object? ReadList(List<object> list, string name, int line)
    {
        switch (name)
        {
            case "count":
                return (double)list.Count;
            case "first":
                return list.Count > 0 ? list[0] : throw new LucodeError(line, "The list is empty, so it has no first item.");
            case "last":
                return list.Count > 0 ? list[^1] : throw new LucodeError(line, "The list is empty, so it has no last item.");
            case "reversed":
                var turned = new List<object>(list);
                turned.Reverse();
                return turned;
            case "sorted":
                return Sorted(list, false, line);
            default:
                return null;
        }
    }

    /// <summary>name.count, name.first, name.upper ...: what a text tells about itself, or null when it has no read by that name.</summary>
    private static object? ReadText(string text, string name, int line)
    {
        switch (name)
        {
            case "count":
                return (double)text.Length;
            case "first":
                return text.Length > 0 ? text[0].ToString() : throw new LucodeError(line, "The text is empty, so it has no first letter.");
            case "last":
                return text.Length > 0 ? text[^1].ToString() : throw new LucodeError(line, "The text is empty, so it has no last letter.");
            case "reversed":
                var letters = text.ToCharArray();
                Array.Reverse(letters);
                return new string(letters);
            case "upper":
                return text.ToUpperInvariant();
            case "lower":
                return text.ToLowerInvariant();
            case "trim":
                return text.Trim();
            default:
                return null;
        }
    }

    /// <summary>
    /// Why a name can't be read from this value. Only a record has fields; a list or text reads a few names of its own
    /// (see Docs.Reads), and a habit from another language (items.len, name.upper()) gets its Lucode way.
    /// </summary>
    private static LucodeError NotReadable(object source, FieldExpr field)
    {
        string head = $"Can't read '{field.Name}' of {TypeName(source)} {Describe(source)}: ";
        string? target = (field.Source as VariableExpr)?.Name;
        bool isList = source is List<object>;
        if (isList || source is string)
        {
            var names = Docs.Reads.Where(read => isList ? read.OfList : read.OfText).Select(read => read.Name).ToList();
            string extra = Docs.ReadsOf(field.Name) is { } readsOn
                ? $" '.{field.Name}' works on {readsOn}."
                : Habits.Method(field.Name, target) is { } habit ? $" Write: {habit}" : Suggest.Hint(field.Name, names);
            return new LucodeError(field.Line, $"{head}{TypeName(source)} only has {DotNames(names)}.{extra}");
        }

        string tail = Docs.ReadsOf(field.Name) is { } works
            ? $" '.{field.Name}' works on {works}."
            : Habits.Method(field.Name, target) is { } way ? $" Write: {way}" : "";
        return new LucodeError(field.Line, $"{head}only a record has fields.{tail}");
    }

    /// <summary>".count, .first and .last": names with their dots, joined the way a sentence does.</summary>
    private static string DotNames(List<string> names)
    {
        var dotted = names.Select(name => "." + name).ToList();
        return dotted.Count == 1 ? dotted[0] : string.Join(", ", dotted.Take(dotted.Count - 1)) + " and " + dotted[^1];
    }

    private object EvaluateItem(ItemExpr item)
    {
        var source = Evaluate(item.Source);
        var position = Evaluate(item.Position);
        switch (source)
        {
            case RecordValue record:
                if (position is not string fieldName)
                    throw new LucodeError(item.Line,
                        $"A record's fields are found by name, like item \"age\" of person, but got {TypeName(position)} {Describe(position)}.");
                return record.TryGet(fieldName, out var found)
                    ? found
                    : throw MissingField((item.Source as VariableExpr)?.Name, fieldName, record, item.Line);
            case List<object> list:
                return list[Position(position, list.Count, "list", item.Line)];
            case string text:
                return text[Position(position, text.Length, "text", item.Line)].ToString();
            default:
                throw new LucodeError(item.Line, $"'item ... of' needs a list, text or record, but got {TypeName(source)} {Describe(source)}.");
        }
    }

    private object EvaluateCount(CountExpr count)
    {
        var source = Evaluate(count.Source);
        return source switch
        {
            List<object> list => (double)list.Count,
            string text => (double)text.Length,
            RecordValue fields => (double)fields.Count,
            _ => throw new LucodeError(count.Line, $"'count of' needs a list, text or record, but got {TypeName(source)} {Describe(source)}."),
        };
    }

    private object EvaluateBuiltin(BuiltinExpr word)
    {
        // Every value is worked out before the word runs, left to right.
        var args = word.Args.Select(Evaluate).ToList();

        switch (word.Word)
        {
            case "upper":
                return RequireText(args[0], "upper", word.Line).ToUpperInvariant();
            case "lower":
                return RequireText(args[0], "lower", word.Line).ToLowerInvariant();

            case "trim":
                return RequireText(args[0], "trim", word.Line).Trim();

            case "find":
                string needle = RequireText(args[0], "find", word.Line);
                string haystack = RequireText(args[1], "find ... in", word.Line);
                // Position of the first match counting from 1, or 0 when it isn't there.
                return (double)(haystack.IndexOf(needle, StringComparison.Ordinal) + 1);

            case "replace":
                string oldText = RequireText(args[0], "replace", word.Line);
                string newText = RequireText(args[1], "replace ... with", word.Line);
                string inText = RequireText(args[2], "replace ... in", word.Line);
                if (oldText.Length == 0)
                    throw new LucodeError(word.Line, "'replace' needs some text to look for, but got \"\".");
                return inText.Replace(oldText, newText, StringComparison.Ordinal);

            case "number":
                if (args[0] is double) return args[0];
                string digits = RequireText(args[0], "number", word.Line);
                if (double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                    && double.IsFinite(parsed))
                    return parsed;
                throw new LucodeError(word.Line, $"Can't turn \"{digits}\" into a number.");

            case "ask":
                _output.Write(Format(args[0]) + " ");
                _output.Flush();
                return _input.ReadLine()
                    ?? throw new LucodeError(word.Line, "'ask' has no more input to read.");

            case "read":
                string path = RequireText(args[0], "read", word.Line);
                try
                {
                    return File.ReadAllText(path);
                }
                catch (FileNotFoundException)
                {
                    throw new LucodeError(word.Line, $"Can't read \"{path}\": there is no such file.");
                }
                catch (DirectoryNotFoundException)
                {
                    throw new LucodeError(word.Line, $"Can't read \"{path}\": there is no such folder.");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    throw new LucodeError(word.Line, $"Can't read \"{path}\": {e.Message}");
                }

            case "round":
                return Math.Round(RequireNumber(args[0], "round", word.Line), MidpointRounding.AwayFromZero);
            case "floor":
                return Math.Floor(RequireNumber(args[0], "floor", word.Line));
            case "ceiling":
                return Math.Ceiling(RequireNumber(args[0], "ceiling", word.Line));
            case "abs":
                return Math.Abs(RequireNumber(args[0], "abs", word.Line));
            case "sqrt":
                double root = RequireNumber(args[0], "sqrt", word.Line);
                if (root < 0)
                    throw new LucodeError(word.Line, $"Can't take the square root of {Format(root)}.");
                return Math.Sqrt(root);

            case "random":
                double sides = RequireNumber(args[0], "random", word.Line);
                if (sides < 1 || sides != Math.Floor(sides) || sides > int.MaxValue - 1)
                    throw new LucodeError(word.Line, $"'random' needs a whole number of 1 or more, but got {Format(sides)}.");
                return (double)_random.Next(1, (int)sides + 1); // 1 up to and including the number, like a die

            case "sum" or "largest" or "smallest" or "average":
                // "sum of person" is a field of a record that has one called that.
                if (args[0] is RecordValue holder)
                    return holder.TryGet(word.Word, out var field)
                        ? field
                        : throw MissingField((word.Args[0] as VariableExpr)?.Name, word.Word, holder, word.Line);
                var numbers = Numbers(args[0], word.Word, word.Line);
                if (word.Word == "sum") return numbers.Sum();
                if (numbers.Count == 0)
                    throw new LucodeError(word.Line, $"Can't find the {word.Word} of an empty list.");
                return word.Word switch
                {
                    "largest" => numbers.Max(),
                    "smallest" => numbers.Min(),
                    _ => numbers.Average(),
                };

            case "exists":
                return File.Exists(RequireText(args[0], "exists", word.Line));

            case "lines":
                string whole = RequireText(args[0], "lines", word.Line).Replace("\r\n", "\n").TrimEnd('\n');
                return whole.Length == 0
                    ? new List<object>()
                    : whole.Split('\n').Select(piece => (object)piece).ToList();

            case "split":
                string text = RequireText(args[0], "split", word.Line);
                string separator = RequireText(args[1], "split ... by", word.Line);
                // An empty separator splits into single letters.
                var pieces = separator.Length == 0
                    ? text.Select(c => c.ToString())
                    : text.Split(separator, StringSplitOptions.None);
                return pieces.Select(piece => (object)piece).ToList();

            case "join":
                if (args[0] is not List<object> items)
                    throw new LucodeError(word.Line,
                        $"'join' needs a list, but got {TypeName(args[0])} {Describe(args[0])}.");
                string glue = RequireText(args[1], "join ... with", word.Line);
                return string.Join(glue, items.Select(Format));

            default:
                throw new InvalidOperationException($"Unknown word {word.Word}");
        }
    }

    private static double RequireNumber(object value, string word, int line) =>
        value is double number
            ? number
            : throw new LucodeError(line, $"'{word}' needs a number, but got {TypeName(value)} {Describe(value)}.");

    private static List<double> Numbers(object value, string word, int line)
    {
        if (value is not List<object> items)
            throw new LucodeError(line, $"'{word} of' needs a list of numbers, but got {TypeName(value)} {Describe(value)}.");
        var numbers = new List<double>();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is not double number)
                throw new LucodeError(line,
                    $"'{word} of' needs a list of numbers, but item {i + 1} is {TypeName(items[i])} {Describe(items[i])}.");
            numbers.Add(number);
        }
        return numbers;
    }

    private static string RequireText(object value, string word, int line) =>
        value as string
            ?? throw new LucodeError(line, $"'{word}' needs text, but got {TypeName(value)} {Describe(value)}.");

    /// <summary>A sorted copy of a list: all numbers (smallest first) or all text (A to Z, ignoring case).</summary>
    private static List<object> Sorted(List<object> list, bool descending, int line)
    {
        if (list.All(item => item is double))
            return (descending ? list.OrderByDescending(item => (double)item) : list.OrderBy(item => (double)item)).ToList();
        if (list.All(item => item is string))
            return (descending
                ? list.OrderByDescending(item => (string)item, StringComparer.OrdinalIgnoreCase)
                : list.OrderBy(item => (string)item, StringComparer.OrdinalIgnoreCase)).ToList();

        var first = list.First(); // the list isn't empty here: an empty list is all numbers
        var odd = list.FirstOrDefault(item => item.GetType() != first.GetType());
        throw new LucodeError(line, odd is null
            ? $"Can only sort a list of numbers or text, but this one holds {TypeName(first)} {Describe(first)}."
            : $"Can only sort a list of all numbers or all text, but this one has {TypeName(first)} and {TypeName(odd)}.");
    }

    private object EvaluateUnary(UnaryExpr unary)
    {
        var operand = Evaluate(unary.Operand);

        return unary.Operator.Type switch
        {
            TokenType.Minus when operand is double number => -number,
            TokenType.Minus => throw new LucodeError(unary.Line,
                $"Can't make {TypeName(operand)} negative."),
            TokenType.Not when operand is bool flag => !flag,
            TokenType.Not => throw new LucodeError(unary.Line,
                $"'not' needs true or false, but got {TypeName(operand)} {Describe(operand)}."),
            _ => throw new InvalidOperationException($"Unknown unary operator {unary.Operator.Text}"),
        };
    }

    private object EvaluateLogical(LogicalExpr logical)
    {
        string word = logical.Operator.Text.ToLowerInvariant();
        bool left = RequireBool(Evaluate(logical.Left), word, logical.Line);

        // Short-circuit: skip the right side when the answer is already known.
        if (logical.Operator.Type == TokenType.Or && left) return true;
        if (logical.Operator.Type == TokenType.And && !left) return false;

        return RequireBool(Evaluate(logical.Right), word, logical.Line);
    }

    private object EvaluateBinary(BinaryExpr binary)
    {
        var left = Evaluate(binary.Left);
        var right = Evaluate(binary.Right);
        var op = binary.Operator;
        int line = binary.Line;

        switch (op.Type)
        {
            case TokenType.Equal:
                return AreEqual(left, right);
            case TokenType.NotEqual:
                return !AreEqual(left, right);

            case TokenType.In:
                if (right is List<object> members) return members.Any(m => AreEqual(left, m));
                if (right is RecordValue fields && left is string field) return fields.TryGet(field, out _);
                if (right is string haystack && left is string needle) return haystack.Contains(needle, StringComparison.Ordinal);
                throw new LucodeError(line, right is string
                    ? $"Can only look for text inside text, but got {TypeName(left)} {Describe(left)}."
                    : right is RecordValue
                        ? $"A record's fields are looked for by name, like \"age\" in person, but got {TypeName(left)} {Describe(left)}."
                        : $"'in' needs a list, text or record on the right, but got {TypeName(right)} {Describe(right)}.");

            case TokenType.Plus:
                if (left is double a && right is double b) return a + b;
                // Adding text joins it together: "Total: " + 5 → "Total: 5"
                if (left is string || right is string) return Format(left) + Format(right);
                throw TypeMismatch(op, left, right, line);
        }

        if (left is not double l || right is not double r)
            throw TypeMismatch(op, left, right, line);

        return op.Type switch
        {
            TokenType.Minus => l - r,
            TokenType.Star => l * r,
            TokenType.Slash => r == 0 ? throw new LucodeError(line, "Can't divide by zero.") : l / r,
            TokenType.Caret => double.IsNaN(Math.Pow(l, r))
                ? throw new LucodeError(line, $"Can't raise {Format(l)} to the power {Format(r)}.")
                : Math.Pow(l, r),
            TokenType.Percent => r == 0 ? throw new LucodeError(line, "Can't take the remainder of dividing by zero.") : l % r,
            TokenType.Less => l < r,
            TokenType.LessEqual => l <= r,
            TokenType.Greater => l > r,
            TokenType.GreaterEqual => l >= r,
            _ => throw new InvalidOperationException($"Unknown operator {op.Text}"),
        };
    }

    // ----- Helpers -----

    private static bool AreEqual(object left, object right)
    {
        // Lists and records can be nested as deeply as a program likes, so this needs the same probe as Format.
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        return AreEqualValues(left, right);
    }

    private static bool AreEqualValues(object left, object right) => (left, right) switch
    {
        (double a, double b) => a == b,
        (string a, string b) => a == b,
        (bool a, bool b) => a == b,
        (List<object> a, List<object> b) => a.Count == b.Count && a.Zip(b).All(p => AreEqual(p.First, p.Second)),
        (RecordValue a, RecordValue b) => a.Count == b.Count
            && a.Fields.All(f => b.TryGet(f.Key, out var other) && AreEqual(f.Value, other)),
        _ => false, // different kinds of values are never equal
    };

    private static bool RequireBool(object value, string word, int line) =>
        value is bool flag
            ? flag
            : throw new LucodeError(line, $"'{word}' needs true or false on both sides, but got {TypeName(value)} {Describe(value)}.");

    private static LucodeError TypeMismatch(Token op, object left, object right, int line) =>
        new(line, $"Can't use '{op.Text}' on {TypeName(left)} and {TypeName(right)}.");

    private static string TypeName(object value) => value switch
    {
        double => "a number",
        string => "text",
        bool => "true/false",
        List<object> => "a list",
        RecordValue => "a record",
        _ => "an unknown value",
    };

    private static string Describe(object value) => value is string s ? $"\"{s}\"" : $"({Format(value)})";

    public static string Format(object value)
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        return FormatValue(value);
    }

    private static string FormatValue(object value) => value switch
    {
        double d when double.IsPositiveInfinity(d) => "infinity",
        double d when double.IsNegativeInfinity(d) => "-infinity",
        // 15 significant digits hides floating-point noise: 0.1 + 0.2 prints as 0.3
        double d => d.ToString("G15", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        string s => s,
        List<object> list => list.Count == 0 ? "list" : "list " + string.Join(", ", list.Select(Show)),
        RecordValue record => record.Count == 0
            ? "record"
            : string.Join(", ", record.Fields.Select(f => $"{f.Key}: {Show(f.Value)}")),
        _ => value.ToString() ?? "",
    };
}
