# Writing Lucode: a guide for AI assistants

Lucode (`.luc` files) is a small, readable language. It looks like Python or pseudocode, but it is neither.
Follow this page instead of guessing from other languages. Every example here is run by `python3 llm-bench/run.py --guide`.

## The rules that matter most

- Indentation makes blocks. No colons, braces, semicolons or `end`.
- One `=` both assigns (at the start of a line) and compares (inside a condition).
- No parentheses or commas in calls: `add 2 3`, not `add(2, 3)`. Parentheses only group one value: `add (x + 1) 2`.
- Words like `upper`, `round` and `number` take only the next value: `round (x * 100)` needs the brackets.
- List positions start at 1.
- `+` joins text with anything: `"Total: " + total`.
- `print` shows exactly one value.

## Values, variables, printing

```luc
money = 1000
name = "Sam"
money = money - 250
print name + " has " + money
print 7 / 2
print 7 % 2
print 2 ^ 10
print money > 500 and not (name = "Lu")
```

Output:

```text
Sam has 750
3.5
1
1024
true
```

## Conditions and loops

```luc
score = 75
if score >= 90
    print "A"
else if score >= 70
    print "B"
else
    print "C"

repeat 2 times
    print "hi"

n = 1
while n < 20
    n = n * 3
print n

for each letter in "ab"
    print letter
```

Output:

```text
B
hi
hi
27
a
b
```

There is no `break`, `continue` or counting `for`. Use a `while` condition, or a variable you step yourself.

```luc
i = 1
found = false
while i <= 10 and not found
    if i * i > 20
        found = true
    else
        i = i + 1
print i
```

Output:

```text
5
```

## Commands (functions)

`to name inputs` defines one, `give` returns a value. Define it above where it is used. Inputs and new variables are local, and a command can't change outside variables. `to` goes at the top level.

```luc
to add a b
    give a + b

to greet name
    print "Hello, " + name

to factorial n
    if n <= 1
        give 1
    give n * factorial (n - 1)

print add 2 3
print add (add 1 2) 4
greet "Sam"
print factorial 5
```

Output:

```text
5
7
Hello, Sam
120
```

Recursion stops after 200 calls in a row, so use a loop for long repetition.

## Lists

```luc
scores = list 30, 5, 100
add 12 to scores
insert 99 at 1 in scores
remove item 2 from scores
print scores
print item 1 of scores
print count of scores
print 5 in scores
print not (7 in scores)
sort scores
print scores
sort scores descending
print scores
reverse scores
print scores
remove first from scores
remove last from scores
print scores
empty = list
print empty.count
```

Output:

```text
list 99, 5, 100, 12
99
4
true
true
list 5, 12, 99, 100
list 100, 99, 12, 5
list 5, 12, 99, 100
list 12, 99
0
```

Lists are values: `b = a` copies. To change item N, build a new list:

```luc
items = list "a", "b", "c"
changed = list
i = 1
for each x in items
    if i = 2
        add "B" to changed
    else
        add x to changed
    i = i + 1
print changed
```

Output:

```text
list "a", "B", "c"
```

## Dot reads

Reads never change anything. Lists and text: `.count .first .last .reversed`. Lists only: `.sorted`. Text only: `.upper .lower .trim`. Written without brackets.

```luc
nums = list 3, 1, 2
print nums.sorted
print nums.sorted.last
print nums.reversed
print nums
name = "  Lu Code "
print name.trim.upper
print "level".reversed
```

Output:

```text
list 1, 2, 3
3
list 2, 1, 3
list 3, 1, 2
LU CODE
level
```

## Text

```luc
parts = split "red,green,blue" by ","
print join parts with " + "
print upper "abc"
print find "or" in "world"
print replace "a" with "o" in "banana"
print number "42" + 1
print item 1 of "word"
print count of split "a b c" by " "
```

Output:

```text
red + green + blue
ABC
2
bonono
43
w
3
```

## Math words

```luc
xs = list 3, 9, 4
print sum of xs
print largest of xs
print smallest of xs
print average of xs
print round 2.5
print floor 3.9
print ceiling 3.1
print sqrt 16
print abs (0 - 7)
```

Output:

```text
16
9
3
5.33333333333333
3
3
4
4
7
```

Also `random 6` (1 to 6) and the variable `pi`.

## Records

```luc
person = name: "Sam", age: 30
print person.age
person.age = 31
person.city = "Nis"
print person
for each key in person
    print key + " = " + item (key) of person
people = list (name: "A", age: 5), (name: "B", age: 7)
for each p in people
    print p.name + " " + p.age
```

Output:

```text
30
name: "Sam", age: 31, city: "Nis"
name = Sam
age = 31
city = Nis
A 5
B 7
```

A variable works as the position (`item i of xs`); put a sum in brackets: `item (i + 1) of xs`.

`count of person` counts the fields, so read a field that is itself called `count` with a dot: `person.count`.

## Rules, `when` and `why`

A `rule` is a formula recalculated every time it is used. A `when` block runs the moment its condition becomes true. `why` explains a rule. `rule` and `when` go at the top level only. A rule can't be assigned with `=`.

```luc
price = 100
discount = 0
rule total = price - discount
rule cheap = total < 50

when cheap
    print "Bargain!"

print total
discount = 60
print total
why cheap
```

Output:

```text
100
Bargain!
40
cheap is true, because price is 100 and discount is 60
```

## Input and files

`ask "question"` shows the question and gives back a line of text; `ask ""` shows no question (only a space is printed). Use `number ask ""` for numbers. `read "f"`, `write text to "f"`, `append text to "f"`, `exists "f"`, `lines text`.

```luc
write "one\ntwo\n" to "n.txt"
append "three" to "n.txt"
for each row in lines read "n.txt"
    print row
print exists "missing.txt"
```

Output:

```text
one
two
three
false
```

Other files: `use "helpers.luc"` includes a file; `use "helpers.luc" as h` keeps it apart (`h.double 2`, `h.total`).

## Mistakes to avoid

| Don't write | Write |
|---|---|
| `if x > 1:` | `if x > 1` |
| `x == 1`, `x !== 1` | `x = 1`, `x != 1` or `x is not 1` |
| `elif`, `else:` | `else if`, `else` |
| `def f(a, b):` / `return x` | `to f a b` / `give x` |
| `f(1, 2)` | `f 1 2` |
| `x += 1`, `x++` | `x = x + 1` |
| `let x = 1`, `var x` | `x = 1` |
| `for i in range(10)` | `repeat 10 times`, or `while` with a counter |
| `for x in xs` | `for each x in xs` |
| `x not in xs` | `not (x in xs)` |
| `[1, 2]`, `{}` | `list 1, 2`, `record` |
| `xs[0]` | `item 1 of xs` |
| `len(xs)` | `count of xs` or `xs.count` |
| `xs.append(5)`, `xs.pop()` | `add 5 to xs`, `remove last from xs` |
| `sorted(xs)`, `s.upper()` | `xs.sorted`, `s.upper` |
| `f"Hi {name}"`, `'Hi'` | `"Hi " + name` |
| `print(a, b)` | `print a + " " + b` |
| `int(s)`, `str(n)` | `number s`, `"" + n` |
| `// comment`, `**` | `# comment`, `^` |
| `true and x == None` | there is no null |

Reserved words that can't be variable names: `if else print rule when why repeat while to give for list record and or not is true false`.
