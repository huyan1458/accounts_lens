using System.Text;
using System.Text.Json;
using AccountsLens.Contracts;

namespace AccountsLens.ContractGenerator;

public static class EnumContractGenerator
{
    public static IReadOnlyDictionary<string, string> Render(IEnumerable<Type> enumTypes)
    {
        var types = enumTypes.Where(type => type.IsEnum && type.IsVisible)
            .OrderBy(type => type.Name, StringComparer.Ordinal).ToArray();
        if (types.GroupBy(type => type.Name).Any(group => group.Count() > 1))
        {
            throw new InvalidOperationException("Public contract enum names must be unique for TypeScript generation.");
        }

        const string header = "// Generated from public C# enums using ContractJson. Do not edit.\n\n";
        var errors = new StringBuilder(header);
        var enums = new StringBuilder(header);
        foreach (var type in types)
        {
            var output = type == typeof(ErrorCode) ? errors : enums;
            output.Append("export const ").Append(type.Name).Append(" = {\n");
            foreach (var name in Enum.GetNames(type).Order(StringComparer.Ordinal))
            {
                var value = Enum.Parse(type, name);
                var serialized = JsonSerializer.Serialize(value, type, ContractJson.Options);
                var jsonName = JsonSerializer.Deserialize<string>(serialized)
                    ?? throw new InvalidOperationException($"Enum {type.Name}.{name} did not serialize as a string.");
                var literal = jsonName.Replace("\\", "\\\\").Replace("'", "\\'")
                    .Replace("\r", "\\r").Replace("\n", "\\n")
                    .Replace("\u2028", "\\u2028").Replace("\u2029", "\\u2029");
                output.Append("  ").Append(name).Append(": '").Append(literal).Append("',\n");
            }

            output.Append("} as const\n\nexport type ").Append(type.Name)
                .Append(" = (typeof ").Append(type.Name).Append(")[keyof typeof ")
                .Append(type.Name).Append("]\n\n");
        }

        return new Dictionary<string, string>
        {
            ["error-codes.generated.ts"] = errors.ToString().TrimEnd('\n') + "\n",
            ["enums.generated.ts"] = enums.ToString().TrimEnd('\n') + "\n"
        };
    }
}
