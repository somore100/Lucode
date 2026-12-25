#!/usr/bin/env python3
"""Scores Lucode programs against the tasks in tasks.json.

  python3 llm-bench/run.py               check the reference solutions
  python3 llm-bench/run.py DIR           score DIR/<task-name>.luc (for example what a model wrote)
  python3 llm-bench/run.py --prompts DIR write one prompt file per task into DIR
  python3 llm-bench/run.py --guide       check that the examples in docs/LLM-GUIDE.md still print what it says

Set LUCODE to a lucode program if it isn't on PATH and ./build has none.

A program being scored can read and write files. Each runs in an empty temporary folder, but that does not stop
it from using a full path: read programs you don't trust first, or run this in a container.
"""
import json, os, re, shutil, subprocess, sys, tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
INSTRUCTIONS = ('Write a Lucode program. Read input with ask "" (number ask "" for numbers), one value per line. '
                'Print only what the task asks for.\n\nTask: ')


def lucode_command():
    if os.environ.get("LUCODE"):
        return [str(Path(os.environ["LUCODE"]).resolve())]
    built = ROOT / "build" / "lucode.dll"
    if built.exists() and shutil.which("dotnet"):
        return ["dotnet", str(built)]
    if shutil.which("lucode"):
        return [shutil.which("lucode")]
    sys.exit("No lucode found. Run ./tests/run.sh once, or set LUCODE=/path/to/lucode.")


def run(command, code, text=""):
    """Runs a program; returns (succeeded, output)."""
    with tempfile.TemporaryDirectory() as folder:
        Path(folder, "t.luc").write_text(code, encoding="utf-8")
        try:
            done = subprocess.run(command + ["t.luc"], cwd=folder, input=text + "\n", capture_output=True,
                                  text=True, encoding="utf-8", errors="replace", timeout=10)
        except subprocess.TimeoutExpired:
            return False, "(took longer than 10 seconds)"
    return done.returncode == 0, done.stdout + done.stderr


def plain(output):
    """Ignores spaces around lines and empty lines ('ask ""' prints a space of its own)."""
    return [line.strip() for line in output.splitlines() if line.strip()]


def check_guide(command):
    guide = (ROOT / "docs" / "LLM-GUIDE.md").read_text(encoding="utf-8")
    examples = re.findall(r"```luc\n(.*?)```\n\nOutput:\n\n```text\n(.*?)```", guide, re.S)
    wrong = 0
    for number, (code, expected) in enumerate(examples, 1):
        ok, output = run(command, code)
        if not ok or plain(output) != plain(expected):
            wrong += 1
            print(f"FAIL: example {number}\n{code}got:\n{output}")
    print(f"{len(examples) - wrong} of {len(examples)} guide examples passed")
    return wrong == 0 and bool(examples)


def main(args):
    tasks = json.loads((HERE / "tasks.json").read_text(encoding="utf-8"))
    if args[:1] == ["--prompts"] and len(args) == 2:
        folder = Path(args[1])
        folder.mkdir(parents=True, exist_ok=True)
        for task in tasks:
            (folder / (task["name"] + ".txt")).write_text(INSTRUCTIONS + task["prompt"] + "\n", encoding="utf-8")
        print(f"{len(tasks)} prompts written to {folder}")
        return True
    command = lucode_command()
    if args == ["--guide"]:
        return check_guide(command)
    if len(args) > 1 or (args and args[0].startswith("-")):
        sys.exit(__doc__)
    folder = Path(args[0]) if args else HERE / "reference"
    passed = 0
    for task in tasks:
        program = folder / (task["name"] + ".luc")
        if not program.exists():
            print(f"FAIL: {task['name']} (no program)")
            continue
        ok, output = run(command, program.read_text(encoding="utf-8"), task["input"])
        if ok and plain(output) == plain(task["expected"]):
            passed += 1
        else:
            print(f"FAIL: {task['name']}: {' / '.join(plain(output))[:200]}")
    print(f"{passed} of {len(tasks)} passed")
    return passed == len(tasks)


if __name__ == "__main__":
    sys.exit(0 if main(sys.argv[1:]) else 1)
