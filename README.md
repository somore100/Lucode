<p align="center">
  <img src="logo.jpg" alt="Lucode logo" width="160">
</p>

# Lucode

**A small, readable programming language for logic, math and live relationships.**
Code should say what you mean.

```
has_key = false
is_owner = true

rule can_enter = has_key and is_owner

print "Before the key: " + can_enter     # false

has_key = true
print "After the key: " + can_enter      # true, recalculated automatically

if can_enter
    print "Access granted"
else
    print "Access denied"
```

> **Status:** early development, **v0.25.0**. The language works and is tested, but
> syntax may still change before 1.0.

## Why Lucode?

Most languages calculate a value once and forget how it was made. Lucode lets
you write a **rule**: a formula that stays live and is recalculated every time
it's used. Describe a relationship once, and Lucode keeps the answer current.

Everything else is kept deliberately plain:

- **Readable**: `if money > price`, `not is_owner`, `a is not b`
- **No clutter**: no semicolons, no braces, no colons; indentation makes blocks
- **One `=`**: assigns at the start of a line, compares inside a condition
- **Helpful errors**: `Line 5: Unknown command 'prnt'. Did you mean 'print'?`
- **Small on purpose**: a feature is added only when it solves a real problem

## Where Lucode fits

Lucode is for small programs that should be easy to read a month later:

- **Small tools without a framework:** a calculator, a converter, a checker. No project setup, nothing to install besides Lucode.
- **Live logic:** rules that stay up to date and `when` blocks that react, so a program can describe "how things relate".
- **Readable automation:** scripts that read files, ask questions, and explain themselves with `why`.
- **Desktop utilities and small business tools:** price lists, checklists, simple data sorting and reporting.
- **Learning:** the syntax is close to plain English, and errors suggest the fix.
- **Data-driven work:** lists and records, with files in and out.

Windows with inputs, outputs, lists and layouts (a first-class GUI) are a goal for later, not something Lucode does today.

## Getting started

