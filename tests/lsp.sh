#!/usr/bin/env bash
# Starts `lucode --lsp`, opens a file with a typo, then fixes it, and checks the diagnostics that come back.
set -u
cd "$(dirname "$0")/.."
if [ -z "${SKIP_BUILD:-}" ]; then
    dotnet build src/Lucode -c Release -o build --nologo -v quiet >/dev/null || exit 1
fi

frame() { printf 'Content-Length: %d\r\n\r\n%s' "${#1}" "$1"; }
out=$({
    frame '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file:///a.luc","text":"x = 1\nprnt x\n"}}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didChange","params":{"textDocument":{"uri":"file:///a.luc"},"contentChanges":[{"text":"x = 1\nprint x\n"}]}}'
    frame '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
    frame '{"jsonrpc":"2.0","method":"exit"}'
} | dotnet build/lucode.dll --lsp)
code=$?

fail=0
check() { if ! grep -qF -- "$2" <<<"$out"; then echo "FAIL: $1 (missing: $2)"; fail=1; fi; }
check "initialize answers"      '"textDocumentSync":1'
check "typo is reported"        "Unknown command 'prnt'. Did you mean 'print'?"
check "typo is on line 2"       '"start":{"line":1,"character":0}'
check "fixed text clears it"    '"diagnostics":[]'
[ "$code" -eq 0 ] || { echo "FAIL: exit code $code, expected 0"; fail=1; }

# Several errors at once, hover and completion.
out=$({
    frame '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file:///b.luc","text":"prnt 1\nprint 2\nprnt 3\nx = 1\n"}}}'
    frame '{"jsonrpc":"2.0","id":2,"method":"textDocument/hover","params":{"textDocument":{"uri":"file:///b.luc"},"position":{"line":1,"character":2}}}'
    frame '{"jsonrpc":"2.0","id":3,"method":"textDocument/completion","params":{"textDocument":{"uri":"file:///b.luc"},"position":{"line":3,"character":0}}}'
    frame '{"jsonrpc":"2.0","id":4,"method":"shutdown"}'
    frame '{"jsonrpc":"2.0","method":"exit"}'
} | dotnet build/lucode.dll --lsp)
check "first error is reported"   '"start":{"line":0,"character":0}'
check "second error is reported"  '"start":{"line":2,"character":0}'
check "both capabilities"         '"hoverProvider":true'
check "hover explains print"      'Shows a value.'
check "completion has keywords"   '"label":"print"'
check "completion has variables"  '"label":"x"'
[ "$(grep -o "Unknown command 'prnt'" <<<"$out" | wc -l)" -eq 2 ] || { echo "FAIL: expected two typo errors"; fail=1; }

# After a '.', completion offers what a dot can read from a list or text, not the whole word list.
out=$({
    frame '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file:///c.luc","text":"items = list 1, 2\nprint items.\nx = 3.5\n"}}}'
    frame '{"jsonrpc":"2.0","id":2,"method":"textDocument/completion","params":{"textDocument":{"uri":"file:///c.luc"},"position":{"line":1,"character":12}}}'
    frame '{"jsonrpc":"2.0","id":3,"method":"textDocument/completion","params":{"textDocument":{"uri":"file:///c.luc"},"position":{"line":2,"character":6}}}'
    frame '{"jsonrpc":"2.0","id":4,"method":"shutdown"}'
    frame '{"jsonrpc":"2.0","method":"exit"}'
} | dotnet build/lucode.dll --lsp)
check "a dot triggers completion"       '"triggerCharacters":["."]'
check "completion after a dot: sorted"  '"label":"sorted"'
check "completion after a dot: trim"    '"label":"trim"'
if [ "$(grep -o '"label":"print"' <<<"$out" | wc -l)" -ne 1 ]; then
    echo "FAIL: after a dot only the reads are offered; a decimal point (3.5) still gets the whole word list"; fail=1
fi

# Messages the server cannot understand must not take it down (it still answers the shutdown afterwards).
out=$({
    frame '{ this is not json'
    frame '[1,2,3]'
    frame '{"jsonrpc":"2.0","id":7,"method":5}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":42,"text":{}}}}'
    frame '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    frame '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
    frame '{"jsonrpc":"2.0","method":"exit"}'
} | dotnet build/lucode.dll --lsp)
code=$?
check "survives bad messages"     '"textDocumentSync":1'
[ "$code" -eq 0 ] || { echo "FAIL: bad messages: exit code $code, expected 0"; fail=1; }

# A module outside the document's folder is not read; one inside is.
dir=$(mktemp -d); trap 'rm -rf "$dir"' EXIT
mkdir "$dir/sub"; printf 'x = 1\n' > "$dir/outside.luc"; printf 'y = 1\n' > "$dir/sub/inside.luc"
out=$({
    frame '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file://'"$dir"'/sub/a.luc","text":"use \"../outside.luc\"\n"}}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file://'"$dir"'/sub/b.luc","text":"use \"inside.luc\"\n"}}}'
    frame '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
    frame '{"jsonrpc":"2.0","method":"exit"}'
} | dotnet build/lucode.dll --lsp)
[ "$(grep -o "Can't find the module" <<<"$out" | wc -l)" -eq 1 ] || { echo "FAIL: expected exactly one missing-module error (outside blocked, inside read)"; fail=1; }

# A module given a name ("use ... as h") is read like any other: its commands are known, and assigning to the name is reported.
printf 'to greet who\n    give who\ntotal = 1\n' > "$dir/sub/helper.luc"
out=$({
    frame '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file://'"$dir"'/sub/c.luc","text":"use \"helper.luc\" as h\nprint h.greet \"Ann\"\nprint h.total\n"}}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file://'"$dir"'/sub/d.luc","text":"use \"helper.luc\" as h\nh = 1\n"}}}'
    frame '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
    frame '{"jsonrpc":"2.0","method":"exit"}'
} | dotnet build/lucode.dll --lsp)
check "named module is understood"      '"diagnostics":[]'
check "assigning a module is reported"  "'h' names a module, so it can't be assigned a value."
[ "$(grep -o "names a module" <<<"$out" | wc -l)" -eq 1 ] || { echo "FAIL: expected exactly one module error (the good document is clean)"; fail=1; }

# A hugely nested program is an error, not a crash (editor and runner).
deep=$(yes not | head -300000 | tr '\n' ' ')
out=$({
    frame '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}'
    frame '{"jsonrpc":"2.0","method":"textDocument/didOpen","params":{"textDocument":{"uri":"file:///deep.luc","text":"print '"$deep"'true\n"}}}'
    frame '{"jsonrpc":"2.0","id":2,"method":"shutdown"}'
    frame '{"jsonrpc":"2.0","method":"exit"}'
} | dotnet build/lucode.dll --lsp)
code=$?
check "deep program is reported"  'nested or chained too deeply'
[ "$code" -eq 0 ] || { echo "FAIL: deep document: exit code $code, expected 0"; fail=1; }
printf 'print %strue\n' "$deep" > "$dir/deep.luc"
actual=$(dotnet build/lucode.dll "$dir/deep.luc" 2>&1); code=$?
[ "$actual" == "deep.luc: This is nested or chained too deeply to read or run." ] && [ "$code" -eq 1 ] \
    || { echo "FAIL: deep program run: exit $code, printed: ${actual:0:200}"; fail=1; }

[ "$fail" -eq 0 ] && echo "language server: passed"
exit $fail
