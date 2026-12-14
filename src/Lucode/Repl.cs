using System.Text;

namespace Lucode;

/// <summary>
/// An interactive prompt. Variables, rules, 'when' blocks and commands stay around between
/// lines. A line that opens a block ('if', 'when', 'repeat', 'while', 'for', 'to') keeps reading
/// lines until an empty one.
/// </summary>
public static class Repl
{
    private static readonly string[] BlockStarters = { "if", "when", "repeat", "while", "to", "for" };

    public static void Run(string version)
    {
        // Prompts would only add noise when input comes from a pipe or file.
        bool interactive = !Console.IsInputRedirected;
        if (interactive)
            Console.WriteLine($"Lucode {version}. Type 'exit' to leave.");

        var interpreter = new Interpreter();
        var scope = new ParseScope();
        SourceMap.Reset("<prompt>");
        var modules = new ModuleLoader("", ModuleLoader.FileReader(Directory.GetCurrentDirectory()));

        while (true)
        {
            string? first = Prompt(">>> ", interactive);
            if (first is null) break;
            if (first.Trim().Length == 0) continue;
            if (first.Trim() is "exit" or "quit") break;

            var chunk = new StringBuilder(first);
            if (StartsBlock(first))
            {
                while (true)
                {
                    string? more = Prompt("... ", interactive);
                    if (string.IsNullOrWhiteSpace(more)) break;
                    chunk.Append('\n').Append(more);
                }
            }

            void Forget()
            {
                // After a failure the parser must know exactly the commands the interpreter has: no more, no fewer.
                scope.Commands.Clear();
                foreach (var (known, inputs) in interpreter.CommandArities()) scope.Commands[known] = inputs;
                // Likewise for modules: a 'use ... as' that was read but never finished loading must not stay known.
                foreach (var alias in scope.Aliases.Keys.ToList())
                    if (!interpreter.HasModule(alias)) scope.Aliases.Remove(alias);
            }

            try
            {
                var program = modules.Parse(chunk.ToString(), scope);
                interpreter.Run(program, finish: false);
            }
            catch (LucodeError error)
            {
                Forget();
                Console.Out.Flush();
                Console.Error.WriteLine(error.File is null ? error.ToString() : $"{error.File}, {error}");
            }
            catch (InsufficientExecutionStackException)
            {
                Forget();
                Console.Out.Flush();
                Console.Error.WriteLine("This is nested or chained too deeply to read or run.");
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                Forget();
                Console.Out.Flush();
                Console.Error.WriteLine("Lucode hit an internal problem: " + e.Message);
            }
        }
    }

    private static string? Prompt(string text, bool interactive)
    {
        if (interactive) Console.Write(text);
        return Console.ReadLine();
    }

    private static bool StartsBlock(string line)
    {
        string word = line.TrimStart().Split(' ', '\t')[0].ToLowerInvariant();
        return BlockStarters.Contains(word);
    }
}
