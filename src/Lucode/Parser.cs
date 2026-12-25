namespace Lucode;

/// <summary>
/// Turns tokens into a tree of statements and expressions.
///
/// Grammar (lowest to highest precedence):
///   program     := statement*
///   statement   := if | when | why | repeat | while | to | give | call | print | rule | assignment
///   when        := "when" expr NEWLINE block           (top level only)
///   to          := "to" NAME NAME* NEWLINE block      (top level only)
///   give        := "give" expr NEWLINE                 (inside a 'to' block)
///   call        := NAME primary*                       (one value per input of the command)
///   repeat      := "repeat" expr "times" NEWLINE block
///   while       := "while" expr NEWLINE block
///   for         := "for" "each" NAME "in" expr NEWLINE block
///   change      := "add" expr "to" NAME | "insert" expr "at" sum "in" NAME | "remove" "item" sum "from" NAME
///               | "remove" ( "first" | "last" ) "from" NAME | "sort" NAME [ "descending" ] | "reverse" NAME
///   write       := ( "write" | "append" ) expr "to" expr
///   unset       := "remove" "field" NAME "from" NAME
///   use         := "use" TEXT [ "as" NAME ]            (top level only)
///   set         := "set" NAME "of" NAME "to" value | NAME ( "." NAME )+ "=" value
///   value       := NAME ":" expr ( "," NAME ":" expr )*     (a record)  |  expr
///   why         := "why" NAME NEWLINE
///   if          := "if" expr NEWLINE block ( "else" ( if | NEWLINE block ) )?
///   print       := "print" expr NEWLINE
///   rule        := "rule" NAME "=" expr NEWLINE
///   assignment  := NAME "=" expr NEWLINE
///   block       := INDENT statement+ DEDENT
///
///   expr        := or
///   or          := and ( "or" and )*
///   and         := not ( "and" not )*
///   not         := "not" not | comparison
///   comparison  := sum ( ( "in" | "=" | "is" | "is not" | "!=" | "<" | "<=" | ">" | ">=" ) sum )?
///   sum         := product ( ( "+" | "-" ) product )*
///   product     := unary ( ( "*" | "/" | "%" ) unary )*
///   unary       := "-" unary | power
///   power       := primary ( "^" unary )?
///   primary     := NUMBER | TEXT | "true" | "false" | NAME | "(" expr ")"
///               | "list" ( expr ( "," expr )* )? | "record" ( NAME ":" expr ( "," NAME ":" expr )* )?
///               | NAME "of" primary | primary ( "." NAME )*      (a record's field; a list or text reads count, first, upper ...)
///               | NAME "." NAME primary* | NAME "." NAME      (a module loaded with "as": its command, or its variable)
///               | "list" ( expr ( "," expr )* )? | "item" sum "of" primary | "count" "of" primary
///               | ( "upper" | "lower" | "number" | "ask" | "read" | "round" | "floor" | "ceiling" | "abs" | "sqrt" | "random" ) unary
///               | ( "sum" | "largest" | "smallest" | "average" ) "of" primary
///               | "split" unary "by" unary | "join" unary "with" unary
///               | "find" unary "in" unary | "replace" unary "with" unary "in" unary | "trim" unary
/// </summary>
public sealed class Parser
{
    // "sum of scores", "largest of scores": read like "count of scores".
    private static readonly string[] MathOf = { "sum", "largest", "smallest", "average" };

    private static readonly string[] Commands = { "print", "if", "else", "rule", "when", "why", "repeat", "while", "to", "give", "for", "add", "remove", "sort", "write", "append", "set", "use", "reverse", "insert" };

