namespace Lucode;

// ----- Expressions: things that produce a value -----

public abstract record Expr(int Line);

public sealed record LiteralExpr(object Value, int Line) : Expr(Line);

public sealed record VariableExpr(string Name, int Line) : Expr(Line);

public sealed record UnaryExpr(Token Operator, Expr Operand, int Line) : Expr(Line);

public sealed record BinaryExpr(Expr Left, Token Operator, Expr Right, int Line) : Expr(Line);

/// <summary>"and" / "or" get their own node because they stop early (short-circuit).</summary>
public sealed record LogicalExpr(Expr Left, Token Operator, Expr Right, int Line) : Expr(Line);

/// <summary>A call to a command: "add 2 3". Gives back whatever the command gives.</summary>
public sealed record CallExpr(string Name, List<Expr> Args, int Line, string? Module = null) : Expr(Line);

/// <summary>"h.total": a variable or rule of a module that was loaded with `use "file" as h`. Read-only from outside.</summary>
public sealed record ModuleVarExpr(string Module, string Name, int Line) : Expr(Line);

/// <summary>"list 1, 2, 3" (or just "list" for an empty one).</summary>
public sealed record ListExpr(List<Expr> Items, int Line) : Expr(Line);

/// <summary>"item 2 of scores": one item of a list (or one letter of a text), counting from 1.</summary>
public sealed record ItemExpr(Expr Position, Expr Source, int Line) : Expr(Line);

/// <summary>"name: "Sam", age: 30" (or just "record" for an empty one).</summary>
public sealed record RecordExpr(List<(string Name, Expr Value)> Fields, int Line) : Expr(Line);

/// <summary>
/// "person.age" or "age of person": one field of a record. On a list or a text the same shape reads
/// something it knows about itself instead: "items.count", "name.upper" (see Docs.Reads).
/// </summary>
public sealed record FieldExpr(Expr Source, string Name, int Line) : Expr(Line);

/// <summary>"count of scores": how many items a list has (or letters a text has).</summary>
public sealed record CountExpr(Expr Source, int Line) : Expr(Line);

/// <summary>
/// A word that works on values: "upper name", "lower name", "number text", "ask prompt",
/// "split text by sep", "join items with sep". Word is lowercase; Args holds one value per slot.
/// </summary>
public sealed record BuiltinExpr(string Word, List<Expr> Args, int Line) : Expr(Line);

// ----- Statements: things that do something -----

public abstract record Stmt(int Line);

public sealed record AssignStmt(string Name, Expr Value, int Line) : Stmt(Line);

/// <summary>"rule name = expr": the expression is kept and recalculated every time the name is used.</summary>
public sealed record RuleStmt(string Name, Expr Value, int Line, string Signature = "") : Stmt(Line);

public sealed record PrintStmt(Expr Value, int Line) : Stmt(Line);

public sealed record IfStmt(Expr Condition, List<Stmt> Then, List<Stmt>? Else, int Line) : Stmt(Line);

/// <summary>
/// "when condition" + block: the block runs each time the condition goes from false (or not yet
/// known) to true. Conditions are re-checked after every assignment.
/// </summary>
public sealed record WhenStmt(Expr Condition, List<Stmt> Body, int Line) : Stmt(Line);

/// <summary>
/// "why name": prints the value of a variable or rule and which inputs decided it.
/// "why h.name" (Module = "h") asks the same of a variable or rule inside the module h.
/// </summary>
public sealed record WhyStmt(VariableExpr Target, int Line, string? Module = null) : Stmt(Line);

/// <summary>"repeat count times" + block: runs the block that many times.</summary>
public sealed record RepeatStmt(Expr Count, List<Stmt> Body, int Line) : Stmt(Line);

/// <summary>"while condition" + block: runs the block again and again as long as the condition is true.</summary>
public sealed record WhileStmt(Expr Condition, List<Stmt> Body, int Line) : Stmt(Line);

/// <summary>"to name inputs" + block: defines a command that can be called by name.</summary>
public sealed record CommandStmt(string Name, List<string> Inputs, List<Stmt> Body, int Line) : Stmt(Line);

/// <summary>"give value": ends the command and hands the value back to the caller.</summary>
public sealed record GiveStmt(Expr Value, int Line) : Stmt(Line);

/// <summary>A call used as a line of its own, like: greet "Sam". Any value it gives is ignored.</summary>
public sealed record ExprStmt(Expr Value, int Line) : Stmt(Line);

/// <summary>"for each name in things" + block: runs the block once per item (or letter), with name set to it.</summary>
public sealed record ForEachStmt(string Name, Expr Source, List<Stmt> Body, int Line) : Stmt(Line);

/// <summary>"add value to scores": the list gets the value on the end.</summary>
public sealed record AddStmt(Expr Value, string Target, int Line) : Stmt(Line);

/// <summary>"remove item 2 from scores": the list loses that item.</summary>
public sealed record RemoveStmt(Expr Position, string Target, int Line) : Stmt(Line);

/// <summary>"write text to \"notes.txt\"": the file now holds exactly that text.</summary>
public sealed record WriteStmt(Expr Value, Expr Path, int Line, bool Append = false) : Stmt(Line);
public sealed record RemoveFieldStmt(string Field, string Target, int Line) : Stmt(Line);

/// <summary>
/// `use "helpers.luc"`: the statements of that file, which run here as if they were written in this spot.
/// With `as h` (Alias) the file instead runs on its own, with names of its own, and is reached as h.name.
/// </summary>
public sealed record IncludeStmt(string Path, string Key, List<Stmt> Body, int Line, string? Alias = null) : Stmt(Line);

/// <summary>"sort scores": the list is put in order (all numbers, or all text).</summary>
public sealed record SortStmt(string Target, bool Descending, int Line) : Stmt(Line);

/// <summary>"reverse scores": the list's items are put in the opposite order.</summary>
public sealed record ReverseStmt(string Target, int Line) : Stmt(Line);

/// <summary>"insert 5 at 2 in scores": the list gets the value at that place, and the items from there on move up one.</summary>
public sealed record InsertStmt(Expr Value, Expr Position, string Target, int Line) : Stmt(Line);

/// <summary>"remove first from scores" / "remove last from scores": the list loses its first (or last) item.</summary>
public sealed record RemoveEndStmt(string Target, bool Last, int Line) : Stmt(Line);

/// <summary>"person.age = 31" or "set age of person to 31": the record gets that field set (a new field is added).</summary>
public sealed record SetFieldStmt(string Target, List<string> Path, Expr Value, int Line) : Stmt(Line);
