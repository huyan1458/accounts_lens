using System.Text;
using AccountsLens.ContractGenerator;
using AccountsLens.Contracts;

if (args.Length is < 1 or > 2 || (args.Length == 2 && args[1] != "--check"))
{
    Console.Error.WriteLine("Usage: ContractGenerator <output-directory> [--check]");
    return 2;
}

var outputDirectory = Path.GetFullPath(args[0]);
var checkOnly = args.Length == 2;
var files = EnumContractGenerator.Render(typeof(ErrorCode).Assembly.ExportedTypes);
var staleFiles = new List<string>();
foreach (var (name, content) in files)
{
    var path = Path.Combine(outputDirectory, name);
    if (File.Exists(path) && File.ReadAllText(path) == content)
    {
        continue;
    }

    if (checkOnly)
    {
        staleFiles.Add(name);
        continue;
    }

    Directory.CreateDirectory(outputDirectory);
    File.WriteAllText(path, content, new UTF8Encoding(false));
    Console.WriteLine($"Generated {name}");
}

if (staleFiles.Count > 0)
{
    Console.Error.WriteLine($"Outdated contracts: {string.Join(", ", staleFiles)}. Run pnpm contracts:generate.");
    return 1;
}

return 0;