Lucode runs on Linux, Windows and macOS. The easy way: download your system's build from the
[Releases page](https://github.com/somore100/Lucode/releases), unpack it and run `lucode file.luc`
(no .NET needed). To build from source you need the **.NET 8 SDK**:

| System  | Install                                                        |
|---------|----------------------------------------------------------------|
| Fedora  | `sudo dnf install dotnet-sdk-8.0`                              |
| Ubuntu  | `sudo apt install dotnet-sdk-8.0`                              |
| Windows / macOS | [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download) |

Then run a program:

```
git clone https://github.com/somore100/Lucode.git
cd Lucode
dotnet run --project src/Lucode -- examples/rules.luc
```

Lucode files use the `.luc` extension. To build once and run faster afterwards:

```
dotnet build src/Lucode -c Release -o build
dotnet build/lucode.dll examples/shop.luc
```

## The language

### Values

| Kind       | Examples              |
|------------|-----------------------|
| Number     | `42`, `3.5`, `-7`     |
| Text       | `"hello"`, `"a\nb"`   |
| True/false | `true`, `false`       |

### Variables

```
money = 1000
name = "Lu"
money = money - 250
```

A variable is calculated once, when its line runs.

### Rules

A rule is a formula that is recalculated **every time it's used**:

```
price = 1200
discount = 0

rule final_price = price - discount
rule can_buy = money >= final_price

discount = 400        # final_price and can_buy follow automatically
```

- Rules can use other rules, and can be written before the values they use exist.
- A rule can't be set with `=`; change the values it depends on instead.
- A name is either a variable or a rule, never both.
- A rule that depends on itself (`a` uses `b`, `b` uses `a`) is reported as an error.

**Several rules with one name** mean "any of these will do". They are tried
top to bottom: a line that is false, or that needs a value that doesn't exist
yet, hands over to the next one. The first line that gives something else wins.

```
rule can_enter = has_key
rule can_enter = is_owner        # true if either one is true

rule price = base - discount     # no discount yet? ...
rule price = base                # ... then this line gives the price
```

If no line wins, true/false rules are `false`; otherwise you get the usual
"has no value yet" error. Writing the very same line twice is an error (that is
almost always a copy-paste slip), and `why` says which line won.

**Variable or rule?** Use a variable for things that change step by step
(counters, totals, scores). Use a rule for things that are *defined by* other
values (permissions, prices after discount, "is the machine ready").

### Reactions: `when`

`when` runs a block **the moment its condition becomes true**:

```
rule can_enter = has_key and is_owner

when can_enter
    print "Door opened"

has_key = true        # prints "Door opened" right here
```

- It fires on a change from false to true, not again while it stays true.
  Once the condition goes false, the next change to true fires it again.
- Conditions are checked after every assignment. All `when`s look at the
  same moment first, then the ones that became true run, in the order they
  were written.
- A `when` whose condition is already true when it's written runs immediately.
- The condition can use names that don't have a value yet; it just isn't true
  until they do. If a name *never* gets a value (usually a typo), that's
  reported when the program ends.
- A `when` block can change values and set off other `when`s. If they keep
  setting each other off (100 in a row), Lucode stops with an error showing
  the loop.
- `when` goes at the top level of the file, and has no `else`
  (write a second `when` with the opposite condition).

### Explanations: `why`

`why` shows a value and which inputs decided it:

```
has_key = true
is_owner = false
rule can_enter = has_key and is_owner

why can_enter     # can_enter is false, because is_owner is false
```

- It looks through rules down to plain variables.
- With `and`, only the side that was false is named; with `or`, only the side
  that was true. If neither side could settle it, both are named.
- `why` takes a single name. For a plain variable it just shows the value.

### Loops: `repeat` and `while`

```
total = 0
repeat 3 times
    total = total + 2      # total ends at 6

n = 1
while n < 100
    n = n * 2              # n ends at 128
```

- `repeat` needs a whole number of 0 or more.
- `while` checks its condition before every run, so it may not run at all.
- A loop that runs 1,000,000 times in a row stops with an error.
- `when` conditions are still checked after every assignment, including
  inside loops.

### Lists

```
scores = list 90, 75, 82
print item 1 of scores          # 90 (positions start at 1)
print count of scores           # 3
add 60 to scores
remove item 2 from scores
print scores                    # list 90, 82, 60

for each score in scores
    print score

if 82 in scores
    print "found"
```

- `list` followed by comma-separated values makes a list; `list` alone is empty.
  Items can be any value, including other lists.
- `item N of`, `count of`, `for each` and `in` also work on text (one letter at a time).
- Lists are values, like numbers: `b = a` copies the list, and `add` / `remove`
  give the variable a new list, so `when` blocks notice the change.
- Asking for a position that isn't there is an error (`Positions start at 1`).
- `item`, `count`, `of`, `each`, `in` and `from` are only special in these
  phrases, so they still work as names (`for each item in items`).
- `for` and `list` are keywords.

#### Reading a list or text with a dot

A dot reads something a list or text knows about itself, the way `person.age` reads a field of a record:

```
scores = list 30, 5, 100, 12
print scores.count            # 4, the same as: count of scores
print scores.first            # 30
print scores.last             # 12
print scores.sorted           # list 5, 12, 30, 100
print scores.reversed         # list 12, 100, 5, 30
print scores                  # still list 30, 5, 100, 12: a dot only reads

name = "  Lu Code "
print name.trim.upper         # LU CODE (reads chain from left to right)
print name.count              # 10
print "level".reversed        # level
```

- `.count`, `.first`, `.last` and `.reversed` work on lists and on text (a letter at a time). `.sorted` needs a
  list; `.upper`, `.lower` and `.trim` need text (`name.upper` is the same as `upper name`).
- A dot read never changes anything: it gives a new value and the original stays as it was. To change the
  list itself, use the verbs below.
- `first of scores` works too, just as `age of person` does. A record's own field always wins: if `person`
  has a field called `count`, `person.count` reads that field.
- `.first` and `.last` of an empty list or text are an error, and so is `.sorted` of a list that mixes numbers and text.
- Reads can't be set: `scores.count = 5` says so.

#### Changing a list: verbs

```
add 5 to scores               # on the end
insert 5 at 2 in scores       # becomes item 2; the items from there on move up one
remove item 2 from scores
remove first from scores
remove last from scores
reverse scores                # the same items, the other way round
sort scores                   # see Sorting below
```

- `insert value at position in list`: position 1 is the front, and one more than the count is the end.
- Like `add`, these give the variable a new list, so `when` blocks notice, and inside a command they stay local.
- `remove first` and `remove last` of an empty list are an error.

### Records

A record holds named fields, like a person with a name and an age:

```
person = name: "Sam", age: 30
print person.age              # 30
print age of person           # 30, the same thing in words
person.age = 31               # or: set age of person to 31
print person                  # name: "Sam", age: 31
remove field age from person  # takes the field out again
```

- Read a field with `person.age` or `age of person`; change it (or add a new one) with `person.age = 31`
  or `set age of person to 31`. A field that isn't there is an error that suggests the closest name:
  `Record 'person' has no field 'agee'. Did you mean 'age'?`
- `record` alone is an empty record: `person = record`, then `person.name = "Sam"`.
- Records are values, like lists: `b = a` copies, and changing a field builds a new record, so `when`
  fires and commands never touch the outside.
- Put a record inside another record or a list with brackets: `list (name: "A"), (name: "B")`,
  and read it with `person.address.city`.
- `for each field in person` goes through the field names, `count of person` is how many there are,
  `"age" in person` asks whether a field exists, and `item "age" of person` finds a field by a name you hold in a variable.
- Two records are equal when they have the same fields with equal values, in any order.
- `record` is now a keyword, like `list`; a variable called `record` has to be renamed.

### Using other files: `use`

```
use "helpers.luc"
print double 21
```

`use "file.luc"` runs that file once, right there, as if its lines were written in that spot. Its commands, rules,
variables and `when` blocks all become yours, so a rule in one file can watch a variable in another.

- The path is relative to the file that says `use`, so `use "lib/tools.luc"` and, inside it, `use "../common.luc"` work
  wherever you run `lucode` from.
- A file is read only once, so using it again (or two files using each other) does nothing the second time.
- `use` goes at the top level of a file, not inside an `if`, `when` or command.
- Using the same name in two files is the usual "already defined" error. An error inside a module names its file:
  `helpers.luc, Line 4: ...`.
- `lucode build` packs every file the program uses into the result, so the built program runs without them.

#### A module with a name: `use ... as`

```
use "helpers.luc" as h
print h.double 21     # 42: a command of helpers.luc, with h. in front
print h.greeting      # a variable or rule of helpers.luc
h.hello "Sam"         # a command that prints, as a line of its own
```

`use "file.luc" as h` runs the file in a world of its own and gives it a name. Nothing in it mixes with your program:

- The file can't see your variables, rules or commands, and you can't see its names unless you write `h.` first. So two
  files can use the same names without clashing.
- `h.double 21` hands the inputs to the module's command. They are worked out in *your* program first, so
  `h.show price` passes your `price`, even if the module has a `price` of its own.
- `h.total` reads a variable or rule of the module. You can use it in a rule (`rule big = h.total > 5`), watch it with
  `when`, and ask `why h.total`, but you can't change anything inside a module from outside: `h.total = 1` is an error.
- Every `as` makes a fresh copy: `use "a.luc" as x` and `use "a.luc" as y` run the file twice, once for each name.
- A module can use other modules the same way (but two files can't use each other in a circle).
- The name can't be a word Lucode already uses, and a name that stands for a module can't also be a variable, rule,
  command or input. Records are not affected: `person.age` still reads a field.
- A plain `use "file.luc"` works exactly as before. Use `as` when a file should stay apart from your program.

### Commands: `to` and `give`

```
to add a b
    give a + b

to greet name
    print "Hello, " + name

print add 2 3          # 5
print add (add 1 2) 4  # 7
greet "Sam"            # Hello, Sam
```

- `to name inputs` defines a command; call it by writing its name followed by
  one value per input. No parentheses or commas. Wrap a bigger expression in
  parentheses: `add (x + 1) 2`.
- `give` ends the command and hands back a value. A command that never gives
  can only be used as a line of its own.
- Define a command above the place it's used. A command may call itself.
- Inside a command, inputs and new variables are local, and assigning never
  changes the outside. Rules always look at the top-level values.
- `to` goes at the top level of the file.

### Text

Words that work on text. Like `item 1 of xs`, they read as plain English
and take their values straight after the word, with no parentheses or commas:

```
name = "Lu Code"
print upper name                       # LU CODE
print lower name                       # lu code

parts = split "red,green,blue" by ","  # list "red", "green", "blue"
print join parts with " + "            # red + green + blue
print split "abc" by ""                # list "a", "b", "c"

n = number "42"                        # text to a number

print trim "  hi  "                    # hi
print find "or" in "world"             # 2 (0 when it isn't there)
print replace "a" with "o" in "banana" # bonono
```

- `upper` and `lower` need text. `split text by separator` makes a list of
  text (an empty separator gives single letters). `join items with separator`
  makes text out of any list.
- `trim` removes spaces at both ends. `find a in text` gives the position of
  the first match, counting from 1, or 0 if there is none. `replace a with b in
  text` swaps every `a` for `b` (`a` can't be empty).
- `number` turns text like `"42"` or `"3.5"` into a number, and is an error for
  anything else.
- Wrap a bigger expression in parentheses: `upper (first + last)`. Without them
  the word takes just the next value: `upper a + b` is `(upper a) + b`.
- `upper`, `lower` and `trim` can also be written after a dot, which reads left to right and chains:
  `name.upper`, `name.trim.lower`. See Lists for the other reads (`.count`, `.first`, `.last`, `.reversed`).
- `upper`, `lower`, `trim`, `number`, `split`, `join`, `find`, `replace` (and `ask`, `sort`, `write`) are only special
  when a value follows, so they still work as names.

### Math words

```
print round 2.5               # 3 (halves round away from zero)
print floor 3.9               # 3
print ceiling 3.1             # 4
print abs (0 - 7)             # 7
print sqrt 16                 # 4
print 2 ^ 10                  # 1024
print pi                      # 3.14159265358979
print random 6                # a whole number from 1 to 6, like a die
scores = list 3, 9, 4
print sum of scores           # 16
print largest of scores       # 9
print smallest of scores      # 3
print average of scores       # 5.33333333333333
```

- The words take the next value only, like the text words: `round x * 100` is `(round x) * 100`; use brackets
  (`round (x * 100)`), and for a negative number too: `round (-2.5)`.
- `^` is "to the power of". It binds tighter than `*` and reads right to left: `2 ^ 3 ^ 2` is `2 ^ 9`, and `-2 ^ 2` is `-4`.
- `sum of`, `largest of`, `smallest of` and `average of` need a list of numbers (`sum of list` is 0; the others
  need at least one item). If a record has a field with the same name, `sum of person` reads that field instead.
- `pi` is a variable that starts with the value of pi. Like the words above, all these names still work as
  names of your own variables.

### Sorting

```
scores = list 30, 5, 100, 12
sort scores
print scores                  # list 5, 12, 30, 100
```

`sort` puts a list in order: smallest first for numbers, A to Z for text
(ignoring capital letters). A list that mixes numbers and text is an error.
Add `descending` for biggest first or Z to A: `sort scores descending`.
Like `add` and `remove`, it changes the variable, so `b = a` first if you want
to keep the original. Or read a sorted copy with a dot: `scores.sorted` leaves
`scores` as it is.

### Input: `ask`

```
name = ask "What is your name?"
print "Hello, " + name

age = number ask "Age?"
print "Next year: " + (age + 1)
```

`ask` shows its prompt, waits for a line and gives it back as text, so use
`number` when you need math. It's an error if there is no more input, for
example when input comes from a file that ran out.

### Files: `read`

```
data = read "scores.csv"
rows = split (trim data) by ","
print count of rows
```

`read path` gives the whole file as text (the path is relative to where you run
`lucode`). Combine it with `split text by ","` to turn it into a list. A file
that doesn't exist is an error.

### Files: `write`

```
write "hello" to "greeting.txt"
write join names with "\n" to "names.txt"
```

`write text to path` puts exactly that text in the file, replacing whatever was
there (add `"\n"` yourself if you want a line break at the end). Numbers and
lists are turned into text the same way `print` does. A folder that doesn't
exist is an error.

`append text to path` adds the text and a new line to the end of the file (it
creates the file if it isn't there), which suits logs. `exists path` is true when that file is there (check it before `read` on a first run). `lines text` turns text
into a list of its lines, so reading a file line by line is:

```
for each row in lines read "log.txt"
    print row
```

### Installing Lucode: packages

On Linux and macOS the quickest way is the install script (no sudo; it puts `lucode` in `~/.local/bin`):

```
curl -fsSL https://raw.githubusercontent.com/somore100/Lucode/main/install.sh | sh
```


Besides the plain downloads, the Releases page has `lucode` as a `.deb`, `.rpm` and AppImage (Linux),
a setup program (Windows) and a disk image (macOS). They are made with `lucode package --deb` (and the
other formats below), which packs lucode itself.

### Making a program: `lucode build`

```
lucode build hello.luc            # makes ./hello (hello.exe on Windows)
lucode build hello.luc -o greet   # pick the name
```

On a Mac, `--app` makes `hello.app` (double-click opens Terminal and runs it) and `--dmg` makes a disk image
with the app in it, ready to drag to Applications. They are signed ad hoc, so macOS may ask you to allow them in
System Settings > Privacy and Security the first time.
Add `--installer` on Windows for a setup program (needs
[Inno Setup](https://jrsoftware.org/isinfo.php): `winget install JRSoftware.InnoSetup`): it installs to the
programs folder of the current user with a Start menu entry, can add the program to PATH, and can be uninstalled.
Add `--appimage` for one file that runs on most Linux systems (needs
[`appimagetool`](https://github.com/AppImage/appimagetool/releases) on your PATH).
Add `--rpm` for Fedora (`sudo dnf install ./hello-1.0-1.x86_64.rpm`; needs `sudo dnf install rpm-build` once)
or `--deb` for a Linux package people can install with `sudo apt install ./hello_1.0_amd64.deb`
(it puts the program in `/usr/bin`). You can set `--version`, `--maintainer` and `--description`.
A `.deb` has to be made on Linux.

The plain result is one file that runs by itself on the same kind of computer (same
system and chip) and needs no Lucode or .NET. It is a copy of `lucode` with
your program inside, so rules, `when` and `why` work exactly as before. The
program is checked first: if it has an error, nothing is built. Use the
downloaded `lucode` from the Releases page; `dotnet lucode.dll build` can't do
this. To make programs for another system, build on that system.

### Trying things out: the prompt

Run `lucode` with no file to get an interactive prompt. Everything you define
stays around for the next line. A line that opens a block (`if`, `when`,
`repeat`, `while`, `for`, `to`) keeps reading lines until you enter an empty one.
Errors are shown and the session carries on. Type `exit` to leave.

```
>>> x = 2
>>> print x * 3
6
```

### Output

```
print "Hello"
print "Money left: " + money
```

`+` with text on either side joins the values into text.

### Arithmetic

`+  -  *  /  %` (remainder), with normal math order and parentheses:

```
print 2 + 3 * 4     # 14
print (2 + 3) * 4   # 20
print 0.1 + 0.2     # 0.3
```

### Comparisons

Several spellings mean the same thing, so you can write what reads best:

| Meaning        | You can write                          |
|----------------|----------------------------------------|
| equal          | `a = b`, `a is b`                      |
| not equal      | `a != b`, `a is not b`, `not a = b`    |
| less / greater | `a < b`, `a <= b`, `a > b`, `a >= b`   |

Comparisons don't chain: write `a < b and b < c`.

### Logic

`and`, `or`, `not`. `not` covers the whole comparison after it, so
`not money = 50` means "money is not 50".

### Conditions

```
if score >= 90
    print "A"
else if score >= 70
    print "B"
else
    print "C"
```

Blocks are marked by indentation (spaces, or tabs counted as 4).

### Other details

- `#` starts a comment.
- Keywords ignore case (`IF`, `Print`, `NOT` all work); names don't.
- Errors stop the program and give the line number.
- Habits from Python or JavaScript get the Lucode way in the error. For example,
  `items.append(5)` says `Write: add 5 to items`, `elif` says `else if`, and
  `x += 1` says `x = x + 1`. Code that already works is never affected.

## Roadmap

### Done

- [x] **v0.1 Core:** variables, numbers, text, true/false, arithmetic,
      comparisons, `and`/`or`/`not`, `if`/`else if`/`else`, `print`, comments,
      line-numbered errors with suggestions
- [x] **v0.2 Rules:** live formulas with `rule`, rule chains, loop detection
- [x] **v0.3 Reactions:** `when` runs a block the moment a condition becomes true
- [x] **v0.3 Explanations:** `why` shows which values decided a rule
      (`can_enter is false, because is_owner is false`)
- [x] **v0.4 Repetition:** `repeat 3 times` and `while ...`
- [x] **v0.5 Commands:** user-defined commands (functions) with inputs
- [x] **v0.6 Lists:** `list 1, 2, 3`, `item N of`, `count of`, `add` / `remove`, `for each`, `in`
- [x] **v0.7 Text and input:** `upper`, `lower`, `split`, `join`, `number`, `sort`, `ask`

### Tooling

- [x] Interactive mode: type Lucode and see results line by line
- [x] VS Code extension: syntax highlighting for `.luc` files (`editors/vscode`, with icon)
- [x] Language server (0.21.0): `lucode --lsp` works in any editor that supports LSP (VS Code client in `editors/vscode`). It shows every parse error while you type, hover help and completion (keywords, your own commands, variables and fields). Not yet: run-time or static warnings
- [x] Prebuilt downloads for Linux, Windows and macOS (no .NET install needed): pushing a `v*` tag builds them on GitHub (see Releases)
- [x] `lucode build`: turn a program into one standalone file (copy of lucode + your program)
- [x] `lucode build --deb` / `--rpm`: Debian/Ubuntu and Fedora packages (0.11.0 / 0.12.0)
- [x] `lucode build --appimage` (0.13.0)
- [x] `lucode build --installer`: Windows setup program (0.14.0)
- [x] `lucode build --app` / `--dmg`: macOS app and disk image (0.15.0)
- [x] The same packages for lucode itself on the Releases page (`lucode package`, 0.16.0)
- [x] Records: `person = name: "Sam", age: 30`, `person.age`, `age of person` (0.18.0)
- [x] Math words: `round`, `floor`, `ceiling`, `abs`, `sqrt`, `random`, `^`, `pi`, `sum of`/`largest of`/`smallest of`/`average of` (0.19.0)
- [x] Modules: `use "file.luc"` (0.20.0)
- [x] Named modules: `use "file.luc" as h`, then `h.total` and `h.greet "Sam"` (0.24.0)
- [x] Errors that name the Lucode way for Python and JavaScript habits (`len(x)`, `.append`, `elif`, `+=`, `f"..."`, ...) (0.24.1)
- [x] Dot reads and list verbs: `items.count`, `.first`, `.last`, `.reversed`, `.sorted`, `name.trim.upper`; `insert`, `reverse`, `remove first` / `remove last` (0.25.0)
- [x] One-line install script (`install.sh`, 0.17.0)
- [x] Homebrew tap ([somore100/homebrew-lucode](https://github.com/somore100/homebrew-lucode), currently 0.23.0): `brew install somore100/lucode/lucode`
- [x] Writing files: `write`, `append`, `exists` and `lines`
- [x] Several rules with the same name meaning "any of these is enough" (0.9.0)
      (rule-based reasoning)
- [ ] winget: `packaging/make-manifests.sh vX.Y.Z` writes the files; they still need a pull request to winget-pkgs
- [ ] Bytecode (`.lucc`): errors found at build time and faster runs

### Visual programming

- [ ] Lucode language pack for [Blockliner](https://github.com/somore100/Blockliner),
      so Lucode programs can be built from blocks and nodes.
      Lucode stays a standalone, text-first language; Blockliner is one way to edit it.

## Project layout

```
src/Lucode/
  Token.cs         token types
  Lexer.cs         source text -> tokens (including indentation)
  Ast.cs           the program tree
  Parser.cs        tokens -> tree (the grammar is documented at the top)
  Interpreter.cs   runs the tree, keeps variables, rules and when-blocks
  Values.cs        lists, records and other values
  Modules.cs       use "file.luc" and named modules
  Docs.cs          help text for hover and completion
  Habits.cs        hints for habits from other languages
  Repl.cs          the interactive prompt
  LanguageServer.cs  lucode --lsp
  Bundle.cs        lucode build
  Packages.cs      installers and packages
  LucodeError.cs   errors with line numbers, "did you mean" suggestions
  Program.cs       command-line entry point
examples/          sample .luc programs
tests/cases/       test programs (.luc) with expected output (.expected)
tests/run.sh       runs the test programs (lsp.sh, repl.sh, build.sh test the tools)
editors/vscode/    VS Code extension: highlighting and icon for .luc files
logo.jpg           the Lucode logo
docs/HANDOFF.md    design decisions and current state, for contributors
```

## Running the tests

```
./tests/run.sh && ./tests/lsp.sh && ./tests/repl.sh && ./tests/build.sh
```

Each `tests/cases/name.luc` is run and its output compared with
`name.expected`. To add a test, add both files. A test that uses `ask` can
add `name.in`, which is fed to it as input.

## Contributing

Ideas, bug reports and example programs are welcome; open an
[issue](https://github.com/somore100/Lucode/issues). Lucode is young, so
syntax suggestions are especially useful now, before 1.0.

## License

[MIT](LICENSE)
