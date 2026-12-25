# Lucode — Handoff

Notes for contributors: design decisions and the current state.
Last updated: 2026-12-24, version 0.25.1 (text words incl. trim/find/replace, `sort` (+ `descending`) and `ask` on top of lists, `why`, loops, commands, REPL, VS Code grammar + icon).

## What Lucode is

A small, readable programming language focused on logic, math and **live
relationships**. Guiding principle: *code should say what you mean*. Guiding
rule: *keep it small and coherent; add a feature only when it solves a real problem.*

- Interpreter written in **C# / .NET 8**, a tree-walking interpreter.
- File extension: **`.luc`**.
- Repo: `github.com/somore100/lucode` (author's GitHub: `somore100`).
- Author also maintains **Blockliner** (`github.com/somore100/Blockliner`),
  a Python/Tkinter visual block/node editor that generates code in 9 languages.

## Decisions already made (don't re-litigate without reason)

| Topic | Decision |
|---|---|
| Name | **Lucode**. Checked: no existing language or notable project with that name. |
| Blocks | **Indentation**, no colons, no braces, no `end`. |
| Assignment | `name = value` at the start of a line. |
| Comparison | **Single `=`** inside expressions (`if money = 100`). `==` gives a friendly error. |
| Equality aliases | `=` and `is` mean equal; `!=`, `is not`, and `not a = b` mean not equal. One symbol form plus one word form per operator, no more. |
| Rejected aliases | `=!` (reads as `= !x`), `>>` for "is" (looks like bit shift). |
| Output | `print` (familiar). Not `show`. |
| Logic | `and`, `or`, `not`. `not` binds looser than comparisons. `nor` is still undecided. |
| Keywords | Case-insensitive (`NOT`, `If` work). Variable names are case-sensitive. |
| Text joining | `+` with text on either side joins into text (`"Total: " + 5`). |
| Numbers | All numbers are `double`; printed with 15 significant digits so `0.1 + 0.2` prints `0.3`. |
| Comparison chaining | Not allowed (`1 < 2 < 3` is an error suggesting `and`). |
| Different types | Never equal (`5 = "5"` is false); arithmetic on mismatched types is an error. |
| `fact` keyword | **Dropped.** Plain variables already express facts. |
| `do` keyword | **Dropped.** Indentation marks the body. |
| `rule` keyword | **Kept**, as **opt-in live recalculation** (see below). |
| Live by default? | **No.** Ordinary variables are snapshots; otherwise `count = count + 1` would be circular. |
| `when` firing | Only on a false → true change (edge-triggered). |
| `when` checking | After every assignment; all `when`s observe the same moment, then rising ones fire in declaration order. |
| `when` already true | Fires immediately when declared ("not yet declared" counts as false). |
| `when` side effects | Allowed; cascades allowed; 100 nested firings in a row is an error showing the loop. |
| `when` placement | Top level only; no `else`. |
| `why` | `why NAME` only (not expressions). Looks through rules to plain variables; `and` names the false side, `or` the true side, both when neither settled it. Several reasons joined with ` and `. |
| Loops | `repeat N times` (whole number >= 0; `times` is only special there) and `while condition`. Both cap at 1,000,000 runs. `for each` waits for lists. `when` is still checked after every assignment inside loops. |
| Commands | `to name inputs` + indented body; call as `name v1 v2` (no parentheses; arity known from the definition, so define before use; use `(...)` to group). `give value` returns. A command without `give` only works as a line of its own. Inside a command, assignments are local and never touch outer variables or trigger `when`; rules always read top-level values. Recursion capped at 200. `to` is top level only. |
| REPL | `lucode` with no file. Persistent state; block openers read until an empty line; `exit`/`quit`/Ctrl+D. Waiting-`when` typo check is skipped (program never ends). |
| Lists | Word-style, positions start at **1**. `list 1, 2, 3` (`list` alone = empty); `item N of xs`; `count of xs`; `add v to xs`; `remove item N from xs`; `for each x in xs`; `v in xs`. `for` and `list` are keywords; `each`, `in`, `item`, `count`, `of`, `from` are contextual (`item` is only the accessor when followed by a number, `(` or a name other than `of`/`in`; `count` only before `of`). Lists are values (copy on assign; `add`/`remove` build a new list and assign it, so `when` fires and commands stay local). `item/count/for each/in` also work on text. Items inside a `list` literal are full expressions, so `list 1, 2 = list 1, 2` doesn't do what it looks like: use variables. Not yet: changing one item in place, list + list. 0.25.0 added dot reads (`items.count`, `.first`, ...) and `insert` / `reverse` / `remove first|last` (see its section). |
| Text words | Word-style prefix, same feel as `item 2 of xs`, no parentheses or commas: `upper x`, `lower x`, `trim x`, `number x`, `find a in t` (1-based, 0 = none), `replace a with b in t` (a not empty), `ask "prompt"`, `split text by sep`, `join items with sep`. One `BuiltinExpr(word, args)` node; the parser's `Builtins` table lists the little words between values (`by`, `with`, `in`; `replace` has two). Each slot reads **one unary value**, so `upper a + b` is `(upper a) + b`; use `(...)` for more. All are contextual: only special when a value (number, text, `(`, `list`, true/false or a name other than `of`/`in`) follows, so `upper = 1` and `print upper` still work. `split` with an empty separator gives letters. `join` formats any items. `number` rejects anything that isn't a finite number. |
| Sort | `sort xs` is a statement like `add`/`remove` (assigns a new list, so `when` fires and commands stay local). All numbers (ascending) or all text (case-insensitive, stable); mixed or other kinds is an error. No expression form and `sort xs descending` reverses it. |
| Input | `name = ask "prompt?"`: writes the prompt plus a space (no newline), reads one line from stdin, gives text (use `number ask ...` for math). End of input is an error. `Interpreter` takes an optional `TextReader`. `ask` inside a rule or `when` condition would prompt on every read (not guarded). Test cases can ship `name.in`; `run.sh` feeds it (otherwise `/dev/null`). `read "path"` returns a whole file as text (0.7.2; builtin, relative to the working directory, missing file is an error). `write text to "path"` (0.7.3) replaces the file with exactly that text (non-text values formatted like `print`; no automatic newline; missing folder is an error). Not yet: appending, reading line by line. |
| Same-name rules | 0.9.0. Several `rule x = ...` lines are tried top to bottom (`_rules` maps name -> list). A line that is `false` or hits a `MissingValueError` passes to the next; the first line giving `true` or any non-bool wins. None won: `false` if any line was false, else the first missing-value error. One line behaves exactly as before. Identical lines (same token `Signature`) are an error. `why` says which line won (`..., because is_owner is true (rule on line 4)`), or lists each line's reason when none held. Rules are for any value, not just true/false. |
| Build | 0.10.0, untested until run. `lucode build file.luc [-o out]` (`Bundle.cs`) copies `Environment.ProcessPath` (needs the self-contained single-file lucode, not `dotnet lucode.dll`), appends `name\nsource` + 8-byte length + marker `LUCODEPK`, marks it executable and re-signs on macOS (`codesign -s -`). Parse errors stop the build. At startup `Bundle.ReadEmbedded()` looks for the marker at the end of the running exe and, if found, runs that program and ignores the command line. Same platform only (no cross-building). 0.11.0: `--deb` (`Packages.cs`: pure C# `ar` + ustar `tar` + gzip, installs `/usr/bin/<name>`, deps libc6+libstdc++6, amd64/arm64 from the running lucode; `BuildOptions` carries -o/--version/--maintainer/--description; any new format is a `Func<PackageInfo,string?>` given to `Bundle.BuildPackage`). 0.12.0: `--rpm` (`RpmPackage`: writes a spec and shells out to `rpmbuild`, because a hand-made rpm could not be tested here; `__os_install_post` is disabled so strip never cuts the appended program). 0.13.0: `--appimage` (`AppImagePackage`: builds an AppDir with AppRun, .desktop and the embedded `icon.png` resource, then runs `appimagetool` with `ARCH` and `APPIMAGE_EXTRACT_AND_RUN=1`; CI downloads the unpinned `continuous` tool, pin it if that breaks; appimagetool itself downloads the runtime from GitHub on every run and that sometimes returns a 504, so `AppImagePackage` retries up to 4 times when the failure text mentions a download). 0.14.0: `--installer` (`InstallerPackage`: Windows only; writes an Inno Setup script and runs `ISCC.exe`; per-user install, optional PATH task, Start menu entry running the program in `cmd /k`). Never run on a real Windows machine by me: the `windows` job in `release.yml` builds, installs silently and runs it, so check that job first. 0.15.0: `--app` / `--dmg` (`MacPackage`, macOS only: bundle with Info.plist, a launcher that runs `open -a Terminal` on `Resources/<name>`, ad-hoc `codesign --deep`; dmg via `hdiutil create` with an Applications symlink; checked by the `macos` CI job, not run by me). Not notarised, so Gatekeeper warns on first launch. All planned program formats are done. 0.16.0: `lucode package --deb|--rpm|--appimage|--installer|--dmg` packs lucode itself (`Bundle.PackageSelf`: copies the running exe to a temp folder, name `lucode`, default version = the lucode version, so it must be run by the matching standalone lucode); the `native` job in `release.yml` builds them on ubuntu x64/arm64, Windows and macOS arm64 runners and attaches them to the release (0.16.0 tag: the macOS dmg step failed once, probably hdiutil flakiness; 0.16.1 retries it and sets `fail-fast: false`; check the `native` jobs of the v0.16.1 run). 0.17.0: `install.sh` (finds the latest tag through the /releases/latest redirect, downloads the matching tar.gz archive, installs to `~/.local/bin`, ad-hoc signs on macOS; `LUCODE_VERSION`, `LUCODE_INSTALL_DIR`) and the `install-script` CI job that runs it against each new tag; `packaging/make-manifests.sh vX.Y.Z` writes `dist/homebrew/lucode.rb` and `dist/winget/*.yaml` (the Homebrew tap is `somore100/homebrew-lucode`; winget still needs a winget-pkgs PR). Next: winget, then language features; osx-x64 packages need an Intel runner. Source is embedded as text; later steps: bytecode (`.lucc`) so errors are found at build time and it runs faster. `tests/build.sh` (publishes, builds, runs; set `RID` off Linux x64) is part of CI. |
| Records | 0.18.0, untested until run. `RecordValue` (`Values.cs`): ordered named fields, immutable (`With` builds a new one), compared field by field in any order. Create: `name: "Sam", age: 30` (bare, only where a whole value goes: assignment, rule, print, give, `add`, set, or inside `( )`) or `record` (keyword, empty, or `record a: 1`); a comma only continues the record when `name:` follows, so list items need brackets. Read: `p.age` (postfix on any value) or `age of p` (contextual `of`); change: `p.age = v`, `p.a.b = v` or `set age of p to v` (adds a missing last field; missing middle field is an error); all are one `SetFieldStmt` that assigns a new record (so `when` fires, commands stay local). `item "age" of p`, `"age" in p`, `count of p`, `for each f in p` (names). Missing field = `MissingValueError` (so a `when` on it waits) with did-you-mean. Printed `a: 1, b: 2` (nested in brackets). New tokens `Colon`, `Dot`, keyword `record`. Not yet: removing a field, looping over values, nested word-form `set`. |
| Math words | 0.19.0, untested until run. Builtins `round` (half away from zero), `floor`, `ceiling`, `abs`, `sqrt` (negative = error), `random N` (whole number 1..N, errors otherwise): same one-unary-value rule and contextual-name behaviour as the text words, so a negative argument needs brackets (`round (-2.5)`). `sum/largest/smallest/average of xs` parse like `count of` (parser `MathOf` list, before the record `age of p` branch); they need a list of numbers, but if the value is a record they read the field of that name. `^` (Caret): `Power()` sits between unary minus and primary, right-associative, NaN result is an error. `pi` is pre-set in `_variables` by the constructor. |
| Modules | 0.20.0, untested until run. `use "file.luc"` (contextual word at the top level; the path must be a text literal) is expanded **while parsing**: `ModuleLoader.Include` reads the file, parses it with the *same* `_commands` table (so calls to its commands parse by arity), and gives back an `IncludeStmt` whose body the interpreter just runs in place. Shared namespace, each file once (identity = path from the main file's folder, `/` separators, `..` kept; main file's own name counts as loaded, so cycles are harmless). Path is relative to the file containing the `use`. A missing file is `Can't find the module "x".`; module/command clashes give the usual already-defined errors. **Line numbers carry their file**: `Lexer(source, lineBase)` adds file number x 1,000,000 (`SourceMap`), `LucodeError.File`/`ToString` decode it, and messages that print other lines use `SourceMap.Where`. `lucode build` runs the same loader to collect the files and embeds `EmbeddedProgram` (name, source, modules; JSON, marker `LUCODEP2`); the built program answers `use` from the embedded copies. The language server passes the document's path so it can read modules from disk (errors inside a module show on line 1). `tests/run.sh` copies `tests/cases/NAME.files/` next to `test.luc`. Not yet: namespaces (`use ... as m`), `use` inside blocks, unused-module warnings. |
| Editor | 0.21.0, untested until run. The language server (`LanguageServer.cs`) now reports **every** error: `Lexer(source, lineBase, errors)` drops a bad line and goes on (restoring its indentation stack), `Parser.ParseAll(errors)` records a bad statement and skips the rest of its line plus any indented block under it (`Recover`/`Skip`/`SkipBlock`, also used inside blocks), one error per line. Hover and completion work from the document text only (regexes, no running): hover shows a command's signature plus the `#` comments above it, a rule's formula, a variable's first assignment, else the word's entry in `Docs.cs`; completion offers every `Docs.Words` entry plus the file's commands, inputs, variables/rules, `for each` names and record fields. Not yet: go to definition, rename, signature help, errors that only appear when running. |
| Independence | Lucode is standalone (CLI, later VS Code). Blockliner is an add-on via a language pack, never a dependency. |

## Rules (v0.2) — exact semantics

```
rule can_enter = has_key and is_owner
```

- The expression is **stored, not evaluated**. It is evaluated each time the
  name is read ("recalculate when read", pull-based).
- Rules can reference rules and can be defined before their inputs exist.
- Errors: assigning to a rule name; making a rule with an existing variable's
  name; defining the exact same rule line twice (a different formula under the same name is now "any of them", see below; 0.9.0)
  meaning); cycles (`Rule 'a' depends on itself: a -> b -> a.`, reported on the
  line where the loop closes).

## `when` (v0.3) — exact semantics

```
when can_enter
    print "Door opens"
```

- The condition is any true/false expression (a rule name, or e.g. `score >= 10`).
- On declaration it's evaluated; if true, the block runs immediately.
- After **every assignment**, two phases: (1) evaluate every `when` condition
  and record its new value, collecting those that went false → true;
  (2) run the collected blocks in declaration order. Recording first means a
  block changing a value can't hide that change from a later `when`
  (test `when_same_moment`).
- Each block runs at most once per rise. A block changing its own inputs
  doesn't re-fire it while the condition stays true.
- A name with no value yet makes the condition "not true yet" (via
  `MissingValueError`, a `LucodeError` subclass). If any `when` is still
  waiting on a missing name at program end: error
  `This 'when' never ran: 'hsa_key' has no value yet. Did you mean 'has_key'?`
- Non-true/false condition: error. Nested firing depth > 100: error
  `'when' blocks keep setting each other off: line 4 -> line 2 -> line 4.`
- Parser errors: `when` inside a block; `else` after a `when` block; missing condition.

## Architecture

```
src/Lucode/
  Token.cs        TokenType enum + Token record (Type, Text, Value, Line)
  Lexer.cs        Line-based; emits Indent/Dedent/Newline. Keywords dictionary.
                  Tabs = 4 spaces. Comments with #. String escapes \n \t \" \\
  Ast.cs          Records: LiteralExpr, VariableExpr, UnaryExpr, BinaryExpr,
                  LogicalExpr, CallExpr; AssignStmt, RuleStmt, PrintStmt, IfStmt,
                  WhenStmt, WhyStmt, RepeatStmt, WhileStmt, CommandStmt,
                  GiveStmt, ExprStmt
  Parser.cs       Recursive descent. Grammar documented at the top of the file.
                  Precedence: or < and < not < comparison < + - < * / % < unary -
                  "else if" is parsed as an else block containing one IfStmt.
                  An identifier at line start not followed by '=' is
                  "Unknown command 'x'" with a did-you-mean hint (unless x is
                  a command defined earlier: then it's a call). _commands maps
                  name -> input count; the REPL shares one table across lines.
  Interpreter.cs  Values are C# double / string / bool / List<object> (treated as immutable).
                  _variables dictionary, _rules dictionary, _evaluating list
                  for cycle detection. _watchers (Watcher: WhenStmt, WasTrue,
                  Waiting) and _firing (stack for the loop limit).
                  _commands, _locals (null at top level) and _callDepth for
                  commands; GiveSignal exception implements 'give'.
                  Explain/Collect implement 'why'.
  LucodeError.cs  LucodeError(line, message); MissingValueError subclass;
                  Suggest.Hint() uses edit distance
                  (with swapped-letter support) for "Did you mean".
  Docs.cs         Hover and completion text for every word. `Reads` lists what a dot can read from a list or
                  text (used by the interpreter, its errors, the parser's hints and completion after a '.').
  Habits.cs       Habits from other languages (elif, len(x), .append, +=, ', [, ;) and the
                  Lucode way to write each; only read once a line has already failed.
  Packages.cs     .deb writer (ar + tar + gzip); more formats planned.
  Bundle.cs       `lucode build`: standalone program = copy of lucode + embedded source (tests/build.sh).
  LanguageServer.cs  `lucode --lsp`: LSP over stdin/stdout, parse errors only (tests/lsp.sh).
  Repl.cs         Interactive prompt (see Decisions).
  Program.cs      `lucode [file.luc]` (no file = REPL), --help, --version. Errors go to stderr as
                  "file.luc, Line N: message", exit code 1.
editors/vscode/   TextMate grammar + language configuration + icon.png (256px, from logo.jpg) for .luc files.
logo.jpg          project logo, shown at the top of the README.
```

Tests: `tests/cases/*.luc` + `*.expected` (stdout+stderr combined; the file is
copied to `test.luc` before running, so error messages say `test.luc`).
Run with `./tests/run.sh` (set `SKIP_BUILD=1` to reuse an existing `build/`).
`./tests/repl.sh` feeds `tests/repl.in` to the REPL.
**103 case tests passed at 0.7.3** (added `write_file`, `err_write_missing_folder`, `err_write_no_to`). **98 case tests + REPL passed at 0.7.1 (0.7.0 verified).** Earlier: 74 case tests + the REPL test passed at 0.5.0.** 0.6.0 added 8 `list_*` cases (passing, 82 total). 0.7.0 added `text_case`, `text_split_join`, `list_sort`, `input_ask` and 6 `err_*` cases, written without a .NET SDK to hand, so **build and run the suite first**.

No NuGet packages are used. If NuGet is unreachable, restore offline:
`dotnet restore src/Lucode --source <empty dir>`.

## Direction (the author, 2026-11-09)

Where Lucode would be used: easy application development with no massive framework (a calculator-sized program should be small), live logic, **GUI as a first-class feature** (inputs, outputs, lists, layouts as part of the normal development cycle; not started, a big design topic to ask about first), readable automation, desktop utilities, small business tools, education, data-driven work. Agreed order of the next work: (1) editor polish, (2) small language additions (module namespaces, removing a record field, appending to files, reading lines), (3) build a real program in Lucode to find what is missing, (4) publish Homebrew/winget.

## Next steps, in order

1. ~~`when`, `why`, loops, commands, REPL, VS Code grammar~~ — **done**.
2. ~~Lists~~ — **done (0.6.0)**. ~~Text operations, sorting, `ask`~~ — **done (0.7.0)**. Done in 0.7.1: trim, find, replace, `sort ... descending`. Done in 0.7.2: `read`. Done in 0.7.3: `write`. Done in 0.7.3 (untested until first tag): `.github/workflows/release.yml` runs tests on every push and, on a `v*` tag, publishes self-contained single-file builds (linux-x64/arm64, win-x64, osx-x64/arm64) to a GitHub release. Done in 0.8.0 (untested until run): `lucode --lsp` (`LanguageServer.cs`, stdio, full-text sync, one diagnostic = first lexer/parser error, whole line underlined; `tests/lsp.sh`; VS Code client `editors/vscode/extension.js` + `npm install`). Next: Blockliner pack, then richer LSP (all errors, undefined names, never-ran `when`, hover, completion).
3. **Tooling:** basic LSP done (0.8.0); the grammar currently can't colour calls like `add 2 3`.
4. **Blockliner language pack** (see below).
5. ~~Multiple rules with the same name = "any of them"~~ — **done (0.9.0)**, untested until run.

Ideas not decided: bare expressions echoing their value in the REPL; letting
commands read/write top-level variables (raises the question of `when` firing
from inside a command).

Still-open questions from the original design notes: how types work long-term,
how editor warnings differ from run errors, whether `nor` is worth adding.

## Blockliner integration notes

- Language packs live in `languages/<lang>/` in the Blockliner repo:
  `manifest.json` (`name`, `version`, `author`, `icon`, `comment_token`),
  `concepts.json`, `node_types.json`, and `blocks/*.json`, one per block.
- Block JSON: `concept_id`, `display_name`, `category`, `template` with
  `[[param]]` slots and `[[body]]` for containers, `params` (name/type/default),
  `is_container`, `empty_body`, and `match` (tree-sitter node kinds for
  code-to-blocks sync).
- Blocks a Lucode pack needs: assign_variable, print_output, if_statement,
  elif_statement (`else if`), else_statement, comment, raw_code; later rule,
  when, loops.
- Limits: code-to-blocks sync uses tree-sitter (only Python has a grammar), so
  Lucode would be blocks-to-code only at first. Running code inside the app is
  in `ui_codegen.py` and only supports Python; Lucode would need a branch that
  calls `lucode file.luc`.

## Working preferences of the author

- Batch terminal commands into one block where safe; avoid
  "run this, tell me the result" loops.
- End completed work with `git add` / `git commit` / `git push` commands; never
  push automatically.
- Delivery from a cloud session: changes come as a `git am`-able `.patch`
  built on the repo's current `main`; the author applies, tests and pushes.
- Author uses Fedora Linux, writes short casual messages, and likes being asked
  before big design decisions are made for them.
## 0.22.0 additions (small language)
- `append text to path` (adds text + newline), `lines text` (list of lines), `remove field NAME from record`.
- Module namespaces (`use "x.luc" as m`) deliberately NOT done: names are resolved globally at run time, so a namespace needs renaming every reference inside the module. Design it together with the module system before building.

## 0.22.1 hardening (from the Fable 5.2 audit, 2026-11-11)
Done: catch-all error boundary (file runner, REPL, language server); ASCII-only digits in the lexer; expression nesting limit 200 and rule chain limit 400; module reads capped at 4 MB, IO errors become "can't find the module", and the language server only reads modules inside the document's folder (so `use "../x.luc"` shows an error in the editor only); lazy "did you mean" hint (the 65 s `when` case); `%` escaped in RPM metadata; AppImage version validated; `lucode.path` setting is machine-scoped; CI default token is read-only.
Not done yet (audit leftovers): published SHA256SUMS + install.sh verification, pinned appimagetool, REPL name poisoning, `why` re-running side effects / locals shadowing, `add` in a loop copying the list (O(n^2)), rule memoisation, build overwriting an existing file without -o, wrong `sudo dnf install` hint for absolute paths, release created before packages are uploaded.

## 0.22.2 correctness (audit leftovers)
`why` inside a command no longer mixes in the command's locals (rules only see top-level values) and its second look at a rule is silent, so a rule with side effects prints once. The REPL forgets commands defined by a line that failed to parse or run. Still open: O(n^2) `add` in loops, rule memoisation, build overwrite, dnf hint, SHA256SUMS, pinned appimagetool, release ordering.

## 0.23.0
Added `exists path` after writing examples/expenses.luc (first real program; the gap it exposed). The program ran cleanly (add, report, saved file, live rules, over-budget `when`). No other gaps found yet.

## Release checksums
The release workflow has a `checksums` job that publishes SHA256SUMS after all packages are attached; install.sh verifies the tar.gz against it (a release without the file only warns). Untested until the next tag run.

## 0.23.1 audit leftovers
Done: `build` no longer overwrites a file it did not build (only an earlier lucode build, or when -o is given); install hint after .deb/.rpm builds is right for full paths.
Left on purpose: `add` in a loop is O(n^2) because lists are shared by reference and a safe in-place add needs copy-on-write (design first); pinned appimagetool (need to confirm the tagged release's file names); draft-then-publish releases (gh cannot always find draft releases by tag, risky for the working pipeline); rule memoisation.

## 0.23.2 (from the Opus stress report)
Fixed: REPL command table rebuilt from the interpreter after a failure (F-03 regression), a broken `when` is dropped (F-04), a failed `use` can be retried (F-05), `write` is atomic via temp file + rename (F-01), `append` adds a missing line break first (F-07). Next batch: stack probes (F-02), language-server message loop (F-08), run.sh exit codes and regression tests.

## 0.23.3 (batch 2 of the Opus stress report)
Stack probes (`EnsureSufficientExecutionStack`) in the parser and evaluator turn a stack overflow into "nested or chained too deeply" (F-02); the language server survives bad messages (F-08); run.sh checks exit codes (err_* must exit 1, others 0); new regression tests for: why silent second pass, rule chain limit, LSP module confinement, build overwrite guard, bad LSP messages, deep nesting.

## 0.24.0: module namespaces, `use "file.luc" as h`
Design (agreed with the author): every `use ... as h` makes a FRESH, SEALED copy of the module that runs in its own `Interpreter` instance; `h.name` is the only door. Plain `use` is unchanged (shared scope, loaded once per scope).
- Sealed: an aliased module cannot see the caller's variables, rules or commands (values go in through command inputs). `pi`, built-ins and input/output work in it (same writer and reader as the caller).
- `h.greet a b`: the caller evaluates the inputs, then the module runs the command with ready values (`CallInModule` -> `Receive` -> `RunCommand`). `h.total` reads a variable or rule of the module (`ReadMember`, a `ModuleVarExpr`); read-only from outside, so `h = ...`, `h.x = ...`, `add .. to h`, `set .. of h` are parse errors. `why h.total` works too (`WhyStmt.Module`; the names in the answer are shown as `h.price`). In a caller's `why`, a module value is one decider named `h.total`.
- Alias names: not a command, built-in or context word, not used twice (parse time); after an alias exists it can't be a rule, command, input or loop name (parse time); a name that already holds a variable or rule can't become an alias (checked when `use` runs).
- Record fields (`person.age`) are untouched: an alias only counts at the start of a value, and the parser decides by looking the name up in `ParseScope.Aliases`.
- Parsing: `ParseScope` (Commands arity table + Aliases + Loaded files) replaces the bare command dictionary, one per namespace, so each module has its own command signatures. `ModuleLoader.IncludeAs` loads the file into a new scope; a `_parsing` stack detects `use` circles (error); `Files` stays one entry per file for `lucode build`.
- Running: `Interpreter._modules` (alias -> child Interpreter). `LoadModule` checks the name, builds the child with the caller's writer/reader, runs the body to the end (a `when` still waiting at the end of the module is an error, as in any program). `SetOutput` forwards the silent pass of `why` to every module. Module state can't change after loading (assignments inside commands are local), so no watcher re-check is needed.
- REPL: `Forget()` after a failure also drops aliases the interpreter doesn't have (`HasModule`), so a failed `use ... as b` can be retried.
- Do NOT rename names inside modules: a command reads a global until its first local assignment, which static renaming cannot reproduce.
- Known limits: the editor's hover and completion don't know the names inside `h.` (diagnostics do); module values are fixed after loading, so a module's `when` only matters while it loads; a failed `use "x" as h` in the editor leaves later `h.` uses reported one by one (like a plain `use` of a missing file).
- Tests: module_as_* (basic, two copies with separate input, own values, caller args, nested, why, when, builtins/pi), err_alias_* (missing member + hint, sealed variable/command, clash, no value, nested error file, command error file, when never, why/add on a module), err_use_as_*, a REPL retry, an LSP check, and `build.sh` runs a built app that uses a named module after deleting the sources.

## 0.24.1: habit hints
Errors caused by habits from other languages (mostly Python and JavaScript) name the Lucode way. ERROR PATH ONLY: every hint is looked up after the line has already failed, so no valid program changes behavior. The table lives in `Habits.cs`.
- Lexer: `'` and backticks, `[ ]`, `{ }`, `;`, `&`/`&&`, `|`/`||` and `?` get a hint instead of "Unexpected character" (`Habits.Symbol`). `//`, `/*` and `**` are now lexer errors (none of them was ever valid).
- Parser, central: `Error()` is an instance method now. When the token it is given is the one being read (`_tokens[_pos]`), `HabitAt` may swap the message: a ':' ending the line (two wordings: block lines and others), `name(` for a function Lucode writes another way (`len(x)` -> `count of x`, `Habits.Call`), `.name(` for a method (`items.append(5)` -> `add 5 to items`, `Habits.Method`), `f"..."`, and `x not in items`.
- Parser, local hooks: the unknown-first-word fallback (`x += 1`, `x++`, `x := 5`, `elif`, `def`, `return`, `let`, `import`, `class`, `a, b = 1, 2`, ...; `Habits.Word`/`Compound`), `EndOfLine` (a ',' where the line should end; `then`/`do`/`begin` at the end of an if/while/... line), the '(' case (a ',' inside brackets), a command's inputs read with ',' between them, `to greet(a, b)`, `for x in items` / `for i in range(n)`, and `items.sort` / `items.clear` as a line of their own.
- Runtime: reading a field of a non-record (`items.len`, `name.upper`) adds "Write: ..." when the name is a known method.
- Examples reuse the program's own names and values when they are simple tokens (`Spaced` for `name a b` shapes, `LineAfter` for whole conditions and values, `Simple` for single tokens); otherwise a fixed example.
- `to greet(a, b)` throws `LucodeError` directly, not through `Error()`, so a command named like a habit function (`to sum(a, b)`) isn't mistaken for a call.
- Not hinted on purpose: `.insert`, `.extend`, `.reverse`, `.index` (no matching Lucode word yet; the "dots read, verbs change" idea would add some).
- Tests: 30 `err_habit_*` cases, one per hint family; no older expectation changed.

## 0.25.0: dot reads and list verbs
"Dots read, verbs change." A dot after a value reads something the value knows about itself; a statement word changes a list. Nothing that ran before behaves differently: the only old programs affected are ones that failed with "only a record has fields" on a list or text, or used `reverse` / `insert` as a statement word without a command of that name.
- Dot reads: `Docs.Reads` is the one list (name, works on a list, works on a text, summary): `count`, `first`, `last`, `reversed` (list or text), `sorted` (list), `upper`, `lower`, `trim` (text). The parser needed nothing: `items.count` and `first of items` already parsed as `FieldExpr` (`person.age` / `age of person`). `Interpreter.EvaluateField` now looks at the value: a record's own field always wins, then `ReadList` / `ReadText`, else `NotReadable` (the error lists the names that value does have, plus a did-you-mean, "'.upper' works on text", or the habit hint). Reads are pure and give new values, so chains (`name.trim.upper`, `items.sorted.last`) and rules, `when` and `why` work with no other change (`Collect` already follows a `FieldExpr` to its source).
- Runtime errors: `.first` / `.last` of an empty list or text, `.sorted` of a mixed list. `items.count = 5` says the name can be read but not set (`SetFieldStmt`).
- List verbs (statements read by `ListChange`; each builds a new list and assigns it, so `when` fires and commands stay local): `insert value at position in list` (position 1 to count + 1; the position is read with `Sum()`, not a whole expression, because `in` would be taken for a comparison), `reverse list`, `remove first from list`, `remove last from list` (an empty list is an error). A plain name right before `at` is taken as the value (so variables called `item` or `number` work: elsewhere `item` / `number` followed by a name would start `item 2 of xs` / `number text`). New nodes `InsertStmt`, `ReverseStmt`, `RemoveEndStmt`. `reverse` and `insert` joined the parser's `Commands` list (typo hints; they can't name a module). A user command with the same name still wins, as for `add` / `remove` / `sort`.
- Hints (`Habits.cs`): `.pop()` -> `remove last from`, `.shift()` -> `remove first from`, `.insert(...)`, `.reverse()`, `sorted(x)` -> `x.sorted`, `reversed(x)`; the read-style methods now answer with the dot form (`items.len` -> `items.count`; `name.upper()` -> "'.upper' is written without brackets"). A dot read on a line of its own says it is a value (for `.reversed` / `.sorted` it points at `reverse` / `sort`).
- Editor: completion right after a '.' offers only the reads and the file's record fields (`.` is now a trigger character; a decimal point like 3.5 doesn't count). The TextMate grammar colours the reads after a dot and knows `reverse`, `insert`, `at`.
- Not done on purpose: reads for numbers (`x.round`), `.sum` / `.average` / `.largest` on lists, case-insensitive read names (names are case-sensitive, like record fields), a module's names after `h.` in completion.
- Tests: `dot_*`, `list_insert`, `list_reverse`, `list_remove_ends`, `list_verbs_command`, `err_dot_*`, `err_insert_*`, `err_remove_*`, `err_reverse_not_list`, `err_habit_{dot_brackets,reverse,insert,sorted}`, an LSP check; `err_habit_pop`, `err_habit_method_upper` and `err_habit_runtime_len` changed wording on purpose. Written without a .NET SDK to hand: run the four scripts first.

