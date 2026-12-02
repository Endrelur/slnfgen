using System.Text;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Makes the import chains that the slice comparison reads: six chains written by hand, and chains of any seed, each with
/// property definitions, conditions on properties, imports, Choose elements and ItemGroups with Include and Remove.
/// </summary>
internal static class SliceChains
{
    /// <summary>
    /// The project file of every chain, relative to the solution folder.
    /// </summary>
    public const string Project = "App/App.csproj";

    /// <summary>
    /// The property names that the chains define and read. A run that treats every one of them as relevant cuts nothing.
    /// </summary>
    public static readonly string[] PropertyNames = ["Pa", "Pb", "Pc", "Pd", "Pe"];

    private static readonly string[] Values = ["Lib1", "Lib2", "Lib3", "yes", "no", string.Empty];

    /// <summary>
    /// Returns the text of one fragment of a chain, as an interpolated string built here stays a plain string.
    /// </summary>
    /// <param name="text">The fragment.</param>
    /// <returns>The same text.</returns>
    private static string Fragment(string text)
    {
        return text;
    }

    private static string ProjectXmlDoc(string body)
    {
        return "<Project>\n" + body + "</Project>\n";
    }

    /// <summary>
    /// Makes the chain of one seed: the Directory.Build.targets, two imported files that it leads to, and the project file.
    /// Each file imports only the files after it, so the chain has no cycle.
    /// </summary>
    public static IEnumerable<(string Path, string Content)> Generate(SeededSequence random)
    {
        var gen = new ChainGenerator(random);
        return
        [
            ("Directory.Build.targets", ProjectXmlDoc(gen.Body(0, "Parts\\"))),
            ("Parts/Q1.targets", ProjectXmlDoc(gen.Body(1, string.Empty))),
            ("Parts/Q2.targets", ProjectXmlDoc(gen.Body(2, string.Empty))),
            (Project, "<Project Sdk=\"Microsoft.NET.Sdk\">\n" + gen.Body(3, "..\\Parts\\") + "</Project>\n"),
        ];
    }

    private sealed class ChainGenerator(SeededSequence random)
    {
        /// <summary>
        /// Writes the statements of one file, and the imports to the files after it, under the prefix of the import path.
        /// </summary>
        public string Body(int fileIndex, string importPrefix)
        {
            var text = new StringBuilder();
            int count = random.Next(2, 6);
            for (int index = 0; index < count; index++)
            {
                Statement(text, 0, fileIndex);
            }

            if (fileIndex < 2 && random.Next(2) == 0)
            {
                int target = random.Next(fileIndex + 1, 3);
                text.Append(Import(importPrefix, target));
            }

            return text.ToString();
        }

        private void Statement(StringBuilder text, int depth, int fileIndex)
        {
            int kind = random.Next(depth < 2 ? 4 : 3);
            switch (kind)
            {
                case 0:
                    text.Append(PropertyGroup());
                    break;
                case 1:
                case 2:
                    text.Append(ItemGroup());
                    break;
                default:
                    text.Append(Choose(depth, fileIndex));
                    break;
            }
        }

        private string PropertyGroup()
        {
            var text = new StringBuilder();
            text.Append(Open("PropertyGroup", Maybe(Condition())));
            int count = random.Next(1, 4);
            for (int index = 0; index < count; index++)
            {
                string name = Name();
                text.Append(Fragment($"  <{name}>{Value()}</{name}>\n"));
            }

            text.Append("</PropertyGroup>\n");
            return text.ToString();
        }

        private string ItemGroup()
        {
            var text = new StringBuilder();
            text.Append(Open("ItemGroup", Maybe(Condition())));
            int count = random.Next(1, 3);
            for (int index = 0; index < count; index++)
            {
                string attribute = random.Next(3) switch
                {
                    0 => $"Include=\"{PathExpression()}\"",
                    1 => $"Remove=\"{PathExpression()}\"",
                    _ => $"Include=\"{PathExpression()}\" Exclude=\"{PathExpression()}\"",
                };
                text.Append(Fragment($"  <ProjectReference {attribute} />\n"));
            }

            text.Append("</ItemGroup>\n");
            return text.ToString();
        }

