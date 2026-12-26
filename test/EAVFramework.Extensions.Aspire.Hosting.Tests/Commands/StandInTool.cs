using System;
using System.IO;

namespace EAVFramework.Extensions.Aspire.Hosting.Tests
{
    /// <summary>
    /// The entry point of this assembly, which the tests start in place of the tool eavfw. The model folder says how it
    /// answers: <c>output.txt</c>, <c>errors.txt</c> and <c>exitcode.txt</c>.
    /// </summary>
    internal static class StandInTool
    {
        public static EavfwTool Tool { get; } = new("dotnet", typeof(StandInTool).Assembly.Location);

        public static int Main(string[] args)
        {
            File.WriteAllText("arguments.txt", string.Join('|', args));
            Console.Out.Write(ReadOr("output.txt", ""));
            Console.Error.Write(ReadOr("errors.txt", ""));
            return int.Parse(ReadOr("exitcode.txt", "0"));
        }

        private static string ReadOr(string file, string other) => File.Exists(file) ? File.ReadAllText(file) : other;
    }
}