    // Words that work on values. Each is only special when a value follows, so they still work as names.
    // The second part is the little word between the two values, if there are two.
    private static readonly Dictionary<string, (string[] Between, string Example)> Builtins =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["upper"] = (Array.Empty<string>(), "upper name"),
            ["lower"] = (Array.Empty<string>(), "lower name"),
            ["trim"] = (Array.Empty<string>(), "trim name"),
            ["number"] = (Array.Empty<string>(), "number text"),
            ["ask"] = (Array.Empty<string>(), "ask \"Name?\""),
            ["read"] = (Array.Empty<string>(), "read \"notes.txt\""),
            ["exists"] = (Array.Empty<string>(), "exists \"notes.txt\""),
            ["lines"] = (Array.Empty<string>(), "lines read \"notes.txt\""),
            ["round"] = (Array.Empty<string>(), "round 2.5"),
            ["floor"] = (Array.Empty<string>(), "floor 2.5"),
            ["ceiling"] = (Array.Empty<string>(), "ceiling 2.5"),
            ["abs"] = (Array.Empty<string>(), "abs (0 - 3)"),
            ["sqrt"] = (Array.Empty<string>(), "sqrt 16"),
            ["random"] = (Array.Empty<string>(), "random 6"),
            ["split"] = (new[] { "by" }, "split text by \",\""),
            ["join"] = (new[] { "with" }, "join items with \", \""),
            ["find"] = (new[] { "in" }, "find \"a\" in text"),
            ["replace"] = (new[] { "with", "in" }, "replace \"a\" with \"b\" in text"),
        };

    private readonly List<Token> _tokens;
    private int _pos;
    private int _blockDepth; // 0 = top level of the file
    private bool _inCommand;  // true while reading the body of a 'to' block

    // The names known so far: commands (name -> number of inputs, so a call knows how many values to read)
    // and the modules given a name by 'use ... as'.
    private readonly ParseScope _scope;
    private readonly Dictionary<string, int> _commands;

    private readonly ModuleLoader? _modules;
    private readonly string _key; // which file these tokens are from, for 'use' to find files next to it

    /// <param name="scope">The names known from earlier input; the REPL passes the same one each time.</param>
    /// <param name="modules">Reads the files named by 'use'; without it a 'use' line loads nothing.</param>
    public Parser(List<Token> tokens, ParseScope? scope = null, ModuleLoader? modules = null, string key = "")
    {
        _tokens = tokens;
        _scope = scope ?? new ParseScope();
        _commands = _scope.Commands;
        _modules = modules;
        _key = key;
        _scope.Loaded.Add(key); // a file can't be included into itself
    }

    private List<LucodeError>? _errors;

    /// <summary>Like <see cref="Parse"/>, but a bad statement is recorded in <paramref name="errors"/> and skipped, so one run finds every error (for editors).</summary>
    public List<Stmt> ParseAll(List<LucodeError> errors)
    {
        _errors = errors;
        var statements = new List<Stmt>();
        _modules?.Enter(_key);
        try
        {
            while (!Check(TokenType.Eof))
                if (Recover() is { } statement)
                    statements.Add(statement);
        }
        finally
        {
            _modules?.Leave();
        }
        return statements;
    }

    /// <summary>One statement; in recovering mode an error is noted and the rest of that statement skipped (null is returned).</summary>
    private Stmt? Recover()
    {
        try
        {
            return Statement();
        }
        catch (LucodeError error) when (_errors is not null)
        {
            _errors.Add(error);
            Skip();
            return null;
        }
    }

    /// <summary>Skips the rest of the bad line, and the indented block under it, if there is one.</summary>
    private void Skip()
    {
        int start = _pos;
        if (Check(TokenType.Indent))
        {
            SkipBlock();
            return;
        }
        while (!CheckAny(TokenType.Newline, TokenType.Dedent, TokenType.Eof))
            Advance();
        if (Match(TokenType.Newline) && Check(TokenType.Indent))
            SkipBlock();
        if (_pos == start && !Check(TokenType.Eof))
            Advance(); // always move on, so a stray token can't loop forever
    }

    private void SkipBlock()
    {
        int depth = 0;
        do
        {
            if (Check(TokenType.Indent)) depth++;
            else if (Check(TokenType.Dedent)) depth--;
            Advance();
        }
        while (depth > 0 && !Check(TokenType.Eof));
    }

    public List<Stmt> Parse()
    {
        var statements = new List<Stmt>();
        _modules?.Enter(_key);
        try
        {
            while (!Check(TokenType.Eof))
                statements.Add(Statement());
        }
        finally
        {
            _modules?.Leave();
        }
        return statements;
    }

    // ----- Statements -----

    private Stmt Statement()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        var token = Peek();

        switch (token.Type)
        {
            case TokenType.If:
                return IfStatement();
            case TokenType.Print:
                return PrintStatement();
            case TokenType.Rule:
                return RuleStatement();
            case TokenType.When:
                return WhenStatement();
            case TokenType.To:
                return CommandStatement();
            case TokenType.Give:
                return GiveStatement();
            case TokenType.Repeat:
                return RepeatStatement();
            case TokenType.While:
                return WhileStatement();
            case TokenType.Why:
                return WhyStatement();
            case TokenType.For:
                return ForEachStatement();
            case TokenType.Identifier:
                return Assignment();
            case TokenType.Else:
                throw Error(token, "'else' must come right after an 'if' block.");
            case TokenType.Indent:
                throw Error(token, "This line is indented, but there's no 'if' or 'when' above it to belong to.");
            default:
                throw Error(token, $"A line can't start with {token.Describe()}.");
        }
    }

    private Stmt IfStatement()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        var ifToken = Advance();
        var condition = Expression();
        EndOfLine("the 'if' condition");
        var thenBlock = Block("if");

        List<Stmt>? elseBlock = null;
        if (Match(TokenType.Else))
        {
            if (Check(TokenType.If))
            {
                // "else if" — treat it as an else block containing one if.
                elseBlock = new List<Stmt> { IfStatement() };
            }
            else
            {
                EndOfLine("'else'");
                elseBlock = Block("else");
            }
        }

        return new IfStmt(condition, thenBlock, elseBlock, ifToken.Line);
    }

    private Stmt WhenStatement()
    {
        var whenToken = Advance();
        if (_blockDepth > 0)
            throw Error(whenToken, "'when' must be at the top level of the file, not inside another block.");
        if (Check(TokenType.Newline))
            throw Error(whenToken, "'when' needs a condition, like: when can_enter");

        var condition = Expression();
        EndOfLine("the 'when' condition");
        var body = Block("when");

        if (Check(TokenType.Else))
            throw Error(Peek(), "'when' can't have an 'else'. Write a second 'when' with the opposite condition.");

        return new WhenStmt(condition, body, whenToken.Line);
    }

    private Stmt CommandStatement()
    {
        var toToken = Advance();
        if (_blockDepth > 0)
            throw Error(toToken, "'to' must be at the top level of the file, not inside another block.");
        if (!Check(TokenType.Identifier))
            throw Error(Peek(), "'to' needs a name, like: to add a b");
        var name = Advance();
        NoModuleName(name, "a command");
        if (Check(TokenType.LeftParen))
            // to greet(first, last): brackets and commas around the inputs are a habit from other languages.
            // (Not Error(): that would take 'greet(' for a call of some other language's function.)
            throw new LucodeError(name.Line, Habits.Inputs("to " + (Spaced(_pos - 1) ?? $"{name.Text} a b")));

        var inputs = new List<string>();
        while (Check(TokenType.Identifier))
        {
            var input = Advance();
            NoModuleName(input, "an input of a command");
            if (inputs.Contains(input.Text))
                throw Error(input, $"'{name.Text}' already has an input called '{input.Text}'.");
            inputs.Add(input.Text);
        }
        EndOfLine($"the inputs of '{name.Text}'");

        if (_commands.ContainsKey(name.Text))
            throw Error(name, $"Command '{name.Text}' is already defined.");
        // Registered before the body is read, so a command can call itself.
        _commands[name.Text] = inputs.Count;

        _inCommand = true;
        List<Stmt> body;
        try
        {
            body = Block("to");
        }
        catch (LucodeError)
        {
            // A command that did not parse must not stay defined (the prompt keeps this table between lines).
            _commands.Remove(name.Text);
            throw;
        }
        finally
        {
            _inCommand = false;
        }
        return new CommandStmt(name.Text, inputs, body, toToken.Line);
    }

    private Stmt GiveStatement()
    {
        var giveToken = Advance();
        if (!_inCommand)
            throw Error(giveToken, "'give' can only be used inside a command (a block that starts with 'to').");
        if (Check(TokenType.Newline))
            throw Error(giveToken, "'give' needs a value, like: give a + b");

        var value = ValueOrRecord();
        EndOfLine("the 'give' value");
        return new GiveStmt(value, giveToken.Line);
    }

    private Stmt RepeatStatement()
    {
        var repeatToken = Advance();
        if (Check(TokenType.Newline))
            throw Error(repeatToken, "'repeat' needs a count, like: repeat 3 times");

        var count = Before("times", Expression);
        // "times" is only special here, so it stays usable as a variable name elsewhere.
        if (!(Check(TokenType.Identifier) && Peek().Text.Equals("times", StringComparison.OrdinalIgnoreCase)))
            throw Error(Peek(), "Expected 'times' after the repeat count, like: repeat 3 times");
        Advance();
        EndOfLine("'times'");
        var body = Block("repeat");
        return new RepeatStmt(count, body, repeatToken.Line);
    }

    private Stmt WhileStatement()
    {
        var whileToken = Advance();
        if (Check(TokenType.Newline))
            throw Error(whileToken, "'while' needs a condition, like: while count < 10");

        var condition = Expression();
        EndOfLine("the 'while' condition");
        var body = Block("while");
        return new WhileStmt(condition, body, whileToken.Line);
    }

    private Stmt ForEachStatement()
    {
        var forToken = Advance();
        if (!IsWord("each"))
        {
            // for x in items (Python, JavaScript): Lucode says 'for each'
            if (Check(TokenType.Identifier) && PeekAt(1) is { Type: TokenType.Identifier } inWord
                && inWord.Text.Equals("in", StringComparison.OrdinalIgnoreCase))
            {
                var listToken = PeekAt(2); // (not 'source': that name is used further down this method)
                if (listToken.Type == TokenType.Identifier && listToken.Text.Equals("range", StringComparison.OrdinalIgnoreCase))
                    throw Error(Peek(), $"Lucode counts with: repeat 10 times. To go through a list, write: for each {Peek().Text} in items");
                string things = listToken.Type == TokenType.Identifier
                                && PeekAt(3).Type is (TokenType.Newline or TokenType.Colon or TokenType.Eof)
                    ? listToken.Text
                    : "things";
                throw Error(Peek(), $"Lucode writes 'for each', like: for each {Peek().Text} in {things}");
            }
            throw Error(Peek(), "Expected 'each' after 'for', like: for each item in things");
        }
        Advance();
        if (!Check(TokenType.Identifier))
            throw Error(Peek(), "'for each' needs a name for each item, like: for each item in things");
        var name = Advance();
        NoModuleName(name, "the name of a loop's item");
        if (!IsWord("in"))
            throw Error(Peek(), $"Expected 'in' after 'for each {name.Text}', like: for each {name.Text} in things");
        Advance();
        if (Check(TokenType.Newline))
            throw Error(forToken, "'for each' needs a list to go through, like: for each item in things");
        var source = Expression();
        EndOfLine("the 'for each' list");
        var body = Block("for each");
        return new ForEachStmt(name.Text, source, body, forToken.Line);
    }

    /// <summary>
    /// "add value to scores" / "insert value at 2 in scores" / "remove item 2 from scores" / "remove last from scores" /
    /// "sort scores" / "reverse scores". Reads from the first word.
    /// </summary>
    private Stmt ListChange()
    {
        var word = Advance();
        if (word.Text.Equals("sort", StringComparison.OrdinalIgnoreCase))
        {
            var sorted = ListName("sort");
            bool descending = IsWord("descending");
            if (descending) Advance();
            EndOfLine("the 'sort' line");
            return new SortStmt(sorted, descending, word.Line);
        }

        if (word.Text.Equals("reverse", StringComparison.OrdinalIgnoreCase))
        {
            var turnedTarget = ListName("reverse");
            EndOfLine("the 'reverse' line");
            return new ReverseStmt(turnedTarget, word.Line);
        }

        if (word.Text.Equals("insert", StringComparison.OrdinalIgnoreCase))
        {
            if (Check(TokenType.Newline))
                throw Error(word, "'insert' needs a value, a position and a list, like: insert 5 at 2 in scores");
            var insertValue = Before("at", ValueOrRecord);
            if (!IsWord("at"))
                throw Error(Peek(), "Expected 'at' after the value, like: insert 5 at 2 in scores");
            Advance();
            var insertAt = Sum(); // (not a whole expression, which would take the 'in' for a comparison)
            if (!IsWord("in"))
                throw Error(Peek(), "Expected 'in' after the position, like: insert 5 at 2 in scores");
            Advance();
            var insertTarget = ListName("insert");
            EndOfLine("the 'insert' line");
            return new InsertStmt(insertValue, insertAt, insertTarget, word.Line);
        }

        if (word.Text.Equals("add", StringComparison.OrdinalIgnoreCase))
        {
            if (Check(TokenType.Newline))
                throw Error(word, "'add' needs a value and a list, like: add 5 to scores");
            var value = ValueOrRecord();
            if (!Match(TokenType.To))
                throw Error(Peek(), "Expected 'to' after the value, like: add 5 to scores");
            var target = ListName("add");
            EndOfLine("the 'add' line");
            return new AddStmt(value, target, word.Line);
        }

        if (IsWord("field"))
        {
            Advance();
            if (!Check(TokenType.Identifier))
                throw Error(Peek(), "'remove field' needs a field name, like: remove field age from person");
            var fieldName = Advance();
            if (!IsWord("from"))
                throw Error(Peek(), $"Expected 'from' after '{fieldName.Text}', like: remove field {fieldName.Text} from person");
            Advance();
            if (!Check(TokenType.Identifier))
                throw Error(Peek(), "'remove field ... from' needs the name of a record, like: remove field age from person");
            var holder = Advance();
            NotChangeable(holder);
            EndOfLine("the 'remove' line");
            return new RemoveFieldStmt(fieldName.Text, holder.Text, word.Line);
        }

        if (IsWord("first") || IsWord("last"))
        {
            // remove first from scores / remove last from scores
            var endWord = Advance();
            string which = endWord.Text.ToLowerInvariant();
            if (!IsWord("from"))
                throw Error(Peek(), $"Expected 'from' after '{endWord.Text}', like: remove {which} from scores");
            Advance();
            var endTarget = ListName("remove");
            EndOfLine("the 'remove' line");
            return new RemoveEndStmt(endTarget, which == "last", word.Line);
        }

        if (!IsWord("item"))
            throw Error(Peek(), "'remove' needs an item or a field, like: remove item 2 from scores, remove last from scores or remove field age from person");
        Advance();
        var position = Before("from", Sum);
        if (!IsWord("from"))
            throw Error(Peek(), "Expected 'from' after the position, like: remove item 2 from scores");
        Advance();
        var name = ListName("remove");
        EndOfLine("the 'remove' line");
        return new RemoveStmt(position, name, word.Line);
    }

    private string ListName(string after)
    {
        if (!Check(TokenType.Identifier))
            throw Error(Peek(), $"'{after}' needs the name of a list at the end.");
        var name = Advance();
        NotChangeable(name);
        return name.Text;
    }

    /// <summary>A module's name can't be the target of a change: its values are read-only from outside.</summary>
    private void NotChangeable(Token target)
    {
        if (_scope.Aliases.ContainsKey(target.Text))
            throw Error(target, $"'{target.Text}' names a module, and nothing inside a module can be changed from outside: its values are read-only here.");
    }

    private Stmt WhyStatement()
    {
        var whyToken = Advance();
        if (!Check(TokenType.Identifier))
            throw Error(Peek(), "'why' needs a name, like: why can_enter");
        var name = Advance();

        if (_scope.Aliases.TryGetValue(name.Text, out var module))
        {
            // why h.total: the same question, asked of a value inside the module h
            if (!Match(TokenType.Dot))
                throw Error(name, $"'{name.Text}' names a module, so 'why' needs a name inside it, like: why {name.Text}.total");
            if (!Check(TokenType.Identifier))
                throw Error(Peek(), $"Expected a name after '{name.Text}.', like: why {name.Text}.total");
            var member = Advance();
            if (module.Commands.ContainsKey(member.Text))
                throw Error(member, $"'{name.Text}.{member.Text}' is a command, not a value, so 'why' can't explain it.");
            EndOfLine($"'why {name.Text}.{member.Text}'");
            return new WhyStmt(new VariableExpr(member.Text, member.Line), whyToken.Line, name.Text);
        }

        EndOfLine($"'why {name.Text}'");
        return new WhyStmt(new VariableExpr(name.Text, name.Line), whyToken.Line);
    }

    private Stmt PrintStatement()
    {
        var printToken = Advance();
        if (Check(TokenType.Newline))
            throw Error(printToken, "'print' needs something to print, like: print \"hello\"");

        var value = ValueOrRecord();
        EndOfLine("the 'print' value");
        return new PrintStmt(value, printToken.Line);
    }

    private Stmt RuleStatement()
    {
        var ruleToken = Advance();
        if (_blockDepth > 0)
            throw Error(ruleToken, "'rule' must be at the top level of the file, not inside another block.");

        if (!Check(TokenType.Identifier))
            throw Error(Peek(), $"'rule' needs a name, like: rule can_enter = has_key and is_owner");
        var name = Advance();
        NoModuleName(name, "a rule");

        if (!Match(TokenType.Equal))
            throw Error(Peek(), $"Expected '=' after 'rule {name.Text}', like: rule {name.Text} = ...");
        if (Check(TokenType.Newline))
            throw Error(name, $"Rule '{name.Text}' needs a formula after the '='.");

        int first = _pos;
        var value = ValueOrRecord();
        // The formula's tokens as text, so the interpreter can tell two identical rule lines apart from different ones.
        string signature = string.Join(" ", _tokens.Skip(first).Take(_pos - first).Select(t => $"{t.Type}:{t.Text}"));
        EndOfLine($"rule '{name.Text}'");
        return new RuleStmt(name.Text, value, ruleToken.Line, signature);
    }

    private Stmt Assignment()
    {
        var name = Advance();

        if (_scope.Aliases.ContainsKey(name.Text))
        {
            // h.greet "Sam" (a module's command as a line of its own). Nothing in a module can be assigned from outside.
            if (Check(TokenType.Equal))
                throw Error(name, $"'{name.Text}' names a module, so it can't be assigned a value.");
            _pos--; // read it again as module.name
            var moduleCall = Primary();
            if (Check(TokenType.Equal))
                throw Error(name, $"Can't change anything inside the module '{name.Text}' from outside: its values are read-only here.");
            return CallLine(moduleCall, name, $"the call to '{name.Text}'");
        }

        if (_commands.ContainsKey(name.Text))
        {
            if (Check(TokenType.Equal))
                throw Error(name, $"'{name.Text}' is a command, so it can't be assigned a value.");
            _pos--; // read it again as a call
            return CallLine(Primary(), name, $"the call to '{name.Text}'");
        }

        if (Check(TokenType.Dot))
        {
            // person.age = 31, person.address.city = "Oslo"
            var path = new List<string>();
            while (Match(TokenType.Dot))
            {
                if (!Check(TokenType.Identifier))
                    throw Error(Peek(), $"Expected a field name after '.', like: {name.Text}.age = 31");
                path.Add(Advance().Text);
            }
            string shown = $"{name.Text}.{string.Join(".", path)}";
            if (!Match(TokenType.Equal))
            {
                // items.count or name.upper as a line of its own: a value, which does nothing there
                if (EndsLine(_pos) && path.All(Docs.IsRead))
                {
                    string instead = path.Count == 1 && path[0] == "reversed" ? $" To reverse the list itself, write: reverse {name.Text}"
                        : path.Count == 1 && path[0] == "sorted" ? $" To sort the list itself, write: sort {name.Text}"
                        : " To show it, start the line with 'print'.";
                    throw Error(name, $"'{shown}' is a value, so it does nothing on its own.{instead}");
                }
                // items.sort or items.clear as a line of its own: a method of another language
                if (path.Count == 1 && EndsLine(_pos) && Habits.Method(path[0], name.Text) is { } way)
                    throw Error(name, $"Lucode has no '.{path[0]}'. Write: {way}");
                throw Error(Peek(), $"Expected '=' after '{shown}', like: {shown} = 31");
            }
            if (Check(TokenType.Newline))
                throw Error(name, $"'{shown} =' needs a value after the '='.");
            var fieldValue = ValueOrRecord();
            EndOfLine($"the value of '{shown}'");
            return new SetFieldStmt(name.Text, path, fieldValue, name.Line);
        }

        if (!Check(TokenType.Equal) && name.Text.Equals("use", StringComparison.OrdinalIgnoreCase))
        {
            // use "helpers.luc"
            if (_blockDepth > 0)
                throw Error(name, "'use' must be at the top level of the file, not inside another block.");
            if (!Check(TokenType.String))
                throw Error(Peek(), "'use' needs the name of a file in quotes, like: use \"helpers.luc\"");
            var file = Advance();
            string fileName = (string)file.Value!;

            if (IsWord("as"))
            {
                // use "helpers.luc" as h
                Advance();
                if (!Check(TokenType.Identifier))
                    throw Error(Peek(), "'use ... as' needs a name for the module, like: use \"helpers.luc\" as h");
                var alias = Advance();
                CheckModuleName(alias);
                EndOfLine("the 'use' line");
                return _modules is null
                    ? new IncludeStmt(fileName, "", new List<Stmt>(), name.Line, alias.Text)
                    : _modules.IncludeAs(fileName, alias.Text, _key, _scope, name.Line);
            }

            EndOfLine("the 'use' line");
            return _modules is null
                ? new IncludeStmt(fileName, "", new List<Stmt>(), name.Line)
                : _modules.Include(fileName, _key, _scope, name.Line);
        }

        if (!Check(TokenType.Equal) && name.Text.Equals("set", StringComparison.OrdinalIgnoreCase))
        {
            // set age of person to 31
            if (!Check(TokenType.Identifier))
                throw Error(Peek(), "'set' needs a field name, like: set age of person to 31");
            var field = Advance();
            if (!IsWord("of"))
                throw Error(Peek(), $"Expected 'of' after '{field.Text}', like: set {field.Text} of person to 31");
            Advance();
            if (!Check(TokenType.Identifier))
                throw Error(Peek(), "'set ... of' needs the name of a record, like: set age of person to 31");
            var target = Advance();
            NotChangeable(target);
            if (!Match(TokenType.To))
                throw Error(Peek(), $"Expected 'to' after '{target.Text}', like: set {field.Text} of {target.Text} to 31");
            if (Check(TokenType.Newline))
                throw Error(name, "'set' needs a value after 'to', like: set age of person to 31");
            var newValue = ValueOrRecord();
            EndOfLine("the 'set' line");
            return new SetFieldStmt(target.Text, new List<string> { field.Text }, newValue, name.Line);
        }

        if (!Check(TokenType.Equal) && (name.Text.Equals("add", StringComparison.OrdinalIgnoreCase)
                                        || name.Text.Equals("remove", StringComparison.OrdinalIgnoreCase)
                                        || name.Text.Equals("sort", StringComparison.OrdinalIgnoreCase)
                                        || name.Text.Equals("reverse", StringComparison.OrdinalIgnoreCase)
                                        || name.Text.Equals("insert", StringComparison.OrdinalIgnoreCase)))
        {
            _pos--;
            return ListChange();
        }

        if (!Check(TokenType.Equal) && (name.Text.Equals("write", StringComparison.OrdinalIgnoreCase)
                                        || name.Text.Equals("append", StringComparison.OrdinalIgnoreCase)))
        {
            string verb = name.Text.ToLowerInvariant();
            if (Check(TokenType.Newline))
                throw Error(name, $"'{verb}' needs text and a file, like: {verb} \"hello\" to \"notes.txt\"");
            var content = Expression();
            if (!Match(TokenType.To))
                throw Error(Peek(), $"Expected 'to' after the text, like: {verb} \"hello\" to \"notes.txt\"");
            if (Check(TokenType.Newline))
                throw Error(Peek(), $"'{verb} ... to' needs a file name, like: {verb} \"hello\" to \"notes.txt\"");
            var path = Expression();
            EndOfLine($"the '{verb}' line");
            return new WriteStmt(content, path, name.Line, verb == "append");
        }

        if (!Match(TokenType.Equal))
        {
            // x += 1, elif, def, return ...: habits from other languages get the Lucode way to write them.
            if ((CompoundHabit(name) ?? Habits.Word(name.Text, LineAfter(_pos), Spaced(_pos))) is { } habit)
                throw Error(name, habit);
            if (Check(TokenType.Comma) && PeekAt(1).Type == TokenType.Identifier && PeekAt(2).Type is (TokenType.Equal or TokenType.Comma))
                // a, b = 1, 2
                throw Error(name, $"Lucode sets one name at a time, each on its own line, like: {name.Text} = 1");
            string hint = Suggest.Hint(name.Text, Commands);
            throw Error(name, $"Unknown command '{name.Text}'.{hint}");
        }

        if (Check(TokenType.Newline))
            throw Error(name, $"'{name.Text} =' needs a value after the '='.");

        var value = ValueOrRecord();
        EndOfLine($"the value of '{name.Text}'");
        return new AssignStmt(name.Text, value, name.Line);
    }

    /// <summary>A call used as a line of its own. Anything else (a plain value, a field of what a call gives) would do nothing, so it is an error.</summary>
    private Stmt CallLine(Expr call, Token start, string after)
    {
        if (call is not CallExpr)
            throw Error(start, "This line is a value, not a command, so it does nothing on its own. To show it, start the line with 'print'.");
        EndOfLine(after);
        return new ExprStmt(call, start.Line);
    }

    // Words with a meaning of their own, which can't be used as a module's name.
    private static readonly string[] ContextWords =
        { "count", "item", "of", "in", "each", "times", "from", "by", "with", "descending", "as", "is", "field" };

    /// <summary>Checks the name after 'use ... as': a plain name that nothing else in this scope already uses.</summary>
    private void CheckModuleName(Token alias)
    {
        string text = alias.Text;
        if (Builtins.ContainsKey(text) || MathOf.Contains(text, StringComparer.OrdinalIgnoreCase)
            || Commands.Contains(text, StringComparer.OrdinalIgnoreCase) || ContextWords.Contains(text, StringComparer.OrdinalIgnoreCase))
            throw Error(alias, $"'{text}' is a word Lucode already uses, so it can't name a module.");
        if (_commands.ContainsKey(text))
            throw Error(alias, $"'{text}' is already a command, so it can't also name a module.");
        if (_scope.Aliases.ContainsKey(text))
            throw Error(alias, $"'{text}' already names a module.");
    }

    /// <summary>A name that already stands for a module can't also be something else, or 'h.total' would be ambiguous.</summary>
    private void NoModuleName(Token name, string what)
    {
        if (_scope.Aliases.ContainsKey(name.Text))
            throw Error(name, $"'{name.Text}' names a module, so it can't also be {what}.");
    }

    private List<Stmt> Block(string owner)
    {
        if (!Match(TokenType.Indent))
            throw Error(Peek(), $"Expected an indented block after '{owner}'.");

        var statements = new List<Stmt>();
        _blockDepth++;
        while (!Check(TokenType.Dedent) && !Check(TokenType.Eof))
            if (Recover() is { } statement)
                statements.Add(statement);
        _blockDepth--;

        Match(TokenType.Dedent);
        return statements;
    }

    private void EndOfLine(string after)
    {
        if (Match(TokenType.Newline)) return;
        if (Check(TokenType.Comma))
            // print "a", "b" or greet "Sam", 30: commas between values are a habit from other languages
            throw Error(Peek(), CommaHabit(after));
        if (Check(TokenType.Identifier) && EndsLine(_pos + 1) && LineStartsWith(BlockStarts)
            && Habits.Filler(Peek().Text) is { } filler)
            // if x = 1 then, while x < 3 do
            throw Error(Peek(), filler);
        throw Error(Peek(), $"Unexpected {Peek().Describe()} after {after}.");
    }

    // ----- Expressions -----

    private int _depth;

    private Expr Expression()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        // Deep nesting would overflow the stack, which cannot be caught.
        if (++_depth > 200)
            throw Error(Peek(), "This is nested too deeply (more than 200 levels of brackets or values inside each other).");
        try { return Or(); }
        finally { _depth--; }
    }

    private Expr Or()
    {
        var expr = And();
        while (Check(TokenType.Or))
        {
            var op = Advance();
            expr = new LogicalExpr(expr, op, And(), op.Line);
        }
        return expr;
    }

    private Expr And()
    {
        var expr = Not();
        while (Check(TokenType.And))
        {
            var op = Advance();
            expr = new LogicalExpr(expr, op, Not(), op.Line);
        }
        return expr;
    }

    private Expr Not()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        if (Check(TokenType.Not))
        {
            var op = Advance();
            return new UnaryExpr(op, Not(), op.Line);
        }
        return Comparison();
    }

    private Expr Comparison()
    {
        var left = Sum();

        if (Check(TokenType.Is))
        {
            var isToken = Advance();
            // "is not" is another way to write "!=".
            var op = Match(TokenType.Not)
                ? isToken with { Type = TokenType.NotEqual, Text = "is not" }
                : isToken with { Type = TokenType.Equal };
            left = new BinaryExpr(left, op, Sum(), op.Line);
        }
        else if (IsWord("in"))
        {
            var op = Advance() with { Type = TokenType.In };
            left = new BinaryExpr(left, op, Sum(), op.Line);
        }
        else if (CheckAny(TokenType.Equal, TokenType.NotEqual, TokenType.Less,
                          TokenType.LessEqual, TokenType.Greater, TokenType.GreaterEqual))
        {
            var op = Advance();
            left = new BinaryExpr(left, op, Sum(), op.Line);
        }

        if (CheckAny(TokenType.Equal, TokenType.NotEqual, TokenType.Less, TokenType.LessEqual,
                     TokenType.Greater, TokenType.GreaterEqual, TokenType.Is) || IsWord("in"))
        {
            throw Error(Peek(), "Comparisons can't be chained. Use 'and', like: a < b and b < c");
        }

        return left;
    }

    private Expr Sum()
    {
        var expr = Product();
        while (CheckAny(TokenType.Plus, TokenType.Minus))
        {
            var op = Advance();
            expr = new BinaryExpr(expr, op, Product(), op.Line);
        }
        return expr;
    }

    private Expr Product()
    {
        var expr = Unary();
        while (CheckAny(TokenType.Star, TokenType.Slash, TokenType.Percent))
        {
            var op = Advance();
            expr = new BinaryExpr(expr, op, Unary(), op.Line);
        }
        return expr;
    }

    private Expr Unary()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        if (Check(TokenType.Minus))
        {
            var op = Advance();
            return new UnaryExpr(op, Unary(), op.Line);
        }
        return Power();
    }

    /// <summary>2 ^ 10. Binds tighter than * and /, and reads right to left: 2 ^ 3 ^ 2 is 2 ^ 9.</summary>
    private Expr Power()
    {
        var expr = Primary();
        if (Check(TokenType.Caret))
        {
            var op = Advance();
            expr = new BinaryExpr(expr, op, Unary(), op.Line);
        }
        return expr;
    }

    /// <summary>A value, then any ".field" after it: person.address.city</summary>
    private Expr Primary()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        var expr = PrimaryCore();
        while (Match(TokenType.Dot))
        {
            if (!Check(TokenType.Identifier))
                throw Error(Peek(), "Expected a field name after '.', like: person.age");
            var field = Advance();
            expr = new FieldExpr(expr, field.Text, field.Line);
        }
        return expr;
    }

    private Expr PrimaryCore()
    {
        var token = Peek();

        switch (token.Type)
        {
            case TokenType.Number:
            case TokenType.String:
                Advance();
                return new LiteralExpr(token.Value!, token.Line);
            case TokenType.True:
                Advance();
                return new LiteralExpr(true, token.Line);
            case TokenType.False:
                Advance();
                return new LiteralExpr(false, token.Line);
            case TokenType.List:
                Advance();
                var items = new List<Expr>();
                if (!CheckAny(TokenType.Newline, TokenType.RightParen, TokenType.Eof))
                {
                    do items.Add(Expression());
                    while (Match(TokenType.Comma));
                }
                return new ListExpr(items, token.Line);
            case TokenType.Record:
                Advance();
                return StartsField()
                    ? RecordFields(token.Line)
                    : new RecordExpr(new List<(string Name, Expr Value)>(), token.Line);
            case TokenType.Identifier:
                Advance();
                if (_scope.Aliases.TryGetValue(token.Text, out var module))
                    return ModuleMember(token, module);
                if (!_commands.ContainsKey(token.Text) && token.Text.Equals("count", StringComparison.OrdinalIgnoreCase)
                    && IsWord("of"))
                {
                    Advance();
                    return new CountExpr(Primary(), token.Line);
                }
                if (!_commands.ContainsKey(token.Text) && token.Text.Equals("item", StringComparison.OrdinalIgnoreCase)
                    && Check(TokenType.Identifier) && !IsWord("of") && !IsWord("in") && !AtAwaited())
                {
                    // 'item n of xs' reads an item, but 'show item n' uses a variable called item: try the first,
                    // and if no 'of' follows, step back and let 'item' be a name.
                    int before = _pos;
                    Expr? tried = null;
                    try
                    {
                        tried = Sum();
                    }
                    catch (LucodeError)
                    {
                        // not a position after all
                    }
                    if (tried is not null && IsWord("of"))
                    {
                        Advance();
                        return new ItemExpr(tried, Primary(), token.Line);
                    }
                    _pos = before;
                    // 'item i of xs': Sum() read 'i of xs' as the field i of xs, so take the name alone as the position.
                    if (IsWordAt(_pos + 1, "of") && !_commands.ContainsKey(Peek().Text) && !_scope.Aliases.ContainsKey(Peek().Text))
                    {
                        var place = Advance();
                        Advance(); // of
                        return new ItemExpr(new VariableExpr(place.Text, place.Line), Primary(), token.Line);
                    }
                    return new VariableExpr(token.Text, token.Line);
                }
                if (!_commands.ContainsKey(token.Text) && token.Text.Equals("item", StringComparison.OrdinalIgnoreCase)
                    && CheckAny(TokenType.Number, TokenType.String, TokenType.LeftParen)
                    && !IsWord("of") && !IsWord("in"))
                {
                    var position = Sum();
                    if (!IsWord("of"))
                        throw Error(Peek(), "Expected 'of' after the position, like: item 2 of scores");
                    Advance();
                    return new ItemExpr(position, Primary(), token.Line);
                }
                if (!_commands.ContainsKey(token.Text) && Builtins.TryGetValue(token.Text, out var builtin)
                    && CheckAny(TokenType.Number, TokenType.String, TokenType.LeftParen, TokenType.List,
                                TokenType.True, TokenType.False, TokenType.Identifier)
                    && !IsWord("of") && !IsWord("in") && !AtAwaited())
                {
                    var wordArgs = new List<Expr>();
                    foreach (var between in builtin.Between)
                    {
                        wordArgs.Add(Before(between, Unary));
                        if (!IsWord(between))
                            throw Error(Peek(), $"Expected '{between}' after the first value, like: {builtin.Example}");
                        Advance();
                        if (CheckAny(TokenType.Newline, TokenType.RightParen, TokenType.Eof))
                            throw Error(Peek(), $"'{token.Text}' needs a second value after '{between}', like: {builtin.Example}");
                    }
                    wordArgs.Add(Unary());
                    return new BuiltinExpr(token.Text.ToLowerInvariant(), wordArgs, token.Line);
                }
                if (!_commands.ContainsKey(token.Text) && IsWord("of")
                    && MathOf.Contains(token.Text, StringComparer.OrdinalIgnoreCase))
                {
                    Advance();
                    return new BuiltinExpr(token.Text.ToLowerInvariant(), new List<Expr> { Primary() }, token.Line);
                }
                if (!_commands.ContainsKey(token.Text) && IsWord("of"))
                {
                    // "age of person": one field of a record (count and item were handled above)
                    Advance();
                    return new FieldExpr(Primary(), token.Text, token.Line);
                }
                if (_commands.TryGetValue(token.Text, out var arity))
                {
                    int nameAt = _pos - 1; // (the name was just read)
                    var args = new List<Expr>();
                    for (int i = 0; i < arity; i++)
                    {
                        if (CheckAny(TokenType.Newline, TokenType.RightParen, TokenType.Eof))
                            throw Error(Peek(),
                                $"'{token.Text}' needs {arity} value{(arity == 1 ? "" : "s")} but only got {i}.");
                        if (Check(TokenType.Comma))
                            throw Error(Peek(), InputsHabit(nameAt)); // greet "Sam", 30
                        args.Add(Unary());
                    }
                    return new CallExpr(token.Text, args, token.Line);
                }
                return new VariableExpr(token.Text, token.Line);
            case TokenType.LeftParen:
                int opened = _pos;
                Advance();
                // Nothing outside the brackets is waited for inside them.
                var outside = _awaited.ToArray();
                _awaited.Clear();
                Expr inner;
                try { inner = ValueOrRecord(); }
                finally { _awaited.AddRange(outside); }
                if (!Match(TokenType.RightParen))
                    throw Error(Peek(), Check(TokenType.Comma) ? CommaInBrackets(opened) : "Missing ')' to close the '('.");
                return inner;
            case TokenType.Newline:
                throw Error(token, "The line ends too early; a value is missing.");
            default:
                throw Error(token, $"Expected a value but found {token.Describe()}.");
        }
    }

    /// <summary>`h.greet "Sam"` (a command of the module: one value per input) or `h.total` (a variable or rule of the module).</summary>
    private Expr ModuleMember(Token alias, ParseScope module)
    {
        if (!Match(TokenType.Dot))
            throw Error(alias, $"'{alias.Text}' names a module, so it needs a name after it, like: {alias.Text}.total");
        if (!Check(TokenType.Identifier))
            throw Error(Peek(), $"Expected a name after '{alias.Text}.', like: {alias.Text}.total");
        var member = Advance();

        if (!module.Commands.TryGetValue(member.Text, out int arity))
            return new ModuleVarExpr(alias.Text, member.Text, member.Line);

        int memberAt = _pos - 1; // (the command's name was just read)
        var args = new List<Expr>();
        for (int i = 0; i < arity; i++)
        {
            if (CheckAny(TokenType.Newline, TokenType.RightParen, TokenType.Eof))
                throw Error(Peek(),
                    $"'{alias.Text}.{member.Text}' needs {arity} value{(arity == 1 ? "" : "s")} but only got {i}.");
            if (Check(TokenType.Comma))
                throw Error(Peek(), InputsHabit(memberAt, alias.Text + ".")); // h.greet "Sam", 30
            args.Add(Unary());
        }
        return new CallExpr(member.Text, args, member.Line, alias.Text);
    }

    /// <summary>A record written without a keyword (name: "Sam", age: 30), or any other value.</summary>
    private Expr ValueOrRecord() => StartsField() ? RecordFields(Peek().Line) : Expression();

    private bool StartsField() => Check(TokenType.Identifier) && PeekAt(1).Type == TokenType.Colon;

    private RecordExpr RecordFields(int line)
    {
        var fields = new List<(string Name, Expr Value)>();
        while (true)
        {
            var name = Advance();
            Advance(); // the ':'
            if (fields.Any(f => f.Name == name.Text))
                throw Error(name, $"The field '{name.Text}' is given twice.");
            if (CheckAny(TokenType.Newline, TokenType.RightParen, TokenType.Eof, TokenType.Comma))
                throw Error(name, $"'{name.Text}:' needs a value after the ':'.");
            fields.Add((name.Text, Expression()));

            // Only a comma followed by another "name:" continues the record, so a comma that belongs to an outer list stays there.
            if (!(Check(TokenType.Comma) && PeekAt(1).Type == TokenType.Identifier && PeekAt(2).Type == TokenType.Colon))
                break;
            Advance();
        }
        return new RecordExpr(fields, line);
    }

    // ----- Helpers -----

    private Token PeekAt(int offset) => _tokens[Math.Min(_pos + offset, _tokens.Count - 1)];

    // The words the line still has to reach: 'with' in 'join x with sep', 'times' in 'repeat x times'.
    private readonly List<string> _awaited = new();

    /// <summary>Reads a value that <paramref name="word"/> has to follow.</summary>
    private Expr Before(string word, Func<Expr> read)
    {
        _awaited.Add(word);
        try { return read(); }
        finally { _awaited.RemoveAt(_awaited.Count - 1); }
    }

    /// <summary>
    /// The next word is one the line is waiting for, so the name before it is not applied to it:
    /// in 'join lines with ", "' the list is the variable 'lines'. Anywhere else 'with', 'from' or 'times' are ordinary names.
    /// ('times' only ends a line, so 'repeat round times times' rounds the variable 'times'.)
    /// </summary>
    private bool AtAwaited() => _awaited.Any(IsWord) && !(IsWord("times") && !EndsLine(_pos + 1));

    /// <summary>True when the next token is this plain word (words like 'each' or 'of' are only special in context).</summary>
    private bool IsWord(string word) =>
        Check(TokenType.Identifier) && Peek().Text.Equals(word, StringComparison.OrdinalIgnoreCase);

    private Token Peek() => _tokens[_pos];

    private Token Advance() => _tokens[_pos++];

    private bool Check(TokenType type) => Peek().Type == type;

    private bool CheckAny(params TokenType[] types) => types.Contains(Peek().Type);

    private bool Match(TokenType type)
    {
        if (!Check(type)) return false;
        _pos++;
        return true;
    }

    private LucodeError Error(Token token, string message)
    {
        // A line that broke on a habit from another language (len(x), items.append(5), a ':' at the end, f"...")
        // says how to write it in Lucode instead. Only the token being read right now is looked at.
        int at = Math.Min(_pos, _tokens.Count - 1);
        if (ReferenceEquals(token, _tokens[at]) && HabitAt(at) is { } habit)
            message = habit;
        return new LucodeError(token.Line, message);
    }

    // ----- Habits from other languages (see Habits.cs); only used once a line has already failed -----

    // The lines that open a block, where a ':' or 'then' at the end is a habit from another language.
    private static readonly TokenType[] BlockStarts =
        { TokenType.If, TokenType.Else, TokenType.While, TokenType.When, TokenType.Repeat, TokenType.For, TokenType.To };

    /// <summary>What to write in Lucode, when the token at <paramref name="at"/> is where another language's habit broke the line.</summary>
    private string? HabitAt(int at) => _tokens[at].Type switch
    {
        // if x > 3:
        TokenType.Colon when EndsLine(at + 1) => LineStartsWith(BlockStarts) ? Habits.TrailingColon : Habits.Colon,
        // len(items), items.append(5), name.upper()
        TokenType.LeftParen => ParenHabit(at),
        // f"Hello {name}"
        TokenType.String when at > 0 && _tokens[at - 1] is { Type: TokenType.Identifier } before
                              && before.Text.Equals("f", StringComparison.OrdinalIgnoreCase) => Habits.FormattedText,
        // if x not in items
        TokenType.Not when IsWordAt(at + 1, "in") => NotInHabit(at),
        _ => null,
    };

    /// <summary>len(items), items.append(5), name.upper(): a '(' right after a name that another language calls this way.</summary>
    private string? ParenHabit(int open)
    {
        if (open < 1 || _tokens[open - 1] is not { Type: TokenType.Identifier } name)
            return null;
        // The value in the brackets, when it is a single simple one, so the hint can use it.
        string? arg = TokenAt(open + 2).Type == TokenType.RightParen ? Simple(TokenAt(open + 1)) : null;
        if (open >= 2 && _tokens[open - 2].Type == TokenType.Dot)
        {
            string? target = open >= 3 ? Simple(_tokens[open - 3]) : null;
            // items.count(), name.upper(): the dot reads are real, they just take no brackets
            if (Docs.IsRead(name.Text))
                return Habits.NoBrackets(name.Text, target);
            return Habits.Method(name.Text, target, arg) is { } way ? $"Lucode has no '.{name.Text}(...)'. Write: {way}" : null;
        }
        return Habits.Call(name.Text, arg);
    }

    /// <summary>x not in items, with the two sides as written when each is a single name or value.</summary>
    private string NotInHabit(int at)
    {
        string? left = at >= 2 && TokenAt(at - 2).Type is (TokenType.If or TokenType.While or TokenType.When
                           or TokenType.Equal or TokenType.Print or TokenType.Give or TokenType.And or TokenType.Or)
            ? Simple(TokenAt(at - 1))
            : null;
        string? right = TokenAt(at + 3).Type is (TokenType.Newline or TokenType.Eof or TokenType.Colon
                            or TokenType.And or TokenType.Or)
            ? Simple(TokenAt(at + 2))
            : null;
        return Habits.NotIn(left, right);
    }

    /// <summary>A ',' where the line should have ended: print "a", "b" / greet "Sam", 30 / to greet first, last / x = 1, 2.</summary>
    private string CommaHabit(string after)
    {
        int start = LineStart();
        var first = _tokens[start];
        if (first.Type == TokenType.Print)
            return Habits.PrintOneValue;
        if (first.Type == TokenType.To)
            return Habits.Inputs("to " + (Spaced(start + 1) ?? "greet first last"));
        if (first.Type == TokenType.Identifier && _commands.ContainsKey(first.Text))
            return InputsHabit(start);
        if (first.Type == TokenType.Identifier && _scope.Aliases.ContainsKey(first.Text) && TokenAt(start + 2).Type == TokenType.Identifier)
            return InputsHabit(start + 2, first.Text + ".");
        return $"Unexpected ',' after {after}. A list is written with 'list' first, like: list 1, 2, 3";
    }

    /// <summary>print("a", "b"), greet("Sam", 30), (1, 2): a ',' inside brackets, which only hold one value.</summary>
    private string CommaInBrackets(int open)
    {
        var before = TokenAt(open - 1);
        if (open > 0 && before.Type == TokenType.Print)
            return Habits.PrintOneValue;
        if (open > 0 && before.Type == TokenType.Identifier && _commands.ContainsKey(before.Text))
            return InputsHabit(open - 1);
        if (open > 0 && before.Type == TokenType.Identifier && Builtins.TryGetValue(before.Text, out var builtin))
            return $"Brackets hold one value, so ',' can't go here. Write: {builtin.Example}";
        return Habits.BracketComma;
    }

    /// <summary>The 'inputs go after the name' hint for the command named at <paramref name="nameAt"/>, using its own values when they are simple.</summary>
    private string InputsHabit(int nameAt, string before = "") =>
        Habits.Inputs(before + (Spaced(nameAt) ?? $"{_tokens[nameAt].Text} \"Sam\" 30"));

    /// <summary>x += 1, x -= 2, x++, x := 5 at the start of a line (the lexer reads '+=' as '+' and '='), or null.</summary>
    private string? CompoundHabit(Token name)
    {
        var sign = Peek();
        if (sign.Type == TokenType.Colon && PeekAt(1).Type == TokenType.Equal)
            return Habits.Compound(name.Text, ":=", SimpleAt(2));
        if (sign.Type is not (TokenType.Plus or TokenType.Minus or TokenType.Star or TokenType.Slash or TokenType.Percent or TokenType.Caret))
            return null;
        if (PeekAt(1).Type == TokenType.Equal)
            return Habits.Compound(name.Text, sign.Text + "=", SimpleAt(2));
        if (PeekAt(1).Type == sign.Type && sign.Type is (TokenType.Plus or TokenType.Minus))
            return Habits.Compound(name.Text, sign.Text + sign.Text, null);
        return null;
    }

    /// <summary>The token <paramref name="offset"/> ahead as it would be written, if it is simple and the last thing on its line.</summary>
    private string? SimpleAt(int offset) => EndsLine(_pos + offset + 1) ? Simple(PeekAt(offset)) : null;

    /// <summary>A number, name, true/false or text as it would be written, or null for anything else.</summary>
    private static string? Simple(Token token) => token.Type switch
    {
        TokenType.Number or TokenType.Identifier or TokenType.True or TokenType.False => token.Text,
        TokenType.String => "\"" + token.Text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\t", "\\t") + "\"",
        _ => null,
    };

    /// <summary>
    /// A name and its values the Lucode way, greet "Sam" 30 from greet("Sam", 30) or greet "Sam", 30: the line from
    /// <paramref name="from"/> without its brackets, commas and a ':' at the end. Null unless it holds only simple values.
    /// </summary>
    private string? Spaced(int from)
    {
        var parts = new List<string>();
        for (int at = from; !EndsLine(at); at++)
        {
            var token = _tokens[at];
            if (token.Type is (TokenType.LeftParen or TokenType.RightParen or TokenType.Comma)
                || (token.Type == TokenType.Colon && EndsLine(at + 1)))
                continue;
            if (Simple(token) is not { } part)
                return null;
            parts.Add(part);
        }
        return parts.Count > 0 ? string.Join(" ", parts) : null;
    }

    /// <summary>
    /// The rest of the line from <paramref name="from"/> as it was written, without a ':' at its end.
    /// Null when it is empty or holds more than names, values and signs.
    /// </summary>
    private string? LineAfter(int from)
    {
        var parts = new List<string>();
        for (int at = from; !EndsLine(at); at++)
        {
            var token = _tokens[at];
            if (token.Type == TokenType.Colon && EndsLine(at + 1))
                break;
            bool sign = token.Type is (TokenType.Plus or TokenType.Minus or TokenType.Star or TokenType.Slash
                or TokenType.Percent or TokenType.Caret or TokenType.Equal or TokenType.NotEqual or TokenType.Less
                or TokenType.LessEqual or TokenType.Greater or TokenType.GreaterEqual or TokenType.And or TokenType.Or
                or TokenType.Not or TokenType.Is);
            string? part = sign ? token.Text : Simple(token);
            if (part is null)
                return null;
            parts.Add(part);
        }
        return parts.Count > 0 ? string.Join(" ", parts) : null;
    }

    /// <summary>Where the line being read starts.</summary>
    private int LineStart()
    {
        int at = Math.Clamp(_pos - 1, 0, _tokens.Count - 1);
        while (at > 0 && _tokens[at - 1].Type is not (TokenType.Newline or TokenType.Indent or TokenType.Dedent))
            at--;
        return at;
    }

    /// <summary>True when the line being read starts with one of these kinds of token.</summary>
    private bool LineStartsWith(params TokenType[] types) => types.Contains(_tokens[LineStart()].Type);

    /// <summary>The token at <paramref name="at"/>; past the end, the last one (end of file).</summary>
    private Token TokenAt(int at) => _tokens[Math.Clamp(at, 0, _tokens.Count - 1)];

    /// <summary>True when the token at <paramref name="at"/> is the end of its line.</summary>
    private bool EndsLine(int at) => TokenAt(at).Type is TokenType.Newline or TokenType.Eof;

    private bool IsWordAt(int at, string word) =>
        TokenAt(at) is { Type: TokenType.Identifier } token && token.Text.Equals(word, StringComparison.OrdinalIgnoreCase);
}