        private string Choose(int depth, int fileIndex)
        {
            var text = new StringBuilder("<Choose>\n");
            int whens = random.Next(1, 3);
            for (int index = 0; index < whens; index++)
            {
                text.Append(Fragment($"  <When Condition=\"{Condition()}\">\n"));
                Statement(text, depth + 1, fileIndex);
                text.Append("  </When>\n");
            }

            if (random.Next(2) == 0)
            {
                text.Append("  <Otherwise>\n");
                Statement(text, depth + 1, fileIndex);
                text.Append("  </Otherwise>\n");
            }

            text.Append("</Choose>\n");
            return text.ToString();
        }

        private string Import(string prefix, int target)
        {
            return $"<Import Project=\"{prefix}Q{target}.targets\"{Maybe(Condition())} />\n";
        }

        private string PathExpression()
        {
            string library = $"Lib{random.Next(1, 4)}";
            return random.Next(2) == 0
                ? $"{library}\\{library}.csproj"
                : $"$({Name()})\\Lib{random.Next(1, 4)}.csproj";
        }

        private string Condition()
        {
            string name = Name();
            return random.Next(5) switch
            {
                0 => $"'$({name})' == '{Literal()}'",
                1 => $"'$({name})' != '{Literal()}'",
                2 => $"'$({name})' == ''",
                3 => $"'$({name})' == '{Literal()}' and '$({Name()})' != '{Literal()}'",
                _ => $"'$({name})' == '{Literal()}' or '$({Name()})' == '{Literal()}'",
            };
        }

        private string Value()
        {
            return random.Next(3) switch
            {
                0 => Literal(),
                1 => $"$({Name()})",
                _ => $"$({Name()})$({Name()})",
            };
        }

        private string Literal()
        {
            return Values[random.Next(Values.Length)];
        }

        private string Name()
        {
            return PropertyNames[random.Next(PropertyNames.Length)];
        }

        private string Maybe(string condition)
        {
            return random.Next(2) == 0 ? string.Empty : $" Condition=\"{condition}\"";
        }

        private static string Open(string element, string attributes)
        {
            return $"<{element}{attributes}>\n";
        }
    }

