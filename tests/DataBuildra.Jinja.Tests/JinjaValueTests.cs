using DataBuildra.Jinja;
using System.Globalization;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaValueTests
{
    [Fact]
    public void RepresentsAllSupportedKindsAndTruthiness()
    {
        Assert.False(JinjaValue.Undefined.Truthy);
        Assert.False(JinjaValue.None.Truthy);
        Assert.False(JinjaValue.From(false).Truthy);
        Assert.False(JinjaValue.From(0L).Truthy);
        Assert.False(JinjaValue.From(string.Empty).Truthy);
        Assert.True(JinjaValue.From(new[] { JinjaValue.From(1L) }).Truthy);
        Assert.True(JinjaValue.From("x").Truthy);
    }

    [Fact]
    public void ComparesAndCoercesNumbersWithoutSilentlyAcceptingInvalidTypes()
    {
        Assert.True(JinjaValue.From(2L).ValueEquals(JinjaValue.From(2d)));
        Assert.Equal(0, JinjaValue.Compare(JinjaValue.From(2L), JinjaValue.From(2d)));
        Assert.Equal(3L, JinjaValue.Add(JinjaValue.From(1L), JinjaValue.From(2L)).Integral);
        Assert.Equal("ab", JinjaValue.Add(JinjaValue.From("a"), JinjaValue.From("b")).Text);
        Assert.Throws<JinjaValueException>(() => JinjaValue.Add(JinjaValue.From(true), JinjaValue.From(1L)));
    }

    [Fact]
    public void PreservesCollectionValuesAndRejectsUnauthorizedObjects()
    {
        var values = JinjaValue.From(new[] { JinjaValue.From(1L), JinjaValue.None });
        var map = JinjaValue.From(new Dictionary<string, JinjaValue> { ["answer"] = JinjaValue.From(42L) });

        Assert.Equal(JinjaValueKind.List, values.Kind);
        Assert.Equal(2, values.List.Length);
        Assert.Equal(42L, map.Map["answer"].Integral);
        Assert.Throws<JinjaValueException>(() => JinjaValue.FromObject(new object()));
    }

    [Fact]
    public void TreatsUndefinedAsDistinctFromNoneAndAllowsOnlyExplicitHostObjects()
    {
        var host = new TestObject();

        Assert.False(JinjaValue.Undefined.ValueEquals(JinjaValue.None));
        Assert.True(JinjaValue.Undefined.ValueEquals(JinjaValue.Undefined));
        Assert.True(JinjaValue.FromObject(host).HostObject.TryGetMember("value", out var value));
        Assert.Equal(7L, value.Integral);
        Assert.Throws<JinjaValueException>(() => JinjaValue.Compare(JinjaValue.None, JinjaValue.From(1L)));
    }

    [Fact]
    public void RejectsCollectionsThatExceedTheSandboxMaterializationLimit()
    {
        Assert.Throws<JinjaValueException>(() => JinjaValue.From(Enumerable.Range(0, JinjaValue.MaximumCollectionItems + 1).Select(value => JinjaValue.From((long)value))));
        Assert.Throws<JinjaValueException>(() => JinjaValue.From((IReadOnlyDictionary<string, JinjaValue>)Enumerable.Range(0, JinjaValue.MaximumCollectionItems + 1)
            .ToDictionary(value => value.ToString(CultureInfo.InvariantCulture), value => JinjaValue.From((long)value), StringComparer.Ordinal)));
    }

    private sealed class TestObject : IJinjaObject
    {
        public bool TryGetMember(string name, out JinjaValue value)
        {
            value = name == "value" ? JinjaValue.From(7L) : JinjaValue.Undefined;
            return name == "value";
        }
    }
}