## 0.25.1: fixes from the 0.24 audit (`docs/audit-0.24.md`, findings 1, 2 and 4)
- `AreEqual` has a stack probe (it is now a wrapper around `AreEqualValues`), so comparing two very deeply nested lists or records ends with "nested or chained too deeply" instead of a crash.
- Names that look like built-in words: a word the line is waiting for (`with` after `join`, `by` after `split`, `times` after `repeat`, `from` / `at` in `remove item` / `insert`; see `Before` and `AtAwaited`) is not applied to, so `join lines with ", "` and `repeat number times` work when `lines` / `number` are variables. Anywhere else these are ordinary names (`print upper from`). `item` followed by a name is tried as `item n of xs` first and, when no `of` follows, becomes a plain variable (`show item n`). Still open: a built-in word as a variable passed to a command ahead of another value (`show lines x`, `show upper 2`).
- `item i of xs` (a variable as the position) now works; before, `i of xs` was read as the field `i` of `xs`, so only `item (i) of xs` did.
- `rule` inside a command, loop, `if` or `when` is a parse error (it used to define a global rule).
- Tests: `err_deep_equal`, `name_item_in_call`, `name_item_variable`, `name_connector_variable`, `name_lines_join`, `err_rule_in_command`, `err_rule_in_if`.
- Not yet fixed from the audit: 3 (`write` permissions and symlinks), 5 (module with a BOM), 6 and the rest.
