using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace RobocopyUI.Tests
{
    /// <summary>Markiert eine Testmethode (öffentlich, statisch, ohne Parameter).</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    public sealed class TestFailure : Exception
    {
        public TestFailure(string message) : base(message) { }
    }

    /// <summary>Prüfungen für die Tests – bewusst klein gehalten, damit keine fremden Pakete nötig sind.</summary>
    public static class Assert
    {
        public static void True(bool condition, string what = null)
        {
            if (!condition) throw new TestFailure(what ?? "Erwartet: true");
        }

        public static void False(bool condition, string what = null) => True(!condition, what ?? "Erwartet: false");

        public static void Equal<T>(T expected, T actual, string what = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new TestFailure((what != null ? what + ": " : "") + $"erwartet <{expected}>, erhalten <{actual}>");
        }

        public static void Between(long min, long max, long actual, string what = null)
        {
            if (actual < min || actual > max)
                throw new TestFailure((what != null ? what + ": " : "") + $"erwartet zwischen {min:N0} und {max:N0}, erhalten {actual:N0}");
        }

        public static void Contains(string needle, IEnumerable<string> list, string what = null)
        {
            if (!list.Contains(needle))
                throw new TestFailure((what != null ? what + ": " : "") + $"<{needle}> fehlt in [{string.Join(" ", list)}]");
        }

        public static void DoesNotContain(string needle, IEnumerable<string> list, string what = null)
        {
            if (list.Contains(needle))
                throw new TestFailure((what != null ? what + ": " : "") + $"<{needle}> sollte nicht in [{string.Join(" ", list)}] stehen");
        }

        public static T Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T ex) { return ex; }
            catch (Exception ex) { throw new TestFailure($"erwartet {typeof(T).Name}, erhalten {ex.GetType().Name}: {ex.Message}"); }
            throw new TestFailure($"erwartet {typeof(T).Name}, es wurde aber keine Ausnahme ausgelöst");
        }
    }

    internal static class Program
    {
        /// <summary>Führt alle [Test]-Methoden aus. Exitcode 0 = alles bestanden, 1 = Fehler. Argument = Filter auf den Namen.</summary>
        private static int Main(string[] args)
        {
            string filter = args.Length > 0 ? args[0] : null;
            var tests = typeof(Program).Assembly.GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                .Where(m => m.GetCustomAttribute<TestAttribute>() != null)
                .Select(m => (name: m.DeclaringType.Name + "." + m.Name, method: m))
                .Where(t => filter == null || t.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(t => t.name, StringComparer.Ordinal)
                .ToList();

            int failed = 0;
            var sw = Stopwatch.StartNew();
            foreach (var (name, method) in tests)
            {
                try
                {
                    method.Invoke(null, null);
                    Console.WriteLine("  ok      " + name);
                }
                catch (TargetInvocationException tie)
                {
                    failed++;
                    var ex = tie.InnerException ?? tie;
                    Console.WriteLine("  FEHLER  " + name);
                    Console.WriteLine("          " + (ex is TestFailure ? ex.Message : ex.ToString().Replace("\n", "\n          ")));
                }
            }
            Console.WriteLine();
            Console.WriteLine($"{tests.Count - failed} von {tests.Count} Tests bestanden ({sw.Elapsed.TotalSeconds:0.0} s).");
            if (tests.Count == 0) { Console.WriteLine("Keine Tests gefunden."); return 1; }
            return failed == 0 ? 0 : 1;
        }
    }
}
