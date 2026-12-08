namespace Anomaly.Core.Tests.Tools.Types;

/// <summary>The generated DmProcNames.g.cs lists exactly the procs tg defines (the checked-in types-index.tsv), which bounds an admin's proc call.</summary>
public class DmProcNamesTests
{
    [Fact]
    public void The_global_procs_and_the_first_definitions_on_each_type_are_listed()
    {
        TypesIndex index = TypesIndex.Index;
        var globals = index.ProcsAt("/").Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(globals);
        Assert.True(globals.SetEquals(Anomaly.Core.Tg.DmProcNames.Global));

        int roots = 0;
        foreach (var (owner, rows) in index.ProcsOf)
        {
            if (owner == "/")
                continue;
            var expected = rows.Where(r => r.Kind.EndsWith("root", StringComparison.Ordinal)).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
            roots += expected.Count;
            if (expected.Count == 0)
                Assert.False(Anomaly.Core.Tg.DmProcNames.ByType.ContainsKey(owner), owner);
            else
                Assert.True(expected.SetEquals(Anomaly.Core.Tg.DmProcNames.ByType[owner]), owner);
        }
        Assert.True(roots > 10000);
    }

    [Fact]
    public void A_function_like_macro_is_no_proc()
    {
        foreach (string macro in new[] { "rustg_file_write", "rustg_file_append", "rustg_log_write", "rustg_dmi_create_png", "WRITE_LOG", "WRITE_LOG_NO_FORMAT" })
        {
            Assert.DoesNotContain(macro, (IEnumerable<string>)Anomaly.Core.Tg.DmProcNames.Global);
            Assert.DoesNotContain(Anomaly.Core.Tg.DmProcNames.ByType.Values, names => names.Contains(macro));
        }
        Assert.Contains("capitalize", (IEnumerable<string>)Anomaly.Core.Tg.DmProcNames.Global);
    }
}