    public static readonly IReadOnlyDictionary<string, (string Path, string Content)[]> HandWritten =
        new Dictionary<string, (string Path, string Content)[]>(StringComparer.Ordinal)
        {
            ["PropertiesConditionsAndImports"] =
            [
                ("Directory.Build.targets", "<Project>\n"
                    + "<PropertyGroup><Pa>yes</Pa><Pb>$(Pa)</Pb><Pc>$(Pe)</Pc></PropertyGroup>\n"
                    + "<PropertyGroup Condition=\"'$(Pb)' == 'yes'\"><Pd>Lib2</Pd></PropertyGroup>\n"
                    + "<ItemGroup Condition=\"'$(Pb)' == 'yes'\"><ProjectReference Include=\"Lib1\\Lib1.csproj\" /></ItemGroup>\n"
                    + "<ItemGroup><ProjectReference Include=\"$(Pd)\\Lib1.csproj\" /></ItemGroup>\n"
                    + "<Import Project=\"Parts\\Q1.targets\" Condition=\"'$(Pa)' == 'yes'\" />\n"
                    + "</Project>\n"),
                ("Parts/Q1.targets", "<Project>\n"
                    + "<ItemGroup><ProjectReference Remove=\"Lib1\\Lib1.csproj\" /></ItemGroup>\n"
                    + "<ItemGroup><ProjectReference Include=\"Lib3\\Lib3.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
                (Project, "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><ProjectReference Include=\"$(Pc)\\Lib2.csproj\" /></ItemGroup></Project>\n"),
            ],
            ["ChooseOnAnUnrelatedProperty"] =
            [
                ("Directory.Build.targets", "<Project>\n"
                    + "<Choose><When Condition=\"'$(Pa)' == 'yes'\"><PropertyGroup><Pb>Lib1</Pb></PropertyGroup></When>"
                    + "<Otherwise><ItemGroup><ProjectReference Include=\"Lib2\\Lib2.csproj\" /></ItemGroup></Otherwise></Choose>\n"
                    + "<ItemGroup><ProjectReference Include=\"$(Pb)\\Lib1.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
                (Project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><Pa>no</Pa></PropertyGroup></Project>\n"),
            ],
            ["LaterFileOverridesEarlier"] =
            [
                ("Directory.Build.targets", "<Project>\n"
                    + "<PropertyGroup><Pa>Lib1</Pa></PropertyGroup>\n"
                    + "<Import Project=\"Parts\\Q1.targets\" />\n"
                    + "<ItemGroup><ProjectReference Include=\"$(Pa)\\Lib2.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
                ("Parts/Q1.targets", "<Project><PropertyGroup><Pa>Lib3</Pa></PropertyGroup></Project>\n"),
                (Project, "<Project Sdk=\"Microsoft.NET.Sdk\" />\n"),
            ],
            ["ProjectOverridesTheChain"] =
            [
                ("Directory.Build.targets", "<Project>\n"
                    + "<PropertyGroup><Pb>Lib1</Pb></PropertyGroup>\n"
                    + "<ItemGroup><ProjectReference Include=\"$(Pb)\\Lib1.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
                (Project, "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
                    + "<PropertyGroup><Pb>Lib2</Pb></PropertyGroup>\n"
                    + "<ItemGroup><ProjectReference Include=\"$(Pb)\\Lib2.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
            ],
            ["IncludeThenRemoveUnderConditions"] =
            [
                ("Directory.Build.targets", "<Project>\n"
                    + "<PropertyGroup><Pc>yes</Pc></PropertyGroup>\n"
                    + "<ItemGroup><ProjectReference Include=\"Lib1\\Lib1.csproj\" /><ProjectReference Include=\"Lib2\\Lib2.csproj\" /></ItemGroup>\n"
                    + "<ItemGroup Condition=\"'$(Pc)' == 'yes'\"><ProjectReference Remove=\"Lib2\\Lib2.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
                (Project, "<Project Sdk=\"Microsoft.NET.Sdk\" />\n"),
            ],
            ["NestedChoosesAcrossTwoImports"] =
            [
                ("Directory.Build.targets", "<Project>\n"
                    + "<Import Project=\"Parts\\Q1.targets\" Condition=\"'$(Pd)' == ''\" />\n"
                    + "<Choose><When Condition=\"'$(Pd)' == 'no'\"><Choose><When Condition=\"'$(Pe)' == ''\">"
                    + "<ItemGroup><ProjectReference Include=\"Lib3\\Lib3.csproj\" /></ItemGroup></When></Choose></When></Choose>\n"
                    + "</Project>\n"),
                ("Parts/Q1.targets", "<Project>\n"
                    + "<PropertyGroup><Pd>$(Pe)</Pd></PropertyGroup>\n"
                    + "<Import Project=\"Q2.targets\" Condition=\"'$(Pd)' == ''\" />\n"
                    + "</Project>\n"),
                ("Parts/Q2.targets", "<Project>\n"
                    + "<ItemGroup><ProjectReference Include=\"$(Pe)\\Lib1.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
                (Project, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><Pe></Pe></PropertyGroup></Project>\n"),
            ],
            ["ProjectDefinesWhatTheChainDoesNot"] =
            [
                ("Directory.Build.targets", "<Project>\n"
                    + "<ItemGroup><ProjectReference Include=\"Lib1\\Lib1.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
                (Project, "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
                    + "<PropertyGroup><Pe>Lib2</Pe></PropertyGroup>\n"
                    + "<ItemGroup><ProjectReference Include=\"$(Pe)\\Lib2.csproj\" /></ItemGroup>\n"
                    + "</Project>\n"),
            ],
        };
}
