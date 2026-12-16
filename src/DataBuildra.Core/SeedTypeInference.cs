using System.Globalization;

namespace DataBuildra.Core;

public sealed class SeedTypeAccumulator(int columnCount)
{
    private readonly bool[] hasValue = new bool[columnCount];
    private readonly bool[] integer = Enumerable.Repeat(true, columnCount).ToArray();
    private readonly bool[] floating = Enumerable.Repeat(true, columnCount).ToArray();
    private readonly bool[] boolean = Enumerable.Repeat(true, columnCount).ToArray();
    private readonly bool[] timestamp = Enumerable.Repeat(true, columnCount).ToArray();

    public void Add(IReadOnlyList<string> row)
    {
        if (row.Count != hasValue.Length) throw new BuildException("Seed CSV row has an invalid column count.");
        for (var index = 0; index < row.Count; index++)
        {
            var value = row[index];
            if (string.IsNullOrEmpty(value)) continue;
            hasValue[index] = true;
            integer[index] &= long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
            floating[index] &= double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
            boolean[index] &= bool.TryParse(value, out _);
            timestamp[index] &= DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _);
        }
    }

    public IReadOnlyList<string> Types => Enumerable.Range(0, hasValue.Length).Select(index =>
        !hasValue[index] ? "VARCHAR" :
        integer[index] ? "BIGINT" :
        floating[index] ? "DOUBLE" :
        boolean[index] ? "BOOLEAN" :
        timestamp[index] ? "TIMESTAMPTZ" : "VARCHAR").ToArray();
}
